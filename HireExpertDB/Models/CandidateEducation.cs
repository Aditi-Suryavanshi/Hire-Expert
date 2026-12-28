using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HireExpert.Models;

public class CandidateEducation
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int CandidateProfileId { get; set; }

    [ForeignKey(nameof(CandidateProfileId))]
    public CandidateProfile CandidateProfile { get; set; } = null!;

    [Required, MaxLength(150)]
    public string Degree { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Institution { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? Specialization { get; set; }

    public int PassingYear { get; set; }

    [MaxLength(40)]
    public string? Score { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
