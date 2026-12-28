using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HireExpert.Models;

public class RecruiterProfile
{
    [Key]
    public int Id { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;

    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;

    [MaxLength(120)]
    public string? Designation { get; set; }

    public RecruiterVerificationStatus VerificationStatus { get; set; } = RecruiterVerificationStatus.Pending;

    [MaxLength(500)]
    public string? VerificationNotes { get; set; }

    public DateTime? VerifiedAtUtc { get; set; }

    [MaxLength(450)]
    public string? VerifiedByAdminId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAtUtc { get; set; }

    // Navigation properties
    public CompanyProfile? CompanyProfile { get; set; }
    public ICollection<Job> Jobs { get; set; } = new List<Job>();
}
