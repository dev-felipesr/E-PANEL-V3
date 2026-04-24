namespace E_PANEL.ViewModels.Posts;

public class PostCommentItemViewModel
{
    public int Id { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public string AuthorId { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorAvatarPath { get; set; } = string.Empty;
}
