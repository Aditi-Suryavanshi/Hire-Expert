using System.ComponentModel.DataAnnotations;
using HireExpert.Models;

namespace HireExpert.ViewModels;

public class HomePageViewModel
{
    public List<Job> FeaturedJobs { get; set; } = new();
    public List<CategoryCountViewModel> PopularCategories { get; set; } = new();
    public int TotalActiveJobs { get; set; }
    public int TotalVerifiedCompanies { get; set; }
    public int TotalCandidates { get; set; }
    public int TotalApplications { get; set; }
}

public class CategoryCountViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string IconClass { get; set; } = "bi-briefcase";
    public string? Description { get; set; }
    public int ActiveJobCount { get; set; }
}

public class JobSearchViewModel
{
    public string? Query { get; set; }
    public string? Location { get; set; }
    public int? CategoryId { get; set; }
    public decimal? MinSalary { get; set; }
    public decimal? MaxSalary { get; set; }
    public string? Experience { get; set; }
    public EmploymentType? EmploymentType { get; set; }
    public WorkMode? WorkMode { get; set; }
    public string? DatePosted { get; set; }
    public string SortBy { get; set; } = "newest";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 8;
    public int TotalCount { get; set; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);

    public List<Job> Jobs { get; set; } = new();
    public List<JobCategory> Categories { get; set; } = new();
    public HashSet<int> SavedJobIds { get; set; } = new();
    public Dictionary<int, ApplicationStatus> AppliedJobStatuses { get; set; } = new();
}

public class JobDetailsViewModel
{
    public Job Job { get; set; } = null!;
    public bool IsSaved { get; set; }
    public bool HasApplied { get; set; }
    public ApplicationStatus? ExistingApplicationStatus { get; set; }
    public List<Resume> CandidateResumes { get; set; } = new();
    public List<Job> SimilarJobs { get; set; } = new();
}

public class CompanyDirectoryItemViewModel
{
    public int CompanyId { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public string? LogoPath { get; set; }
    public string? Industry { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? CompanySize { get; set; }
    public string? Website { get; set; }
    public string? Description { get; set; }
    public int OpenJobCount { get; set; }
}

public class ContactFormViewModel
{
    [Required(ErrorMessage = "Full name is required."), MaxLength(120)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required."), EmailAddress, MaxLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Subject is required."), MaxLength(200)]
    public string Subject { get; set; } = string.Empty;

    [Required(ErrorMessage = "Message is required."), MaxLength(3000)]
    public string Message { get; set; } = string.Empty;
}
