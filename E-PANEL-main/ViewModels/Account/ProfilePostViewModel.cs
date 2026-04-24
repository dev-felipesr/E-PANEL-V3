using E_PANEL.Models;

namespace E_PANEL.ViewModels.Account;

public class ProfilePostViewModel
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ContentPreview { get; set; } = string.Empty;
    public PostType PostType { get; set; }
    public int Score { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
