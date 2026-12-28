using System.ComponentModel.DataAnnotations;
using HireExpert.Models;

namespace HireExpert.ViewModels;

public class RecruiterDashboardViewModel
{
    public RecruiterProfile RecruiterProfile { get; set; } = null!;
    public CompanyProfile? CompanyProfile { get; set; }
    public int TotalJobsPosted { get; set; }
    public int ActiveJobs { get; set; }
    public int PendingApprovalJobs { get; set; }
    public int TotalApplications { get; set; }
    public int ShortlistedCandidates { get; set; }
    public int InterviewsScheduled { get; set; }
    public List<Application> RecentApplications { get; set; } = new();
    public List<Job> RecentJobs { get; set; } = new();
    public List<Interview> UpcomingInterviews { get; set; } = new();
    public List<Notification> RecentNotifications { get; set; } = new();
    public List<string> ApplicationStatusLabels { get; set; } = new();
    public List<int> ApplicationStatusCounts { get; set; } = new();
}

public class CompanyProfileEditViewModel
{
    [Required, MaxLength(180)]
    [Display(Name = "Company Name")]
    public string CompanyName { get; set; } = string.Empty;

    [Url, MaxLength(260)]
    public string? Website { get; set; }

    [MaxLength(120)]
    public string? Industry { get; set; }

    [MaxLength(60)]
    [Display(Name = "Company Size")]
    public string? CompanySize { get; set; }

    [Range(1800, 2030)]
    [Display(Name = "Founded Year")]
    public int? FoundedYear { get; set; }

    [MaxLength(300)]
    public string? Address { get; set; }

    [MaxLength(100)]
    public string? City { get; set; }

    [MaxLength(100)]
    public string? State { get; set; }

    [MaxLength(100)]
    public string? Country { get; set; }

    [MaxLength(2500)]
    public string? Description { get; set; }

    [EmailAddress, MaxLength(150)]
    [Display(Name = "Contact Email")]
    public string? ContactEmail { get; set; }

    [MaxLength(25)]
    [Display(Name = "Contact Number")]
    public string? ContactNumber { get; set; }

    public string? LogoPath { get; set; }
    public IFormFile? LogoFile { get; set; }

    public RecruiterVerificationStatus VerificationStatus { get; set; }
    public string? VerificationNotes { get; set; }
}

public class PostJobViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Job title is required."), MaxLength(180)]
    [Display(Name = "Job Title")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select a job category.")]
    [Display(Name = "Job Category")]
    public int CategoryId { get; set; }

    [Range(1, 500, ErrorMessage = "Openings must be between 1 and 500.")]
    [Display(Name = "Number of Openings")]
    public int NumberOfOpenings { get; set; } = 1;

    [Required]
    [Display(Name = "Employment Type")]
    public EmploymentType EmploymentType { get; set; } = EmploymentType.FullTime;

    [Required, MaxLength(4000)]
    [Display(Name = "Job Description")]
    public string Description { get; set; } = string.Empty;

    [MaxLength(3000)]
    public string? Responsibilities { get; set; }

    [MaxLength(2500)]
    [Display(Name = "Required Qualifications")]
    public string? Qualifications { get; set; }

    [MaxLength(1500)]
    public string? Benefits { get; set; }

    [Required(ErrorMessage = "Required skills are mandatory."), MaxLength(1000)]
    [Display(Name = "Required Skills (comma-separated)")]
    public string RequiredSkills { get; set; } = string.Empty;

    [MaxLength(1000)]
    [Display(Name = "Preferred Skills (comma-separated)")]
    public string? PreferredSkills { get; set; }

    [Range(0, 50)]
    [Display(Name = "Minimum Experience (Years)")]
    public decimal MinExperienceYears { get; set; } = 0;

    [Range(0, 50)]
    [Display(Name = "Maximum Experience (Years)")]
    public decimal MaxExperienceYears { get; set; } = 2;

    [Range(0, 100000000)]
    [Display(Name = "Minimum Salary (₹)")]
    public decimal? MinSalary { get; set; }

    [Range(0, 100000000)]
    [Display(Name = "Maximum Salary (₹)")]
    public decimal? MaxSalary { get; set; }

    [Display(Name = "Salary Period")]
    public SalaryPeriod SalaryPeriod { get; set; } = SalaryPeriod.Annual;

    [Required, MaxLength(100)]
    public string Country { get; set; } = "India";

    [MaxLength(100)]
    public string? State { get; set; }

    [Required, MaxLength(100)]
    public string City { get; set; } = string.Empty;

    [Display(Name = "Work Mode")]
    public WorkMode WorkMode { get; set; } = WorkMode.Hybrid;

    [MaxLength(300)]
    [Display(Name = "Full Address")]
    public string? FullAddress { get; set; }

    [Required, DataType(DataType.Date)]
    [Display(Name = "Application Deadline")]
    public DateTime ApplicationDeadline { get; set; } = DateTime.UtcNow.AddDays(30).Date;

    [EmailAddress, MaxLength(150)]
    [Display(Name = "Contact Email")]
    public string? ContactEmail { get; set; }

    [MaxLength(1000)]
    [Display(Name = "Additional Instructions")]
    public string? AdditionalInstructions { get; set; }

    public List<JobCategory> Categories { get; set; } = new();
    public string CompanyName { get; set; } = string.Empty;
}

public class ScheduleInterviewViewModel
{
    [Required]
    public int ApplicationId { get; set; }

    public string CandidateName { get; set; } = string.Empty;
    public string JobTitle { get; set; } = string.Empty;

    [Required, DataType(DataType.Date)]
    [Display(Name = "Interview Date")]
    public DateTime InterviewDate { get; set; } = DateTime.UtcNow.AddDays(2).Date;

    [Required, DataType(DataType.Time)]
    [Display(Name = "Interview Time")]
    public TimeSpan InterviewTime { get; set; } = new TimeSpan(10, 30, 0);

    [Required]
    [Display(Name = "Interview Mode")]
    public InterviewMode Mode { get; set; } = InterviewMode.VideoCall;

    [Required, MaxLength(400)]
    [Display(Name = "Meeting Link or Location")]
    public string MeetingLinkOrLocation { get; set; } = string.Empty;

    [MaxLength(1500)]
    [Display(Name = "Additional Instructions")]
    public string? Instructions { get; set; }
}
