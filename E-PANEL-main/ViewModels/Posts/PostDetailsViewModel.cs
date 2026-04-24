using E_PANEL.Models;

namespace E_PANEL.ViewModels.Posts;

public class PostDetailsViewModel
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public PostType PostType { get; set; }
    public int Score { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public string AuthorId { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorAvatarPath { get; set; } = string.Empty;

    public List<PostCommentItemViewModel> Comments { get; set; } = [];
    public List<PostReactionViewModel> Reactions { get; set; } = [];
}
