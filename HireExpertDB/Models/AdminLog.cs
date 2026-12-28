using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HireExpert.Models;

public class AdminLog
{
    [Key]
    public int Id { get; set; }

    [Required]
    public string AdminUserId { get; set; } = string.Empty;

    [ForeignKey(nameof(AdminUserId))]
    public ApplicationUser AdminUser { get; set; } = null!;

    [Required, MaxLength(120)]
    public string Action { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string RelatedEntity { get; set; } = string.Empty;

    [MaxLength(120)]
    public string? RelatedEntityId { get; set; }

    [Required, MaxLength(1000)]
    public string Description { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
