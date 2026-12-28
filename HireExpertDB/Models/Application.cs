using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HireExpert.Models;

public class Application
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int JobId { get; set; }

    [ForeignKey(nameof(JobId))]
    public Job Job { get; set; } = null!;

    [Required]
    public int CandidateProfileId { get; set; }

    [ForeignKey(nameof(CandidateProfileId))]
    public CandidateProfile CandidateProfile { get; set; } = null!;

    public int? ResumeId { get; set; }

    [ForeignKey(nameof(ResumeId))]
    public Resume? Resume { get; set; }

    [MaxLength(2000)]
    public string? CoverLetter { get; set; }

    public ApplicationStatus Status { get; set; } = ApplicationStatus.Applied;

    [MaxLength(1000)]
    public string? RecruiterNotes { get; set; }

    public DateTime AppliedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAtUtc { get; set; }

    public ICollection<Interview> Interviews { get; set; } = new List<Interview>();
}
