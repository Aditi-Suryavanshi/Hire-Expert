using HireExpert.Models;

namespace HireExpert.ViewModels;

public class AdminDashboardViewModel
{
    public int TotalUsers { get; set; }
    public int TotalCandidates { get; set; }
    public int TotalRecruiters { get; set; }
    public int VerifiedRecruiters { get; set; }
    public int PendingRecruiters { get; set; }
    public int TotalJobs { get; set; }
    public int ActiveJobs { get; set; }
    public int PendingJobs { get; set; }
    public int TotalApplications { get; set; }
    public int UnreadContactMessages { get; set; }

    public List<string> MonthLabels { get; set; } = new();
    public List<int> MonthlyRegistrations { get; set; } = new();
    public List<int> MonthlyJobPostings { get; set; } = new();
    public List<string> ApplicationStatusLabels { get; set; } = new();
    public List<int> ApplicationStatusCounts { get; set; } = new();

    public List<ApplicationUser> RecentRegistrations { get; set; } = new();
    public List<Job> RecentJobs { get; set; } = new();
    public List<AdminLog> RecentLogs { get; set; } = new();
}

public class AdminReportFilterViewModel
{
    public string ReportType { get; set; } = "applications";
    public DateTime? FromDate { get; set; } = DateTime.UtcNow.AddDays(-90).Date;
    public DateTime? ToDate { get; set; } = DateTime.UtcNow.Date;
    public string Title { get; set; } = string.Empty;
    public List<string> Headers { get; set; } = new();
    public List<List<string>> Rows { get; set; } = new();
}

public class AdminCandidateListItem
{
    public string UserId { get; set; } = string.Empty;
    public int CandidateProfileId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? MobileNumber { get; set; }
    public string? Location { get; set; }
    public int ApplicationCount { get; set; }
    public bool IsActive { get; set; }
    public bool IsBlocked { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
