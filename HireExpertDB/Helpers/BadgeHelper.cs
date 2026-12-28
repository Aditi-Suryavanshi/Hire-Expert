using HireExpert.Models;

namespace HireExpert.Helpers;

public static class BadgeHelper
{
    public static string ApplicationStatusClass(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Applied => "badge-soft-blue",
        ApplicationStatus.UnderReview => "badge-soft-lavender",
        ApplicationStatus.Shortlisted => "badge-soft-teal",
        ApplicationStatus.InterviewScheduled => "badge-soft-peach",
        ApplicationStatus.Selected => "badge-soft-success",
        ApplicationStatus.Rejected => "badge-soft-danger",
        ApplicationStatus.Withdrawn => "badge-soft-muted",
        _ => "badge-soft-muted"
    };

    public static string ApplicationStatusLabel(ApplicationStatus status) => status switch
    {
        ApplicationStatus.UnderReview => "Under Review",
        ApplicationStatus.InterviewScheduled => "Interview Scheduled",
        _ => status.ToString()
    };

    public static string JobStatusClass(JobStatus status) => status switch
    {
        JobStatus.Draft => "badge-soft-muted",
        JobStatus.PendingApproval => "badge-soft-peach",
        JobStatus.Approved => "badge-soft-success",
        JobStatus.Rejected => "badge-soft-danger",
        JobStatus.Expired => "badge-soft-muted",
        _ => "badge-soft-muted"
    };

    public static string JobStatusLabel(JobStatus status) => status switch
    {
        JobStatus.PendingApproval => "Pending Approval",
        _ => status.ToString()
    };

    public static string VerificationStatusClass(RecruiterVerificationStatus status) => status switch
    {
        RecruiterVerificationStatus.Pending => "badge-soft-peach",
        RecruiterVerificationStatus.Approved => "badge-soft-success",
        RecruiterVerificationStatus.Rejected => "badge-soft-danger",
        RecruiterVerificationStatus.AdditionalInfoRequested => "badge-soft-lavender",
        _ => "badge-soft-muted"
    };

    public static string VerificationStatusLabel(RecruiterVerificationStatus status) => status switch
    {
        RecruiterVerificationStatus.AdditionalInfoRequested => "Info Requested",
        _ => status.ToString()
    };

    public static string InterviewStatusClass(InterviewStatus status) => status switch
    {
        InterviewStatus.Scheduled => "badge-soft-blue",
        InterviewStatus.Completed => "badge-soft-success",
        InterviewStatus.Cancelled => "badge-soft-danger",
        InterviewStatus.Rescheduled => "badge-soft-peach",
        _ => "badge-soft-muted"
    };

    public static string EmploymentTypeLabel(EmploymentType type) => type switch
    {
        EmploymentType.FullTime => "Full-Time",
        EmploymentType.PartTime => "Part-Time",
        _ => type.ToString()
    };

    public static string InterviewModeLabel(InterviewMode mode) => mode switch
    {
        InterviewMode.VideoCall => "Video Call",
        InterviewMode.InPerson => "In-Person",
        InterviewMode.PhoneCall => "Phone Call",
        _ => mode.ToString()
    };

    public static string RelativeTime(DateTime utcDate)
    {
        var diff = DateTime.UtcNow - utcDate;
        if (diff.TotalMinutes < 1) return "Just now";
        if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes}m ago";
        if (diff.TotalHours < 24) return $"{(int)diff.TotalHours}h ago";
        if (diff.TotalDays < 2) return "Yesterday";
        if (diff.TotalDays < 30) return $"{(int)diff.TotalDays}d ago";
        return utcDate.ToLocalTime().ToString("dd MMM yyyy");
    }
}
