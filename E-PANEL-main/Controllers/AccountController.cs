using System.Security.Claims;
using E_PANEL.Data;
using E_PANEL.Infrastructure;
using E_PANEL.Models;
using E_PANEL.ViewModels.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace E_PANEL.Controllers;

public class AccountController(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IWebHostEnvironment environment) : Controller
{
    private const long MaxAvatarFileSize = 2 * 1024 * 1024;
    private static readonly HashSet<string> AllowedAvatarExtensions =
    [
        ".jpg",
        ".jpeg",
        ".png",
        ".webp"
    ];

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var normalizedEtec = model.EtecNumber.Trim();
        var user = await userManager.FindByEmailAsync(model.Email.Trim());

        if (user is null || !string.Equals(user.EtecNumber, normalizedEtec, StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(string.Empty, "Credenciais inválidas para esta ETEC.");
            return View(model);
        }

        var result = await signInManager.PasswordSignInAsync(
            user,
            model.Password,
            model.RememberMe,
            lockoutOnFailure: false);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "Credenciais inválidas.");
            return View(model);
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new RegisterViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            FullName = model.FullName.Trim(),
            EtecNumber = model.EtecNumber.Trim()
        };

        var result = await userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        var role = model.IsProfessor ? AppRoles.Professor : AppRoles.Student;
        await userManager.AddToRoleAsync(user, role);
        await signInManager.SignInAsync(user, isPersistent: false);

        return RedirectToAction("Index", "Home");
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var model = await BuildProfileViewModelAsync(user);
        return View(model);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        if (model.AvatarFile is { Length: > 0 } && !ValidateAvatarUpload(model.AvatarFile, out var uploadError))
        {
            ModelState.AddModelError(nameof(model.AvatarFile), uploadError);
        }

        if (!ModelState.IsValid)
        {
            await PopulateProfileIdentityAsync(model, user);
            await PopulateProfileActivityAsync(model, user.Id);
            return View(model);
        }

        user.FullName = model.FullName.Trim();
        user.Email = model.Email.Trim();
        user.UserName = model.Email.Trim();
        user.EtecNumber = model.EtecNumber.Trim();

        var userUpdateResult = await userManager.UpdateAsync(user);
        if (!userUpdateResult.Succeeded)
        {
            AddIdentityErrors(userUpdateResult);
            await PopulateProfileIdentityAsync(model, user);
            await PopulateProfileActivityAsync(model, user.Id);
            return View(model);
        }

        var claims = await userManager.GetClaimsAsync(user);

        var bioClaimResult = await SyncBioClaimAsync(user, claims, model.Bio);
        if (!bioClaimResult.Succeeded)
        {
            AddIdentityErrors(bioClaimResult);
            await PopulateProfileIdentityAsync(model, user);
            await PopulateProfileActivityAsync(model, user.Id);
            return View(model);
        }

        claims = await userManager.GetClaimsAsync(user);

        var avatarClaimResult = await SyncAvatarClaimAsync(user, claims, model.AvatarFile, model.RemoveAvatar);
        if (!avatarClaimResult.Succeeded)
        {
            AddIdentityErrors(avatarClaimResult);
            await PopulateProfileIdentityAsync(model, user);
            await PopulateProfileActivityAsync(model, user.Id);
            return View(model);
        }

        TempData["Success"] = "Perfil atualizado com sucesso.";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction("Login", "Account");
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> PublicProfile(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return NotFound();
        }

        // Se for o próprio usuário, redireciona para o perfil privado
        var currentUser = await userManager.GetUserAsync(User);
        if (currentUser is not null && string.Equals(currentUser.Id, id, StringComparison.Ordinal))
        {
            return RedirectToAction(nameof(Profile));
        }

        var targetUser = await userManager.FindByIdAsync(id);
        if (targetUser is null)
        {
            return NotFound();
        }

        var claims = await userManager.GetClaimsAsync(targetUser);
        var isProfessor = await userManager.IsInRoleAsync(targetUser, AppRoles.Professor);

        var posts = await db.Posts
            .AsNoTracking()
            .Where(p => p.AuthorId == id)
            .OrderByDescending(p => p.Id)
            .Take(10)
            .Select(p => new E_PANEL.ViewModels.Account.PublicProfilePostViewModel
            {
                Id = p.Id,
                Title = p.Title,
                ContentPreview = p.Content.Length <= 140 ? p.Content : p.Content.Substring(0, 137) + "...",
                PostType = p.PostType,
                Score = p.Score,
                CreatedAt = p.CreatedAt
            })
            .ToListAsync();

        var postCount = await db.Posts.CountAsync(p => p.AuthorId == id);
        var complaintCount = await db.Complaints.CountAsync(c => c.AuthorId == id);

        var model = new E_PANEL.ViewModels.Account.PublicProfileViewModel
        {
            UserId = targetUser.Id,
            FullName = targetUser.FullName,
            Initial = GetInitial(targetUser.FullName),
            AvatarPath = claims.FirstOrDefault(c => c.Type == ProfileClaimTypes.AvatarPath)?.Value ?? string.Empty,
            Bio = claims.FirstOrDefault(c => c.Type == ProfileClaimTypes.Bio)?.Value,
            EtecNumber = targetUser.EtecNumber,
            IsProfessor = isProfessor,
            PostCount = postCount,
            ComplaintCount = complaintCount,
            RecentPosts = posts
        };

        ViewData["Title"] = $"Perfil de {targetUser.FullName}";
        return View(model);
    }

    private async Task<ProfileViewModel> BuildProfileViewModelAsync(ApplicationUser user)
    {
        var claims = await userManager.GetClaimsAsync(user);
        var model = new ProfileViewModel
        {
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            EtecNumber = user.EtecNumber,
            Bio = claims.FirstOrDefault(c => c.Type == ProfileClaimTypes.Bio)?.Value,
            AvatarPath = claims.FirstOrDefault(c => c.Type == ProfileClaimTypes.AvatarPath)?.Value ?? string.Empty,
            Initial = GetInitial(user.FullName),
            IsProfessor = await userManager.IsInRoleAsync(user, AppRoles.Professor)
        };

        await PopulateProfileActivityAsync(model, user.Id);
        return model;
    }

    private async Task PopulateProfileIdentityAsync(ProfileViewModel model, ApplicationUser user)
    {
        var claims = await userManager.GetClaimsAsync(user);
        model.AvatarPath = claims.FirstOrDefault(c => c.Type == ProfileClaimTypes.AvatarPath)?.Value ?? string.Empty;
        model.Initial = GetInitial(model.FullName);
        model.IsProfessor = await userManager.IsInRoleAsync(user, AppRoles.Professor);
    }

    private async Task PopulateProfileActivityAsync(ProfileViewModel model, string userId)
    {
        var posts = await db.Posts
            .AsNoTracking()
            .Where(p => p.AuthorId == userId)
            .Select(p => new
            {
                p.Id,
                p.Title,
                p.Content,
                p.PostType,
                p.Score,
                p.CreatedAt
            })
            .ToListAsync();

        model.Posts = posts
            .OrderByDescending(post => post.CreatedAt)
            .Take(12)
            .Select(post => new ProfilePostViewModel
            {
                Id = post.Id,
                Title = post.Title,
                ContentPreview = CreatePreview(post.Content),
                PostType = post.PostType,
                Score = post.Score,
                CreatedAt = post.CreatedAt
            })
            .ToList();

        var complaints = await db.Complaints
            .AsNoTracking()
            .Where(c => c.AuthorId == userId)
            .Select(c => new
            {
                c.Id,
                c.Title,
                c.Content,
                c.Score,
                c.CreatedAt
            })
            .ToListAsync();

        model.Complaints = complaints
            .OrderByDescending(complaint => complaint.CreatedAt)
            .Take(8)
            .Select(complaint => new ProfileComplaintViewModel
            {
                Id = complaint.Id,
                Title = complaint.Title,
                ContentPreview = CreatePreview(complaint.Content),
                Score = complaint.Score,
                CreatedAt = complaint.CreatedAt
            })
            .ToList();
    }

    private async Task<IdentityResult> SyncBioClaimAsync(ApplicationUser user, IList<Claim> claims, string? bio)
    {
        var bioClaim = claims.FirstOrDefault(c => c.Type == ProfileClaimTypes.Bio);
        var normalizedBio = string.IsNullOrWhiteSpace(bio) ? null : bio.Trim();

        if (string.IsNullOrWhiteSpace(normalizedBio))
        {
            if (bioClaim is null)
            {
                return IdentityResult.Success;
            }

            return await userManager.RemoveClaimAsync(user, bioClaim);
        }

        if (bioClaim is null)
        {
            return await userManager.AddClaimAsync(user, new Claim(ProfileClaimTypes.Bio, normalizedBio));
        }

        if (string.Equals(bioClaim.Value, normalizedBio, StringComparison.Ordinal))
        {
            return IdentityResult.Success;
        }

        return await userManager.ReplaceClaimAsync(user, bioClaim, new Claim(ProfileClaimTypes.Bio, normalizedBio));
    }

    private async Task<IdentityResult> SyncAvatarClaimAsync(
        ApplicationUser user,
        IList<Claim> claims,
        IFormFile? avatarFile,
        bool removeAvatar)
    {
        var avatarClaim = claims.FirstOrDefault(c => c.Type == ProfileClaimTypes.AvatarPath);

        if (removeAvatar && avatarClaim is not null)
        {
            DeleteAvatarFileIfExists(avatarClaim.Value);
            return await userManager.RemoveClaimAsync(user, avatarClaim);
        }

        if (avatarFile is null || avatarFile.Length == 0)
        {
            return IdentityResult.Success;
        }

        var extension = Path.GetExtension(avatarFile.FileName);
        var uploadsFolder = Path.Combine(environment.WebRootPath, "uploads", "profiles");
        Directory.CreateDirectory(uploadsFolder);

        var fileName = $"{user.Id}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}{extension.ToLowerInvariant()}";
        var fullFilePath = Path.Combine(uploadsFolder, fileName);

        await using (var stream = System.IO.File.Create(fullFilePath))
        {
            await avatarFile.CopyToAsync(stream);
        }

        var webPath = $"/uploads/profiles/{fileName}";

        if (avatarClaim is null)
        {
            return await userManager.AddClaimAsync(user, new Claim(ProfileClaimTypes.AvatarPath, webPath));
        }

        DeleteAvatarFileIfExists(avatarClaim.Value);
        return await userManager.ReplaceClaimAsync(user, avatarClaim, new Claim(ProfileClaimTypes.AvatarPath, webPath));
    }

    private bool ValidateAvatarUpload(IFormFile avatarFile, out string error)
    {
        var extension = Path.GetExtension(avatarFile.FileName).ToLowerInvariant();
        if (!AllowedAvatarExtensions.Contains(extension))
        {
            error = "Formato inválido. Use JPG, PNG ou WEBP.";
            return false;
        }

        if (!avatarFile.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            error = "Apenas arquivos de imagem são permitidos.";
            return false;
        }

        if (avatarFile.Length > MaxAvatarFileSize)
        {
            error = "A imagem deve ter no máximo 2 MB.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private void DeleteAvatarFileIfExists(string? avatarPath)
    {
        if (string.IsNullOrWhiteSpace(avatarPath) || !avatarPath.StartsWith("/uploads/profiles/", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var relativePath = avatarPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var filePath = Path.Combine(environment.WebRootPath, relativePath);
        if (System.IO.File.Exists(filePath))
        {
            System.IO.File.Delete(filePath);
        }
    }

    private static string CreatePreview(string content)
    {
        var normalized = content.Trim();
        return normalized.Length <= 140 ? normalized : $"{normalized[..137]}...";
    }

    private static string GetInitial(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return "U";
        }

        return fullName.Trim()[0].ToString().ToUpperInvariant();
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }
}
