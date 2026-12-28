using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HireExpert.Models;

public class CandidateProfile
{
    [Key]
    public int Id { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;

    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;

    [MaxLength(260)]
    public string? ProfilePhotoPath { get; set; }

    public DateTime? DateOfBirth { get; set; }

    [MaxLength(30)]
    public string? Gender { get; set; }

    [MaxLength(120)]
    public string? CurrentLocation { get; set; }

    [MaxLength(300)]
    public string? Address { get; set; }

    [MaxLength(150)]
    public string? ProfessionalTitle { get; set; }

    [MaxLength(2000)]
    public string? CareerSummary { get; set; }

    [Column(TypeName = "decimal(4,1)")]
    public decimal TotalExperienceYears { get; set; } = 0;

    [MaxLength(150)]
    public string? CurrentCompany { get; set; }

    [Column(TypeName = "decimal(14,2)")]
    public decimal? ExpectedSalary { get; set; }

    [MaxLength(150)]
    public string? PreferredLocation { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAtUtc { get; set; }

    // Navigation properties
    public ICollection<CandidateEducation> Educations { get; set; } = new List<CandidateEducation>();
    public ICollection<CandidateExperience> Experiences { get; set; } = new List<CandidateExperience>();
    public ICollection<CandidateSkill> Skills { get; set; } = new List<CandidateSkill>();
    public ICollection<Resume> Resumes { get; set; } = new List<Resume>();
    public ICollection<Application> Applications { get; set; } = new List<Application>();
    public ICollection<SavedJob> SavedJobs { get; set; } = new List<SavedJob>();

    [NotMapped]
    public int ProfileCompletionPercentage
    {
        get
        {
            var score = 0;
            if (!string.IsNullOrWhiteSpace(User?.FullName)) score += 10;
            if (!string.IsNullOrWhiteSpace(User?.MobileNumber)) score += 5;
            if (!string.IsNullOrWhiteSpace(ProfilePhotoPath)) score += 10;
            if (!string.IsNullOrWhiteSpace(CurrentLocation)) score += 5;
            if (!string.IsNullOrWhiteSpace(ProfessionalTitle)) score += 10;
            if (!string.IsNullOrWhiteSpace(CareerSummary)) score += 10;
            if (ExpectedSalary.HasValue || !string.IsNullOrWhiteSpace(PreferredLocation)) score += 5;
            if (Skills.Count > 0) score += 15;
            if (Educations.Count > 0) score += 10;
            if (Experiences.Count > 0) score += 5;
            if (Resumes.Count > 0) score += 15;
            return Math.Min(100, score);
        }
    }
}
