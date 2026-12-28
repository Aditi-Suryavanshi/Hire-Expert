using System.ComponentModel.DataAnnotations;
using HireExpert.Models;

namespace HireExpert.ViewModels;

public class CandidateDashboardViewModel
{
    public CandidateProfile Profile { get; set; } = null!;
    public int TotalApplied { get; set; }
    public int PendingCount { get; set; }
    public int ShortlistedCount { get; set; }
    public int InterviewScheduledCount { get; set; }
    public int SelectedCount { get; set; }
    public int SavedJobsCount { get; set; }
    public int ProfileCompletion { get; set; }
    public List<Application> RecentApplications { get; set; } = new();
    public List<Job> RecommendedJobs { get; set; } = new();
    public List<Notification> RecentNotifications { get; set; } = new();
    public List<Interview> UpcomingInterviews { get; set; } = new();
}

public class CandidateProfileEditViewModel
{
    [Required, MaxLength(120)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    [Phone, MaxLength(20)]
    [Display(Name = "Mobile Number")]
    public string? MobileNumber { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Date of Birth")]
    public DateTime? DateOfBirth { get; set; }

    [MaxLength(30)]
    public string? Gender { get; set; }

    [MaxLength(120)]
    [Display(Name = "Current Location")]
    public string? CurrentLocation { get; set; }

    [MaxLength(300)]
    public string? Address { get; set; }

    [MaxLength(150)]
    [Display(Name = "Professional Title")]
    public string? ProfessionalTitle { get; set; }

    [MaxLength(2000)]
    [Display(Name = "Career Summary")]
    public string? CareerSummary { get; set; }

    [Range(0, 60)]
    [Display(Name = "Total Experience (Years)")]
    public decimal TotalExperienceYears { get; set; }

    [MaxLength(150)]
    [Display(Name = "Current Company")]
    public string? CurrentCompany { get; set; }

    [Range(0, 100000000)]
    [Display(Name = "Expected Annual Salary (₹)")]
    public decimal? ExpectedSalary { get; set; }

    [MaxLength(150)]
    [Display(Name = "Preferred Location")]
    public string? PreferredLocation { get; set; }

    public string? ProfilePhotoPath { get; set; }
    public IFormFile? ProfilePhotoFile { get; set; }

    public int ProfileCompletion { get; set; }
    public List<CandidateSkill> Skills { get; set; } = new();
    public List<CandidateEducation> Educations { get; set; } = new();
    public List<CandidateExperience> Experiences { get; set; } = new();
}

public class CandidateEducationInputModel
{
    [Required, MaxLength(150)]
    public string Degree { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Institution { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? Specialization { get; set; }

    [Range(1950, 2035)]
    public int PassingYear { get; set; } = DateTime.UtcNow.Year;

    [MaxLength(40)]
    public string? Score { get; set; }
}

public class CandidateExperienceInputModel
{
    [Required, MaxLength(180)]
    public string CompanyName { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string JobTitle { get; set; } = string.Empty;

    [Required, DataType(DataType.Date)]
    public DateTime StartDate { get; set; } = DateTime.UtcNow.Date;

    [DataType(DataType.Date)]
    public DateTime? EndDate { get; set; }

    public bool IsCurrentlyWorking { get; set; }

    [MaxLength(2000)]
    public string? Responsibilities { get; set; }
}
