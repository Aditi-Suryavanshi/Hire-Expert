using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HireExpert.Models;

public class CandidateSkill
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int CandidateProfileId { get; set; }

    [ForeignKey(nameof(CandidateProfileId))]
    public CandidateProfile CandidateProfile { get; set; } = null!;

    [Required, MaxLength(80)]
    public string SkillName { get; set; } = string.Empty;

    [MaxLength(40)]
    public string? ProficiencyLevel { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
