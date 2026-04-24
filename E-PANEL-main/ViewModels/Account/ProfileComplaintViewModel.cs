namespace E_PANEL.ViewModels.Account;

public class ProfileComplaintViewModel
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ContentPreview { get; set; } = string.Empty;
    public int Score { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
