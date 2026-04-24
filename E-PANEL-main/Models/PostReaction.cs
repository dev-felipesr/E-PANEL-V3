using System.ComponentModel.DataAnnotations;

namespace E_PANEL.Models;

public class PostReaction
{
    public int Id { get; set; }

    [Required]
    [MaxLength(16)]
    public string Emoji { get; set; } = string.Empty;

    public int PostId { get; set; }
    public Post? Post { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser? User { get; set; }
}
