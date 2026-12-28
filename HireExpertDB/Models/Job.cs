using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HireExpert.Models;

public class Job
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int RecruiterProfileId { get; set; }

    [ForeignKey(nameof(RecruiterProfileId))]
    public RecruiterProfile RecruiterProfile { get; set; } = null!;

    [Required]
    public int CompanyProfileId { get; set; }

    [ForeignKey(nameof(CompanyProfileId))]
    public CompanyProfile CompanyProfile { get; set; } = null!;

    [Required]
    public int CategoryId { get; set; }

    [ForeignKey(nameof(CategoryId))]
    public JobCategory Category { get; set; } = null!;

    [Required, MaxLength(180)]
    public string Title { get; set; } = string.Empty;

    public int NumberOfOpenings { get; set; } = 1;

    public EmploymentType EmploymentType { get; set; } = EmploymentType.FullTime;

    public WorkMode WorkMode { get; set; } = WorkMode.Onsite;

    [Required, MaxLength(4000)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(3000)]
    public string? Responsibilities { get; set; }

    [MaxLength(2500)]
    public string? Qualifications { get; set; }

    [MaxLength(1500)]
    public string? Benefits { get; set; }

    [Required, MaxLength(1000)]
    public string RequiredSkills { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? PreferredSkills { get; set; }

    [Column(TypeName = "decimal(4,1)")]
    public decimal MinExperienceYears { get; set; } = 0;

    [Column(TypeName = "decimal(4,1)")]
    public decimal MaxExperienceYears { get; set; } = 0;

    [Column(TypeName = "decimal(14,2)")]
    public decimal? MinSalary { get; set; }

    [Column(TypeName = "decimal(14,2)")]
    public decimal? MaxSalary { get; set; }

    public SalaryPeriod SalaryPeriod { get; set; } = SalaryPeriod.Annual;

    [MaxLength(100)]
    public string Country { get; set; } = "India";

    [MaxLength(100)]
    public string? State { get; set; }

    [Required, MaxLength(100)]
    public string City { get; set; } = string.Empty;

    [MaxLength(300)]
    public string? FullAddress { get; set; }

    public DateTime ApplicationDeadlineUtc { get; set; }

    [MaxLength(150), EmailAddress]
    public string? ContactEmail { get; set; }

    [MaxLength(1000)]
    public string? AdditionalInstructions { get; set; }

    public JobStatus Status { get; set; } = JobStatus.PendingApproval;

    public bool IsActive { get; set; } = true;

    public bool IsFeatured { get; set; } = false;

    [MaxLength(500)]
    public string? RejectionReason { get; set; }

    public DateTime? ApprovedAtUtc { get; set; }

    [MaxLength(450)]
    public string? ApprovedByAdminId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAtUtc { get; set; }

    // Navigation properties
    public ICollection<Application> Applications { get; set; } = new List<Application>();
    public ICollection<SavedJob> SavedJobs { get; set; } = new List<SavedJob>();

    [NotMapped]
    public string SalaryDisplay
    {
        get
        {
            var suffix = SalaryPeriod switch
            {
                SalaryPeriod.Monthly => "/mo",
                SalaryPeriod.Hourly => "/hr",
                _ => "/yr"
            };
            if (MinSalary.HasValue && MaxSalary.HasValue)
                return $"₹{MinSalary.Value:N0} – ₹{MaxSalary.Value:N0}{suffix}";
            if (MinSalary.HasValue)
                return $"From ₹{MinSalary.Value:N0}{suffix}";
            if (MaxSalary.HasValue)
                return $"Up to ₹{MaxSalary.Value:N0}{suffix}";
            return "Competitive";
        }
    }

    [NotMapped]
    public string ExperienceDisplay =>
        MaxExperienceYears > MinExperienceYears
            ? $"{MinExperienceYears:0.#}–{MaxExperienceYears:0.#} yrs"
            : MinExperienceYears == 0 && MaxExperienceYears == 0
                ? "Fresher / 0 yrs"
                : $"{MinExperienceYears:0.#}+ yrs";

    [NotMapped]
    public string LocationDisplay =>
        WorkMode == WorkMode.Remote ? "Remote" : string.Join(", ", new[] { City, State }.Where(s => !string.IsNullOrWhiteSpace(s)));

    [NotMapped]
    public bool IsAcceptingApplications =>
        Status == JobStatus.Approved && IsActive && ApplicationDeadlineUtc >= DateTime.UtcNow;
}
