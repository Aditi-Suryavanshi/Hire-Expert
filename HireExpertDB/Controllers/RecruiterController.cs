using HireExpert.Data;
using HireExpert.Models;
using HireExpert.Services;
using HireExpert.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HireExpert.Controllers;

[Authorize(Roles = Roles.Recruiter)]
public class RecruiterController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IFileUploadService _fileUploadService;
    private readonly IResumeService _resumeService;
    private readonly INotificationService _notificationService;

    public RecruiterController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IFileUploadService fileUploadService,
        IResumeService resumeService,
        INotificationService notificationService)
    {
        _context = context;
        _userManager = userManager;
        _signInManager = signInManager;
        _fileUploadService = fileUploadService;
        _resumeService = resumeService;
        _notificationService = notificationService;
    }

    private async Task<RecruiterProfile> GetRecruiterAsync()
    {
        var userId = _userManager.GetUserId(User)!;
        var recruiter = await _context.RecruiterProfiles
            .Include(r => r.User)
            .Include(r => r.CompanyProfile)
            .FirstOrDefaultAsync(r => r.UserId == userId);

        if (recruiter == null)
        {
            recruiter = new RecruiterProfile
            {
                UserId = userId,
                VerificationStatus = RecruiterVerificationStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            };
            _context.RecruiterProfiles.Add(recruiter);
            await _context.SaveChangesAsync();
            recruiter.User = (await _userManager.FindByIdAsync(userId))!;
        }

        if (recruiter.CompanyProfile == null)
        {
            recruiter.CompanyProfile = new CompanyProfile
            {
                RecruiterProfileId = recruiter.Id,
                CompanyName = $"{recruiter.User.FullName}'s Company",
                ContactEmail = recruiter.User.Email,
                CreatedAtUtc = DateTime.UtcNow
            };
            _context.CompanyProfiles.Add(recruiter.CompanyProfile);
            await _context.SaveChangesAsync();
        }

        return recruiter;
    }

    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        var recruiter = await GetRecruiterAsync();
        var now = DateTime.UtcNow;

        var jobsQuery = _context.Jobs.AsNoTracking().Where(j => j.RecruiterProfileId == recruiter.Id);
        var appsQuery = _context.Applications.AsNoTracking().Where(a => a.Job.RecruiterProfileId == recruiter.Id);

        var statusCounts = await appsQuery
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        var orderedStatuses = new[]
        {
            ApplicationStatus.Applied,
            ApplicationStatus.UnderReview,
            ApplicationStatus.Shortlisted,
            ApplicationStatus.InterviewScheduled,
            ApplicationStatus.Selected,
            ApplicationStatus.Rejected
        };

        var vm = new RecruiterDashboardViewModel
        {
            RecruiterProfile = recruiter,
            CompanyProfile = recruiter.CompanyProfile,
            TotalJobsPosted = await jobsQuery.CountAsync(),
            ActiveJobs = await jobsQuery.CountAsync(j => j.Status == JobStatus.Approved && j.IsActive && j.ApplicationDeadlineUtc >= now),
            PendingApprovalJobs = await jobsQuery.CountAsync(j => j.Status == JobStatus.PendingApproval),
            TotalApplications = await appsQuery.CountAsync(),
            ShortlistedCandidates = await appsQuery.CountAsync(a => a.Status == ApplicationStatus.Shortlisted),
            InterviewsScheduled = await _context.Interviews.AsNoTracking().CountAsync(i => i.Application.Job.RecruiterProfileId == recruiter.Id && (i.Status == InterviewStatus.Scheduled || i.Status == InterviewStatus.Rescheduled)),
            RecentApplications = await appsQuery
                .Include(a => a.Job)
                .Include(a => a.CandidateProfile).ThenInclude(c => c.User)
                .OrderByDescending(a => a.AppliedAtUtc)
                .Take(6)
                .ToListAsync(),
            RecentJobs = await jobsQuery
                .Include(j => j.Applications)
                .OrderByDescending(j => j.CreatedAtUtc)
                .Take(5)
                .ToListAsync(),
            UpcomingInterviews = await _context.Interviews
                .AsNoTracking()
                .Include(i => i.Application).ThenInclude(a => a.Job)
                .Include(i => i.Application).ThenInclude(a => a.CandidateProfile).ThenInclude(c => c.User)
                .Where(i => i.Application.Job.RecruiterProfileId == recruiter.Id && i.ScheduledAtUtc >= now.AddHours(-2) && (i.Status == InterviewStatus.Scheduled || i.Status == InterviewStatus.Rescheduled))
                .OrderBy(i => i.ScheduledAtUtc)
                .Take(5)
                .ToListAsync(),
            RecentNotifications = await _context.Notifications
                .AsNoTracking()
                .Where(n => n.UserId == recruiter.UserId)
                .OrderByDescending(n => n.CreatedAtUtc)
                .Take(5)
                .ToListAsync(),
            ApplicationStatusLabels = orderedStatuses.Select(s => s.ToString()).ToList(),
            ApplicationStatusCounts = orderedStatuses.Select(s => statusCounts.FirstOrDefault(x => x.Status == s)?.Count ?? 0).ToList()
        };

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> CompanyProfile()
    {
        var recruiter = await GetRecruiterAsync();
        var c = recruiter.CompanyProfile!;
        var vm = new CompanyProfileEditViewModel
        {
            CompanyName = c.CompanyName,
            Website = c.Website,
            Industry = c.Industry,
            CompanySize = c.CompanySize,
            FoundedYear = c.FoundedYear,
            Address = c.Address,
            City = c.City,
            State = c.State,
            Country = c.Country,
            Description = c.Description,
            ContactEmail = c.ContactEmail,
            ContactNumber = c.ContactNumber,
            LogoPath = c.LogoPath,
            VerificationStatus = recruiter.VerificationStatus,
            VerificationNotes = recruiter.VerificationNotes
        };
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CompanyProfile(CompanyProfileEditViewModel model)
    {
        var recruiter = await GetRecruiterAsync();
        var company = recruiter.CompanyProfile!;

        if (!ModelState.IsValid)
        {
            model.LogoPath = company.LogoPath;
            model.VerificationStatus = recruiter.VerificationStatus;
            model.VerificationNotes = recruiter.VerificationNotes;
            return View(model);
        }

        if (model.LogoFile != null && model.LogoFile.Length > 0)
        {
            var upload = await _fileUploadService.SaveImageAsync(model.LogoFile, "companies", company.LogoPath);
            if (!upload.Success)
            {
                ModelState.AddModelError(nameof(model.LogoFile), upload.Error ?? "Failed to upload logo.");
                model.LogoPath = company.LogoPath;
                model.VerificationStatus = recruiter.VerificationStatus;
                return View(model);
            }
            company.LogoPath = upload.RelativeUrl;
        }

        company.CompanyName = model.CompanyName.Trim();
        company.Website = model.Website?.Trim();
        company.Industry = model.Industry?.Trim();
        company.CompanySize = model.CompanySize?.Trim();
        company.FoundedYear = model.FoundedYear;
        company.Address = model.Address?.Trim();
        company.City = model.City?.Trim();
        company.State = model.State?.Trim();
        company.Country = model.Country?.Trim();
        company.Description = model.Description?.Trim();
        company.ContactEmail = model.ContactEmail?.Trim();
        company.ContactNumber = model.ContactNumber?.Trim();
        company.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Company profile updated successfully.";
        return RedirectToAction(nameof(CompanyProfile));
    }

    [HttpGet]
    public async Task<IActionResult> PostJob(int? id)
    {
        var recruiter = await GetRecruiterAsync();
        var categories = await _context.JobCategories.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Name).ToListAsync();

        if (id.HasValue)
        {
            var existing = await _context.Jobs.FirstOrDefaultAsync(j => j.Id == id.Value && j.RecruiterProfileId == recruiter.Id);
            if (existing == null) return NotFound();

            return View(new PostJobViewModel
            {
                Id = existing.Id,
                Title = existing.Title,
                CategoryId = existing.CategoryId,
                NumberOfOpenings = existing.NumberOfOpenings,
                EmploymentType = existing.EmploymentType,
                Description = existing.Description,
                Responsibilities = existing.Responsibilities,
                Qualifications = existing.Qualifications,
                Benefits = existing.Benefits,
                RequiredSkills = existing.RequiredSkills,
                PreferredSkills = existing.PreferredSkills,
                MinExperienceYears = existing.MinExperienceYears,
                MaxExperienceYears = existing.MaxExperienceYears,
                MinSalary = existing.MinSalary,
                MaxSalary = existing.MaxSalary,
                SalaryPeriod = existing.SalaryPeriod,
                Country = existing.Country,
                State = existing.State,
                City = existing.City,
                WorkMode = existing.WorkMode,
                FullAddress = existing.FullAddress,
                ApplicationDeadline = existing.ApplicationDeadlineUtc.Date,
                ContactEmail = existing.ContactEmail,
                AdditionalInstructions = existing.AdditionalInstructions,
                Categories = categories,
                CompanyName = recruiter.CompanyProfile!.CompanyName
            });
        }

        return View(new PostJobViewModel
        {
            Categories = categories,
            CompanyName = recruiter.CompanyProfile!.CompanyName,
            ContactEmail = recruiter.CompanyProfile.ContactEmail ?? recruiter.User.Email
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PostJob(PostJobViewModel model, string submitAction = "submit")
    {
        var recruiter = await GetRecruiterAsync();

        if (model.MaxExperienceYears < model.MinExperienceYears)
            ModelState.AddModelError(nameof(model.MaxExperienceYears), "Maximum experience cannot be less than minimum experience.");

        if (model.MinSalary.HasValue && model.MaxSalary.HasValue && model.MaxSalary < model.MinSalary)
            ModelState.AddModelError(nameof(model.MaxSalary), "Maximum salary cannot be less than minimum salary.");

        if (model.ApplicationDeadline.Date < DateTime.UtcNow.Date)
            ModelState.AddModelError(nameof(model.ApplicationDeadline), "Application deadline must be today or a future date.");

        if (!ModelState.IsValid)
        {
            model.Categories = await _context.JobCategories.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Name).ToListAsync();
            model.CompanyName = recruiter.CompanyProfile!.CompanyName;
            return View(model);
        }

        var isDraft = string.Equals(submitAction, "draft", StringComparison.OrdinalIgnoreCase);

        if (!isDraft && recruiter.VerificationStatus != RecruiterVerificationStatus.Approved)
        {
            TempData["ErrorMessage"] = "Your recruiter account must be verified by an Administrator before submitting jobs for approval. You may save as a Draft in the meantime.";
            isDraft = true;
        }

        Job job;
        if (model.Id.HasValue)
        {
            job = await _context.Jobs.FirstOrDefaultAsync(j => j.Id == model.Id.Value && j.RecruiterProfileId == recruiter.Id)
                ?? throw new InvalidOperationException("Job not found.");
            job.UpdatedAtUtc = DateTime.UtcNow;
        }
        else
        {
            job = new Job
            {
                RecruiterProfileId = recruiter.Id,
                CompanyProfileId = recruiter.CompanyProfile!.Id,
                CreatedAtUtc = DateTime.UtcNow
            };
            _context.Jobs.Add(job);
        }

        job.Title = model.Title.Trim();
        job.CategoryId = model.CategoryId;
        job.NumberOfOpenings = model.NumberOfOpenings;
        job.EmploymentType = model.EmploymentType;
        job.Description = model.Description.Trim();
        job.Responsibilities = model.Responsibilities?.Trim();
        job.Qualifications = model.Qualifications?.Trim();
        job.Benefits = model.Benefits?.Trim();
        job.RequiredSkills = model.RequiredSkills.Trim();
        job.PreferredSkills = model.PreferredSkills?.Trim();
        job.MinExperienceYears = model.MinExperienceYears;
        job.MaxExperienceYears = model.MaxExperienceYears;
        job.MinSalary = model.MinSalary;
        job.MaxSalary = model.MaxSalary;
        job.SalaryPeriod = model.SalaryPeriod;
        job.Country = model.Country.Trim();
        job.State = model.State?.Trim();
        job.City = model.City.Trim();
        job.WorkMode = model.WorkMode;
        job.FullAddress = model.FullAddress?.Trim();
        job.ApplicationDeadlineUtc = DateTime.SpecifyKind(model.ApplicationDeadline.Date.AddHours(23).AddMinutes(59), DateTimeKind.Utc);
        job.ContactEmail = model.ContactEmail?.Trim();
        job.AdditionalInstructions = model.AdditionalInstructions?.Trim();
        job.Status = isDraft ? JobStatus.Draft : JobStatus.PendingApproval;
        job.IsActive = true;
        job.RejectionReason = null;

        await _context.SaveChangesAsync();

        if (!isDraft)
        {
            await _notificationService.NotifyAdminsAsync(
                "Job Pending Approval",
                $"'{job.Title}' posted by {recruiter.CompanyProfile!.CompanyName} requires review.",
                "JobApproval",
                "/Admin/Jobs?status=PendingApproval");
            TempData["SuccessMessage"] = $"Job '{job.Title}' submitted for admin approval!";
        }
        else if (TempData["ErrorMessage"] == null)
        {
            TempData["InfoMessage"] = $"Job '{job.Title}' saved as draft.";
        }

        return RedirectToAction(nameof(ManageJobs));
    }

    [HttpGet]
    public async Task<IActionResult> ManageJobs()
    {
        var recruiter = await GetRecruiterAsync();
        var jobs = await _context.Jobs
            .AsNoTracking()
            .Include(j => j.Category)
            .Include(j => j.Applications)
            .Where(j => j.RecruiterProfileId == recruiter.Id)
            .OrderByDescending(j => j.CreatedAtUtc)
            .ToListAsync();

        ViewBag.VerificationStatus = recruiter.VerificationStatus;
        return View(jobs);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleJobActive(int id)
    {
        var recruiter = await GetRecruiterAsync();
        var job = await _context.Jobs.FirstOrDefaultAsync(j => j.Id == id && j.RecruiterProfileId == recruiter.Id);
        if (job == null) return NotFound();

        job.IsActive = !job.IsActive;
        job.UpdatedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = job.IsActive ? "Job activated." : "Job deactivated.";
        return RedirectToAction(nameof(ManageJobs));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteJob(int id)
    {
        var recruiter = await GetRecruiterAsync();
        var job = await _context.Jobs.FirstOrDefaultAsync(j => j.Id == id && j.RecruiterProfileId == recruiter.Id);
        if (job == null) return NotFound();

        _context.Jobs.Remove(job);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Job deleted successfully.";
        return RedirectToAction(nameof(ManageJobs));
    }

    [HttpGet]
    public async Task<IActionResult> Applications(int? jobId, ApplicationStatus? status)
    {
        var recruiter = await GetRecruiterAsync();
        var query = _context.Applications
            .AsNoTracking()
            .Include(a => a.Job)
            .Include(a => a.Resume)
            .Include(a => a.CandidateProfile).ThenInclude(c => c.User)
            .Include(a => a.CandidateProfile).ThenInclude(c => c.Skills)
            .Where(a => a.Job.RecruiterProfileId == recruiter.Id);

        if (jobId.HasValue)
            query = query.Where(a => a.JobId == jobId.Value);
        if (status.HasValue)
            query = query.Where(a => a.Status == status.Value);

        ViewBag.Jobs = await _context.Jobs
            .AsNoTracking()
            .Where(j => j.RecruiterProfileId == recruiter.Id)
            .OrderBy(j => j.Title)
            .ToListAsync();
        ViewBag.SelectedJobId = jobId;
        ViewBag.SelectedStatus = status;

        var list = await query.OrderByDescending(a => a.AppliedAtUtc).ToListAsync();
        return View(list);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateApplicationStatus(int applicationId, ApplicationStatus status, string? notes)
    {
        var recruiter = await GetRecruiterAsync();
        var app = await _context.Applications
            .Include(a => a.Job).ThenInclude(j => j.CompanyProfile)
            .Include(a => a.CandidateProfile)
            .FirstOrDefaultAsync(a => a.Id == applicationId && a.Job.RecruiterProfileId == recruiter.Id);

        if (app == null) return NotFound();

        app.Status = status;
        if (!string.IsNullOrWhiteSpace(notes))
            app.RecruiterNotes = notes.Trim();
        app.UpdatedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        var statusLabel = HireExpert.Helpers.BadgeHelper.ApplicationStatusLabel(status);
        await _notificationService.CreateAsync(
            app.CandidateProfile.UserId,
            $"Application {statusLabel}",
            $"Your application for '{app.Job.Title}' at {app.Job.CompanyProfile.CompanyName} is now '{statusLabel}'.",
            "Application",
            "/Candidate/Applications");

        TempData["SuccessMessage"] = $"Application status updated to {statusLabel}.";
        return RedirectToAction(nameof(Applications));
    }

    [HttpGet]
    public async Task<IActionResult> CandidateDetails(int id, int? applicationId)
    {
        var recruiter = await GetRecruiterAsync();
        // Restrict strictly to candidates who have applied to this recruiter's jobs
        var hasAccess = await _context.Applications
            .AnyAsync(a => a.CandidateProfileId == id && a.Job.RecruiterProfileId == recruiter.Id);

        if (!hasAccess)
            return Forbid();

        var candidate = await _context.CandidateProfiles
            .AsNoTracking()
            .Include(c => c.User)
            .Include(c => c.Skills)
            .Include(c => c.Educations)
            .Include(c => c.Experiences)
            .Include(c => c.Resumes)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (candidate == null) return NotFound();

        var apps = await _context.Applications
            .AsNoTracking()
            .Include(a => a.Job)
            .Include(a => a.Resume)
            .Where(a => a.CandidateProfileId == id && a.Job.RecruiterProfileId == recruiter.Id)
            .OrderByDescending(a => a.AppliedAtUtc)
            .ToListAsync();

        ViewBag.Applications = apps;
        ViewBag.ActiveApplicationId = applicationId ?? apps.FirstOrDefault()?.Id;
        return View(candidate);
    }

    [HttpGet]
    public async Task<IActionResult> DownloadApplicantResume(int applicationId)
    {
        var recruiter = await GetRecruiterAsync();
        var app = await _context.Applications
            .Include(a => a.Job)
            .Include(a => a.Resume)
            .FirstOrDefaultAsync(a => a.Id == applicationId && a.Job.RecruiterProfileId == recruiter.Id);

        if (app == null || app.Resume == null)
        {
            TempData["ErrorMessage"] = "Resume not found or you are not authorized to access it.";
            return RedirectToAction(nameof(Applications));
        }

        var file = await _resumeService.GetResumeFileAsync(app.Resume);
        if (!file.Success || file.FileStream == null)
        {
            TempData["ErrorMessage"] = file.Error ?? "Resume file missing.";
            return RedirectToAction(nameof(Applications));
        }

        return File(file.FileStream, file.ContentType ?? "application/octet-stream", file.FileName ?? app.Resume.OriginalFileName);
    }

    [HttpGet]
    public async Task<IActionResult> Candidates()
    {
        var recruiter = await GetRecruiterAsync();
        var candidates = await _context.Applications
            .AsNoTracking()
            .Include(a => a.CandidateProfile).ThenInclude(c => c.User)
            .Include(a => a.CandidateProfile).ThenInclude(c => c.Skills)
            .Include(a => a.Job)
            .Where(a => a.Job.RecruiterProfileId == recruiter.Id)
            .OrderByDescending(a => a.AppliedAtUtc)
            .ToListAsync();

        return View(candidates);
    }

    [HttpGet]
    public async Task<IActionResult> Interviews()
    {
        var recruiter = await GetRecruiterAsync();
        var interviews = await _context.Interviews
            .AsNoTracking()
            .Include(i => i.Application).ThenInclude(a => a.Job)
            .Include(i => i.Application).ThenInclude(a => a.CandidateProfile).ThenInclude(c => c.User)
            .Where(i => i.Application.Job.RecruiterProfileId == recruiter.Id)
            .OrderByDescending(i => i.ScheduledAtUtc)
            .ToListAsync();

        var eligibleApps = await _context.Applications
            .AsNoTracking()
            .Include(a => a.Job)
            .Include(a => a.CandidateProfile).ThenInclude(c => c.User)
            .Where(a => a.Job.RecruiterProfileId == recruiter.Id && a.Status != ApplicationStatus.Withdrawn && a.Status != ApplicationStatus.Rejected)
            .OrderByDescending(a => a.AppliedAtUtc)
            .ToListAsync();

        ViewBag.EligibleApplications = eligibleApps;
        return View(interviews);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ScheduleInterview(ScheduleInterviewViewModel model)
    {
        var recruiter = await GetRecruiterAsync();
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please fill in all interview scheduling fields correctly.";
            return RedirectToAction(nameof(Interviews));
        }

        var app = await _context.Applications
            .Include(a => a.Job).ThenInclude(j => j.CompanyProfile)
            .Include(a => a.CandidateProfile)
            .FirstOrDefaultAsync(a => a.Id == model.ApplicationId && a.Job.RecruiterProfileId == recruiter.Id);

        if (app == null) return NotFound();

        var scheduledLocal = model.InterviewDate.Date.Add(model.InterviewTime);
        var scheduledUtc = DateTime.SpecifyKind(scheduledLocal, DateTimeKind.Local).ToUniversalTime();

        var interview = new Interview
        {
            ApplicationId = app.Id,
            ScheduledAtUtc = scheduledUtc,
            Mode = model.Mode,
            MeetingLinkOrLocation = model.MeetingLinkOrLocation.Trim(),
            Instructions = model.Instructions?.Trim(),
            Status = InterviewStatus.Scheduled,
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.Interviews.Add(interview);
        app.Status = ApplicationStatus.InterviewScheduled;
        app.UpdatedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        await _notificationService.CreateAsync(
            app.CandidateProfile.UserId,
            "Interview Scheduled!",
            $"An interview for '{app.Job.Title}' at {app.Job.CompanyProfile.CompanyName} is scheduled on {scheduledLocal:dd MMM yyyy 'at' hh:mm tt}.",
            "Interview",
            "/Candidate/Applications");

        TempData["SuccessMessage"] = "Interview scheduled and candidate notified!";
        return RedirectToAction(nameof(Interviews));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateInterviewStatus(int id, InterviewStatus status, string? feedbackNotes)
    {
        var recruiter = await GetRecruiterAsync();
        var interview = await _context.Interviews
            .Include(i => i.Application).ThenInclude(a => a.Job)
            .Include(i => i.Application).ThenInclude(a => a.CandidateProfile)
            .FirstOrDefaultAsync(i => i.Id == id && i.Application.Job.RecruiterProfileId == recruiter.Id);

        if (interview == null) return NotFound();

        interview.Status = status;
        if (!string.IsNullOrWhiteSpace(feedbackNotes))
            interview.FeedbackNotes = feedbackNotes.Trim();
        interview.UpdatedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        await _notificationService.CreateAsync(
            interview.Application.CandidateProfile.UserId,
            $"Interview {status}",
            $"Your interview status for '{interview.Application.Job.Title}' has been updated to {status}.",
            "Interview",
            "/Candidate/Applications");

        TempData["SuccessMessage"] = $"Interview marked as {status}.";
        return RedirectToAction(nameof(Interviews));
    }

    [HttpGet]
    public async Task<IActionResult> Notifications()
    {
        var userId = _userManager.GetUserId(User)!;
        var list = await _context.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAtUtc)
            .ToListAsync();
        return View(list);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllNotificationsRead()
    {
        var userId = _userManager.GetUserId(User)!;
        var unread = await _context.Notifications.Where(n => n.UserId == userId && !n.IsRead).ToListAsync();
        foreach (var n in unread)
        {
            n.IsRead = true;
            n.ReadAtUtc = DateTime.UtcNow;
        }
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "All notifications marked as read.";
        return RedirectToAction(nameof(Notifications));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteNotification(int id)
    {
        var userId = _userManager.GetUserId(User)!;
        var n = await _context.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId);
        if (n != null)
        {
            _context.Notifications.Remove(n);
            await _context.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Notifications));
    }

    [HttpGet]
    public IActionResult Settings() => View(new ChangePasswordViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Settings(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToAction("Login", "Account");

        var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var err in result.Errors)
                ModelState.AddModelError(string.Empty, err.Description);
            return View(model);
        }

        await _signInManager.RefreshSignInAsync(user);
        TempData["SuccessMessage"] = "Password updated successfully.";
        return RedirectToAction(nameof(Settings));
    }
}
