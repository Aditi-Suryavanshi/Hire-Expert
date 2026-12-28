using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HireExpert.Models;

public class CandidateExperience
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int CandidateProfileId { get; set; }

    [ForeignKey(nameof(CandidateProfileId))]
    public CandidateProfile CandidateProfile { get; set; } = null!;

    [Required, MaxLength(180)]
    public string CompanyName { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string JobTitle { get; set; } = string.Empty;

    public DateTime StartDate { get; set; }

    public DateTime? EndDate { get; set; }

    public bool IsCurrentlyWorking { get; set; } = false;

    [MaxLength(2000)]
    public string? Responsibilities { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
