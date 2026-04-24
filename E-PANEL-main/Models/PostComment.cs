using System.ComponentModel.DataAnnotations;

namespace E_PANEL.Models;

public class PostComment
{
    public int Id { get; set; }

    [Required]
    [MaxLength(1200)]
    public string Content { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public int PostId { get; set; }
    public Post? Post { get; set; }

    [Required]
    public string AuthorId { get; set; } = string.Empty;
    public ApplicationUser? Author { get; set; }
}
