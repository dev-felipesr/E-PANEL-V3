using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace E_PANEL.ViewModels.Account;

public class ProfileViewModel
{
    [Required(ErrorMessage = "Nome é obrigatório.")]
    [Display(Name = "Nome completo")]
    [MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email é obrigatório.")]
    [EmailAddress]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Código da ETEC é obrigatório.")]
    [Display(Name = "Código da ETEC")]
    [MaxLength(20)]
    public string EtecNumber { get; set; } = string.Empty;

    [Display(Name = "Biografia")]
    [MaxLength(300, ErrorMessage = "A biografia pode ter no máximo 300 caracteres.")]
    public string? Bio { get; set; }

    [Display(Name = "Foto de perfil")]
    public IFormFile? AvatarFile { get; set; }

    [Display(Name = "Remover foto atual")]
    public bool RemoveAvatar { get; set; }

    public string AvatarPath { get; set; } = string.Empty;
    public string Initial { get; set; } = "U";
    public bool IsProfessor { get; set; }

    public List<ProfilePostViewModel> Posts { get; set; } = [];
    public List<ProfileComplaintViewModel> Complaints { get; set; } = [];
}
