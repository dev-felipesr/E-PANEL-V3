using E_PANEL.Models;

namespace E_PANEL.ViewModels.Account;

public class PublicProfileViewModel
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Initial { get; set; } = "U";
    public string AvatarPath { get; set; } = string.Empty;
    public string? Bio { get; set; }
    public string EtecNumber { get; set; } = string.Empty;
    public bool IsProfessor { get; set; }
    public int PostCount { get; set; }
    public int ComplaintCount { get; set; }
    public List<PublicProfilePostViewModel> RecentPosts { get; set; } = [];
}

public class PublicProfilePostViewModel
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ContentPreview { get; set; } = string.Empty;
    public PostType PostType { get; set; }
    public int Score { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
