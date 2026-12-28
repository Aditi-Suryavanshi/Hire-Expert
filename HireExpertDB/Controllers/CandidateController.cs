using HireExpert.Data;
using HireExpert.Models;
using HireExpert.Services;
using HireExpert.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HireExpert.Controllers;

[Authorize(Roles = Roles.Candidate)]
public class CandidateController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IResumeService _resumeService;
    private readonly IFileUploadService _fileUploadService;
    private readonly INotificationService _notificationService;

    public CandidateController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IResumeService resumeService,
        IFileUploadService fileUploadService,
        INotificationService notificationService)
    {
        _context = context;
        _userManager = userManager;
        _signInManager = signInManager;
        _resumeService = resumeService;
        _fileUploadService = fileUploadService;
        _notificationService = notificationService;
    }

    private async Task<CandidateProfile> GetOrCreateProfileAsync(bool includeFull = false)
    {
        var userId = _userManager.GetUserId(User)!;
        IQueryable<CandidateProfile> query = _context.CandidateProfiles.Include(c => c.User);
        if (includeFull)
        {
            query = query
                .Include(c => c.Skills)
                .Include(c => c.Educations)
                .Include(c => c.Experiences)
                .Include(c => c.Resumes);
        }

        var profile = await query.FirstOrDefaultAsync(c => c.UserId == userId);
        if (profile == null)
        {
            profile = new CandidateProfile { UserId = userId, CreatedAtUtc = DateTime.UtcNow };
            _context.CandidateProfiles.Add(profile);
            await _context.SaveChangesAsync();
            profile.User = (await _userManager.FindByIdAsync(userId))!;
        }
        return profile;
    }

    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        var profile = await GetOrCreateProfileAsync(includeFull: true);
        var userId = profile.UserId;
        var now = DateTime.UtcNow;

        var appsQuery = _context.Applications
            .AsNoTracking()
            .Where(a => a.CandidateProfileId == profile.Id);

        var appliedJobIds = await appsQuery.Select(a => a.JobId).ToListAsync();

        var skillNames = profile.Skills.Select(s => s.SkillName.ToLower()).ToList();

        var recommendedJobs = await _context.Jobs
            .AsNoTracking()
            .Include(j => j.CompanyProfile)
            .Include(j => j.Category)
            .Where(j => j.Status == JobStatus.Approved && j.IsActive && j.ApplicationDeadlineUtc >= now && !appliedJobIds.Contains(j.Id))
            .OrderByDescending(j => j.IsFeatured)
            .ThenByDescending(j => j.ApprovedAtUtc ?? j.CreatedAtUtc)
            .Take(20)
            .ToListAsync();

        if (skillNames.Count > 0)
        {
            recommendedJobs = recommendedJobs
                .OrderByDescending(j => skillNames.Count(s => j.RequiredSkills.Contains(s, StringComparison.OrdinalIgnoreCase) || j.Title.Contains(s, StringComparison.OrdinalIgnoreCase)))
                .ThenByDescending(j => j.ApprovedAtUtc ?? j.CreatedAtUtc)
                .Take(4)
                .ToList();
        }
        else
        {
            recommendedJobs = recommendedJobs.Take(4).ToList();
        }

        var vm = new CandidateDashboardViewModel
        {
            Profile = profile,
            TotalApplied = await appsQuery.CountAsync(),
            PendingCount = await appsQuery.CountAsync(a => a.Status == ApplicationStatus.Applied || a.Status == ApplicationStatus.UnderReview),
            ShortlistedCount = await appsQuery.CountAsync(a => a.Status == ApplicationStatus.Shortlisted),
            InterviewScheduledCount = await appsQuery.CountAsync(a => a.Status == ApplicationStatus.InterviewScheduled),
            SelectedCount = await appsQuery.CountAsync(a => a.Status == ApplicationStatus.Selected),
            SavedJobsCount = await _context.SavedJobs.AsNoTracking().CountAsync(s => s.CandidateProfileId == profile.Id),
            ProfileCompletion = profile.ProfileCompletionPercentage,
            RecentApplications = await appsQuery
                .Include(a => a.Job).ThenInclude(j => j.CompanyProfile)
                .OrderByDescending(a => a.AppliedAtUtc)
                .Take(5)
                .ToListAsync(),
            RecommendedJobs = recommendedJobs,
            RecentNotifications = await _context.Notifications
                .AsNoTracking()
                .Where(n => n.UserId == userId)
                .OrderByDescending(n => n.CreatedAtUtc)
                .Take(5)
                .ToListAsync(),
            UpcomingInterviews = await _context.Interviews
                .AsNoTracking()
                .Include(i => i.Application).ThenInclude(a => a.Job).ThenInclude(j => j.CompanyProfile)
                .Where(i => i.Application.CandidateProfileId == profile.Id && i.ScheduledAtUtc >= now.AddHours(-2) && (i.Status == InterviewStatus.Scheduled || i.Status == InterviewStatus.Rescheduled))
                .OrderBy(i => i.ScheduledAtUtc)
                .Take(4)
                .ToListAsync()
        };

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var profile = await GetOrCreateProfileAsync(includeFull: true);
        var vm = MapProfileToEditVm(profile);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(CandidateProfileEditViewModel model)
    {
        var profile = await GetOrCreateProfileAsync(includeFull: true);
        if (!ModelState.IsValid)
        {
            model.Email = profile.User.Email ?? string.Empty;
            model.ProfilePhotoPath = profile.ProfilePhotoPath;
            model.Skills = profile.Skills.OrderBy(s => s.SkillName).ToList();
            model.Educations = profile.Educations.OrderByDescending(e => e.PassingYear).ToList();
            model.Experiences = profile.Experiences.OrderByDescending(e => e.StartDate).ToList();
            model.ProfileCompletion = profile.ProfileCompletionPercentage;
            return View(model);
        }

        if (model.ProfilePhotoFile != null && model.ProfilePhotoFile.Length > 0)
        {
            var upload = await _fileUploadService.SaveImageAsync(model.ProfilePhotoFile, "profiles", profile.ProfilePhotoPath);
            if (!upload.Success)
            {
                ModelState.AddModelError(nameof(model.ProfilePhotoFile), upload.Error ?? "Failed to upload photo.");
                model.Email = profile.User.Email ?? string.Empty;
                model.ProfilePhotoPath = profile.ProfilePhotoPath;
                model.Skills = profile.Skills.ToList();
                model.Educations = profile.Educations.ToList();
                model.Experiences = profile.Experiences.ToList();
                model.ProfileCompletion = profile.ProfileCompletionPercentage;
                return View(model);
            }
            profile.ProfilePhotoPath = upload.RelativeUrl;
        }

        profile.User.FullName = model.FullName.Trim();
        profile.User.MobileNumber = model.MobileNumber?.Trim();
        profile.User.UpdatedAtUtc = DateTime.UtcNow;

        profile.DateOfBirth = model.DateOfBirth;
        profile.Gender = model.Gender?.Trim();
        profile.CurrentLocation = model.CurrentLocation?.Trim();
        profile.Address = model.Address?.Trim();
        profile.ProfessionalTitle = model.ProfessionalTitle?.Trim();
        profile.CareerSummary = model.CareerSummary?.Trim();
        profile.TotalExperienceYears = model.TotalExperienceYears;
        profile.CurrentCompany = model.CurrentCompany?.Trim();
        profile.ExpectedSalary = model.ExpectedSalary;
        profile.PreferredLocation = model.PreferredLocation?.Trim();
        profile.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Your profile has been updated successfully.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSkill(string skillName, string? proficiencyLevel)
    {
        var profile = await GetOrCreateProfileAsync();
        if (string.IsNullOrWhiteSpace(skillName))
        {
            TempData["ErrorMessage"] = "Skill name cannot be empty.";
            return RedirectToAction(nameof(Profile));
        }

        var clean = skillName.Trim();
        var exists = await _context.CandidateSkills
            .AnyAsync(s => s.CandidateProfileId == profile.Id && s.SkillName.ToLower() == clean.ToLower());

        if (exists)
        {
            TempData["InfoMessage"] = $"'{clean}' is already in your skills list.";
            return RedirectToAction(nameof(Profile));
        }

        _context.CandidateSkills.Add(new CandidateSkill
        {
            CandidateProfileId = profile.Id,
            SkillName = clean.Length > 80 ? clean[..80] : clean,
            ProficiencyLevel = string.IsNullOrWhiteSpace(proficiencyLevel) ? "Intermediate" : proficiencyLevel.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Skill '{clean}' added.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveSkill(int id)
    {
        var profile = await GetOrCreateProfileAsync();
        var skill = await _context.CandidateSkills
            .FirstOrDefaultAsync(s => s.Id == id && s.CandidateProfileId == profile.Id);

        if (skill != null)
        {
            _context.CandidateSkills.Remove(skill);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Skill removed.";
        }
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddEducation(CandidateEducationInputModel input)
    {
        var profile = await GetOrCreateProfileAsync();
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please complete all required education fields correctly.";
            return RedirectToAction(nameof(Profile));
        }

        _context.CandidateEducations.Add(new CandidateEducation
        {
            CandidateProfileId = profile.Id,
            Degree = input.Degree.Trim(),
            Institution = input.Institution.Trim(),
            Specialization = input.Specialization?.Trim(),
            PassingYear = input.PassingYear,
            Score = input.Score?.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Education record added.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveEducation(int id)
    {
        var profile = await GetOrCreateProfileAsync();
        var edu = await _context.CandidateEducations
            .FirstOrDefaultAsync(e => e.Id == id && e.CandidateProfileId == profile.Id);
        if (edu != null)
        {
            _context.CandidateEducations.Remove(edu);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Education record removed.";
        }
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddExperience(CandidateExperienceInputModel input)
    {
        var profile = await GetOrCreateProfileAsync();
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please complete all required experience fields correctly.";
            return RedirectToAction(nameof(Profile));
        }

        _context.CandidateExperiences.Add(new CandidateExperience
        {
            CandidateProfileId = profile.Id,
            CompanyName = input.CompanyName.Trim(),
            JobTitle = input.JobTitle.Trim(),
            StartDate = input.StartDate,
            EndDate = input.IsCurrentlyWorking ? null : input.EndDate,
            IsCurrentlyWorking = input.IsCurrentlyWorking,
            Responsibilities = input.Responsibilities?.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Experience record added.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveExperience(int id)
    {
        var profile = await GetOrCreateProfileAsync();
        var exp = await _context.CandidateExperiences
            .FirstOrDefaultAsync(e => e.Id == id && e.CandidateProfileId == profile.Id);
        if (exp != null)
        {
            _context.CandidateExperiences.Remove(exp);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Experience record removed.";
        }
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet]
    public async Task<IActionResult> FindJobs(JobSearchViewModel filter)
    {
        var now = DateTime.UtcNow;
        var profile = await GetOrCreateProfileAsync();

        var query = _context.Jobs
            .AsNoTracking()
            .Include(j => j.CompanyProfile)
            .Include(j => j.Category)
            .Where(j => j.Status == JobStatus.Approved && j.IsActive && j.ApplicationDeadlineUtc >= now);

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var term = filter.Query.Trim();
            query = query.Where(j => j.Title.Contains(term) || j.RequiredSkills.Contains(term) || j.CompanyProfile.CompanyName.Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(filter.Location))
        {
            var loc = filter.Location.Trim();
            query = query.Where(j => j.City.Contains(loc) || (j.State != null && j.State.Contains(loc)) || (loc.ToLower() == "remote" && j.WorkMode == WorkMode.Remote));
        }
        if (filter.CategoryId.HasValue)
            query = query.Where(j => j.CategoryId == filter.CategoryId.Value);
        if (filter.EmploymentType.HasValue)
            query = query.Where(j => j.EmploymentType == filter.EmploymentType.Value);
        if (filter.WorkMode.HasValue)
            query = query.Where(j => j.WorkMode == filter.WorkMode.Value);

        filter.Page = Math.Max(1, filter.Page);
        filter.PageSize = 8;
        filter.TotalCount = await query.CountAsync();
        filter.Jobs = await query
            .OrderByDescending(j => j.ApprovedAtUtc ?? j.CreatedAtUtc)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        filter.Categories = await _context.JobCategories.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Name).ToListAsync();
        var ids = filter.Jobs.Select(j => j.Id).ToList();
        filter.SavedJobIds = (await _context.SavedJobs.AsNoTracking().Where(s => s.CandidateProfileId == profile.Id && ids.Contains(s.JobId)).Select(s => s.JobId).ToListAsync()).ToHashSet();
        filter.AppliedJobStatuses = await _context.Applications.AsNoTracking().Where(a => a.CandidateProfileId == profile.Id && ids.Contains(a.JobId)).ToDictionaryAsync(a => a.JobId, a => a.Status);

        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> Applications(ApplicationStatus? status, int page = 1)
    {
        var profile = await GetOrCreateProfileAsync();
        var query = _context.Applications
            .AsNoTracking()
            .Include(a => a.Job).ThenInclude(j => j.CompanyProfile)
            .Include(a => a.Interviews)
            .Where(a => a.CandidateProfileId == profile.Id);

        if (status.HasValue)
            query = query.Where(a => a.Status == status.Value);

        const int pageSize = 10;
        var total = await query.CountAsync();
        page = Math.Max(1, page);
        var apps = await query
            .OrderByDescending(a => a.AppliedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        ViewBag.StatusFilter = status;
        ViewBag.Page = page;
        ViewBag.TotalPages = (int)Math.Ceiling((double)total / pageSize);
        ViewBag.TotalCount = total;
        return View(apps);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> WithdrawApplication(int id)
    {
        var profile = await GetOrCreateProfileAsync();
        var app = await _context.Applications
            .Include(a => a.Job)
            .FirstOrDefaultAsync(a => a.Id == id && a.CandidateProfileId == profile.Id);

        if (app == null)
            return NotFound();

        if (app.Status == ApplicationStatus.Selected || app.Status == ApplicationStatus.Withdrawn)
        {
            TempData["InfoMessage"] = "This application cannot be withdrawn in its current status.";
            return RedirectToAction(nameof(Applications));
        }

        app.Status = ApplicationStatus.Withdrawn;
        app.UpdatedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Your application for '{app.Job.Title}' has been withdrawn.";
        return RedirectToAction(nameof(Applications));
    }

    [HttpGet]
    public async Task<IActionResult> SavedJobs()
    {
        var profile = await GetOrCreateProfileAsync();
        var saved = await _context.SavedJobs
            .AsNoTracking()
            .Include(s => s.Job).ThenInclude(j => j.CompanyProfile)
            .Include(s => s.Job).ThenInclude(j => j.Category)
            .Where(s => s.CandidateProfileId == profile.Id)
            .OrderByDescending(s => s.SavedAtUtc)
            .ToListAsync();

        var appliedIds = await _context.Applications
            .AsNoTracking()
            .Where(a => a.CandidateProfileId == profile.Id)
            .Select(a => a.JobId)
            .ToListAsync();

        ViewBag.AppliedJobIds = appliedIds.ToHashSet();
        return View(saved);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveSavedJob(int id)
    {
        var profile = await GetOrCreateProfileAsync();
        var saved = await _context.SavedJobs
            .FirstOrDefaultAsync(s => s.Id == id && s.CandidateProfileId == profile.Id);

        if (saved != null)
        {
            _context.SavedJobs.Remove(saved);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Removed from saved jobs.";
        }
        return RedirectToAction(nameof(SavedJobs));
    }

    [HttpGet]
    public async Task<IActionResult> Resume()
    {
        var profile = await GetOrCreateProfileAsync(includeFull: true);
        var resumes = profile.Resumes
            .OrderByDescending(r => r.IsPrimary)
            .ThenByDescending(r => r.UploadedAtUtc)
            .ToList();
        return View(resumes);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadResume(IFormFile resumeFile, bool setAsPrimary = true)
    {
        var profile = await GetOrCreateProfileAsync();
        var result = await _resumeService.SaveResumeAsync(profile.Id, resumeFile, setAsPrimary);
        if (!result.Success)
        {
            TempData["ErrorMessage"] = result.Error ?? "Could not upload resume.";
            return RedirectToAction(nameof(Resume));
        }

        TempData["SuccessMessage"] = "Resume uploaded securely.";
        return RedirectToAction(nameof(Resume));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReplaceResume(int id, IFormFile resumeFile)
    {
        var profile = await GetOrCreateProfileAsync();
        var old = await _context.Resumes
            .FirstOrDefaultAsync(r => r.Id == id && r.CandidateProfileId == profile.Id);

        if (old == null)
            return NotFound();

        var result = await _resumeService.SaveResumeAsync(profile.Id, resumeFile, old.IsPrimary);
        if (!result.Success)
        {
            TempData["ErrorMessage"] = result.Error ?? "Could not replace resume.";
            return RedirectToAction(nameof(Resume));
        }

        // Re-link any applications using the replaced resume to the new one
        var linkedApps = await _context.Applications
            .Where(a => a.ResumeId == old.Id)
            .ToListAsync();
        foreach (var app in linkedApps)
        {
            app.ResumeId = result.Resume!.Id;
        }

        await _resumeService.DeleteResumeFileAsync(old);
        _context.Resumes.Remove(old);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Resume replaced successfully.";
        return RedirectToAction(nameof(Resume));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPrimaryResume(int id)
    {
        var profile = await GetOrCreateProfileAsync();
        var resumes = await _context.Resumes
            .Where(r => r.CandidateProfileId == profile.Id)
            .ToListAsync();

        if (!resumes.Any(r => r.Id == id))
            return NotFound();

        foreach (var r in resumes)
            r.IsPrimary = r.Id == id;

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Primary resume updated.";
        return RedirectToAction(nameof(Resume));
    }

    [HttpGet]
    public async Task<IActionResult> DownloadResume(int id, bool inline = false)
    {
        var profile = await GetOrCreateProfileAsync();
        var resume = await _context.Resumes
            .FirstOrDefaultAsync(r => r.Id == id && r.CandidateProfileId == profile.Id);

        if (resume == null)
            return NotFound();

        var file = await _resumeService.GetResumeFileAsync(resume);
        if (!file.Success || file.FileStream == null)
        {
            TempData["ErrorMessage"] = file.Error ?? "File not found.";
            return RedirectToAction(nameof(Resume));
        }

        if (inline && resume.FileExtension.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            return File(file.FileStream, file.ContentType ?? "application/pdf");

        return File(file.FileStream, file.ContentType ?? "application/octet-stream", file.FileName ?? resume.OriginalFileName);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteResume(int id)
    {
        var profile = await GetOrCreateProfileAsync();
        var resume = await _context.Resumes
            .FirstOrDefaultAsync(r => r.Id == id && r.CandidateProfileId == profile.Id);

        if (resume == null)
            return NotFound();

        var wasPrimary = resume.IsPrimary;
        await _resumeService.DeleteResumeFileAsync(resume);
        _context.Resumes.Remove(resume);
        await _context.SaveChangesAsync();

        if (wasPrimary)
        {
            var next = await _context.Resumes
                .Where(r => r.CandidateProfileId == profile.Id)
                .OrderByDescending(r => r.UploadedAtUtc)
                .FirstOrDefaultAsync();
            if (next != null)
            {
                next.IsPrimary = true;
                await _context.SaveChangesAsync();
            }
        }

        TempData["SuccessMessage"] = "Resume deleted.";
        return RedirectToAction(nameof(Resume));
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
    public async Task<IActionResult> MarkNotificationRead(int id)
    {
        var userId = _userManager.GetUserId(User)!;
        var n = await _context.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId);
        if (n != null)
        {
            n.IsRead = true;
            n.ReadAtUtc = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Notifications));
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
        if (!ModelState.IsValid)
            return View(model);

        var user = await _userManager.GetUserAsync(User);
        if (user == null)
            return RedirectToAction("Login", "Account");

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

    private static CandidateProfileEditViewModel MapProfileToEditVm(CandidateProfile p) => new()
    {
        FullName = p.User?.FullName ?? string.Empty,
        Email = p.User?.Email ?? string.Empty,
        MobileNumber = p.User?.MobileNumber,
        DateOfBirth = p.DateOfBirth,
        Gender = p.Gender,
        CurrentLocation = p.CurrentLocation,
        Address = p.Address,
        ProfessionalTitle = p.ProfessionalTitle,
        CareerSummary = p.CareerSummary,
        TotalExperienceYears = p.TotalExperienceYears,
        CurrentCompany = p.CurrentCompany,
        ExpectedSalary = p.ExpectedSalary,
        PreferredLocation = p.PreferredLocation,
        ProfilePhotoPath = p.ProfilePhotoPath,
        ProfileCompletion = p.ProfileCompletionPercentage,
        Skills = p.Skills.OrderBy(s => s.SkillName).ToList(),
        Educations = p.Educations.OrderByDescending(e => e.PassingYear).ToList(),
        Experiences = p.Experiences.OrderByDescending(e => e.StartDate).ToList()
    };
}
