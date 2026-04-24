namespace E_PANEL.ViewModels.Posts;

public class PostReactionViewModel
{
    public string Emoji { get; set; } = string.Empty;
    public int Count { get; set; }
    public bool IsSelectedByCurrentUser { get; set; }
}
