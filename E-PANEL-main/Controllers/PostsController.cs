using E_PANEL.Data;
using E_PANEL.Infrastructure;
using E_PANEL.Models;
using E_PANEL.ViewModels.Posts;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace E_PANEL.Controllers;

[Authorize]
public class PostsController(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager) : Controller
{
    private static readonly string[] AllowedReactions =
    [
        "👍",
        "❤️",
        "😂",
        "🔥",
        "👏",
        "😮",
        "😢",
        "😡"
    ];

    [HttpGet]
    public IActionResult Create()
    {
        return View(new CreatePostViewModel());
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var post = await db.Posts
            .AsNoTracking()
            .Where(p => p.Id == id && p.EtecNumber == user.EtecNumber)
            .Select(p => new
            {
                p.Id,
                p.Title,
                p.Content,
                p.PostType,
                p.Score,
                p.CreatedAt,
                p.AuthorId,
                AuthorName = p.Author != null ? p.Author.FullName : "Usuário"
            })
            .FirstOrDefaultAsync();

        if (post is null)
        {
            return NotFound();
        }

        var comments = await db.PostComments
            .AsNoTracking()
            .Where(c => c.PostId == id)
            .Select(c => new
            {
                c.Id,
                c.Content,
                c.CreatedAt,
                c.AuthorId,
                AuthorName = c.Author != null ? c.Author.FullName : "Usuário"
            })
            .ToListAsync();

        var reactions = await db.PostReactions
            .AsNoTracking()
            .Where(r => r.PostId == id)
            .Select(r => new
            {
                r.Emoji,
                r.UserId
            })
            .ToListAsync();

        var authorIds = comments
            .Select(c => c.AuthorId)
            .Append(post.AuthorId)
            .Where(idValue => !string.IsNullOrWhiteSpace(idValue))
            .Distinct()
            .ToList();

        var avatarLookup = await LoadAvatarLookupAsync(authorIds);

        var model = new PostDetailsViewModel
        {
            Id = post.Id,
            Title = post.Title,
            Content = post.Content,
            PostType = post.PostType,
            Score = post.Score,
            CreatedAt = post.CreatedAt,
            AuthorId = post.AuthorId,
            AuthorName = post.AuthorName,
            AuthorAvatarPath = avatarLookup.GetValueOrDefault(post.AuthorId, string.Empty),
            Comments = comments
                .OrderBy(comment => comment.CreatedAt)
                .Select(comment => new PostCommentItemViewModel
                {
                    Id = comment.Id,
                    Content = comment.Content,
                    CreatedAt = comment.CreatedAt,
                    AuthorId = comment.AuthorId,
                    AuthorName = comment.AuthorName,
                    AuthorAvatarPath = avatarLookup.GetValueOrDefault(comment.AuthorId, string.Empty)
                })
                .ToList()
        };

        model.Reactions = BuildReactionSummary(reactions, user.Id);

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreatePostViewModel model)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var isProfessor = await userManager.IsInRoleAsync(user, AppRoles.Professor);
        if (!isProfessor && model.PostType != PostType.Regular)
        {
            ModelState.AddModelError(string.Empty, "Apenas professores podem publicar avisos e eventos.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        db.Posts.Add(new Post
        {
            Title = model.Title.Trim(),
            Content = model.Content.Trim(),
            PostType = model.PostType,
            EtecNumber = user.EtecNumber,
            AuthorId = user.Id
        });

        await db.SaveChangesAsync();
        TempData["Success"] = "Postagem publicada com sucesso.";
        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Vote([FromBody] VoteRequest request)
    {
        if (request.Value is not (1 or -1))
        {
            return BadRequest("Voto inválido.");
        }

        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var post = await db.Posts
            .FirstOrDefaultAsync(p => p.Id == request.Id && p.EtecNumber == user.EtecNumber);

        if (post is null)
        {
            return NotFound();
        }

        if (post.PostType is not PostType.Regular)
        {
            return BadRequest("Avisos e eventos não aceitam votos.");
        }

        var vote = await db.PostVotes
            .FirstOrDefaultAsync(v => v.PostId == post.Id && v.UserId == user.Id);

        var userVote = request.Value;
        if (vote is null)
        {
            db.PostVotes.Add(new PostVote
            {
                PostId = post.Id,
                UserId = user.Id,
                Value = request.Value
            });
            post.Score += request.Value;
        }
        else if (vote.Value == request.Value)
        {
            post.Score -= vote.Value;
            db.PostVotes.Remove(vote);
            userVote = 0;
        }
        else
        {
            post.Score += request.Value * 2;
            vote.Value = request.Value;
        }

        await db.SaveChangesAsync();
        return Json(new { score = post.Score, userVote });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(int id, string content)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var post = await db.Posts
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id && p.EtecNumber == user.EtecNumber);

        if (post is null)
        {
            return NotFound();
        }

        var normalizedContent = content?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedContent))
        {
            TempData["Error"] = "Escreva um comentário antes de enviar.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (normalizedContent.Length > 1200)
        {
            TempData["Error"] = "O comentário pode ter no máximo 1200 caracteres.";
            return RedirectToAction(nameof(Details), new { id });
        }

        db.PostComments.Add(new PostComment
        {
            PostId = id,
            AuthorId = user.Id,
            Content = normalizedContent
        });

        await db.SaveChangesAsync();
        TempData["Success"] = "Comentário enviado.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> React(int id, string emoji)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var post = await db.Posts
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id && p.EtecNumber == user.EtecNumber);

        if (post is null)
        {
            return NotFound();
        }

        var normalizedEmoji = (emoji ?? string.Empty).Trim();
        if (!AllowedReactions.Contains(normalizedEmoji))
        {
            TempData["Error"] = "Reação inválida.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var existingReaction = await db.PostReactions
            .FirstOrDefaultAsync(r => r.PostId == id && r.UserId == user.Id);

        if (existingReaction is null)
        {
            db.PostReactions.Add(new PostReaction
            {
                PostId = id,
                UserId = user.Id,
                Emoji = normalizedEmoji
            });
        }
        else if (string.Equals(existingReaction.Emoji, normalizedEmoji, StringComparison.Ordinal))
        {
            db.PostReactions.Remove(existingReaction);
        }
        else
        {
            existingReaction.Emoji = normalizedEmoji;
        }

        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { id });
    }

    public sealed class VoteRequest
    {
        public int Id { get; set; }
        public int Value { get; set; }
    }

    private async Task<Dictionary<string, string>> LoadAvatarLookupAsync(IEnumerable<string> userIds)
    {
        var ids = userIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct()
            .ToList();

        if (ids.Count == 0)
        {
            return new Dictionary<string, string>();
        }

        return await db.UserClaims
            .AsNoTracking()
            .Where(claim => ids.Contains(claim.UserId) && claim.ClaimType == ProfileClaimTypes.AvatarPath)
            .GroupBy(claim => claim.UserId)
            .Select(group => new
            {
                UserId = group.Key,
                AvatarPath = group
                    .OrderByDescending(claim => claim.Id)
                    .Select(claim => claim.ClaimValue)
                    .FirstOrDefault() ?? string.Empty
            })
            .ToDictionaryAsync(item => item.UserId, item => item.AvatarPath);
    }

    private static List<PostReactionViewModel> BuildReactionSummary(
        IEnumerable<dynamic> reactions,
        string currentUserId)
    {
        var reactionList = reactions.ToList();
        var reactionGroups = AllowedReactions.Select(emoji =>
        {
            var count = reactionList.Count(reaction => reaction.Emoji == emoji);
            var isSelected = reactionList.Any(reaction => reaction.Emoji == emoji && reaction.UserId == currentUserId);

            return new PostReactionViewModel
            {
                Emoji = emoji,
                Count = count,
                IsSelectedByCurrentUser = isSelected
            };
        }).ToList();

        var customEmojis = reactionList
            .Select(reaction => (string)reaction.Emoji)
            .Where(emoji => !AllowedReactions.Contains(emoji))
            .Distinct()
            .ToList();

        foreach (var emoji in customEmojis)
        {
            var count = reactionList.Count(reaction => reaction.Emoji == emoji);
            var isSelected = reactionList.Any(reaction => reaction.Emoji == emoji && reaction.UserId == currentUserId);

            reactionGroups.Add(new PostReactionViewModel
            {
                Emoji = emoji,
                Count = count,
                IsSelectedByCurrentUser = isSelected
            });
        }

        return reactionGroups;
    }
}
