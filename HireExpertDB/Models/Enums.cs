namespace HireExpert.Models;

public enum RecruiterVerificationStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    AdditionalInfoRequested = 3
}

public enum JobStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Rejected = 3,
    Expired = 4
}

public enum WorkMode
{
    Onsite = 0,
    Remote = 1,
    Hybrid = 2
}

public enum EmploymentType
{
    FullTime = 0,
    PartTime = 1,
    Contract = 2,
    Internship = 3,
    Freelance = 4
}

public enum SalaryPeriod
{
    Annual = 0,
    Monthly = 1,
    Hourly = 2
}

public enum ApplicationStatus
{
    Applied = 0,
    UnderReview = 1,
    Shortlisted = 2,
    InterviewScheduled = 3,
    Selected = 4,
    Rejected = 5,
    Withdrawn = 6
}

public enum InterviewStatus
{
    Scheduled = 0,
    Completed = 1,
    Cancelled = 2,
    Rescheduled = 3
}

public enum InterviewMode
{
    VideoCall = 0,
    InPerson = 1,
    PhoneCall = 2
}

public enum ContactMessageStatus
{
    New = 0,
    Read = 1,
    Replied = 2,
    Archived = 3
}

public static class Roles
{
    public const string Admin = "Admin";
    public const string Recruiter = "Recruiter";
    public const string Candidate = "Candidate";
}
