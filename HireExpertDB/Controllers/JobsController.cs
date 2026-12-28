using HireExpert.Data;
using HireExpert.Models;
using HireExpert.Services;
using HireExpert.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HireExpert.Controllers;

public class JobsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly INotificationService _notificationService;

    public JobsController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        INotificationService notificationService)
    {
        _context = context;
        _userManager = userManager;
        _notificationService = notificationService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(JobSearchViewModel filter)
    {
        var now = DateTime.UtcNow;
        var query = _context.Jobs
            .AsNoTracking()
            .Include(j => j.CompanyProfile)
            .Include(j => j.Category)
            .Where(j => j.Status == JobStatus.Approved && j.IsActive && j.ApplicationDeadlineUtc >= now);

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var term = filter.Query.Trim();
            query = query.Where(j =>
                j.Title.Contains(term) ||
                j.RequiredSkills.Contains(term) ||
                j.CompanyProfile.CompanyName.Contains(term) ||
                j.Category.Name.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(filter.Location))
        {
            var loc = filter.Location.Trim();
            query = query.Where(j =>
                j.City.Contains(loc) ||
                (j.State != null && j.State.Contains(loc)) ||
                j.Country.Contains(loc) ||
                (loc.ToLower() == "remote" && j.WorkMode == WorkMode.Remote));
        }

        if (filter.CategoryId.HasValue)
            query = query.Where(j => j.CategoryId == filter.CategoryId.Value);

        if (filter.EmploymentType.HasValue)
            query = query.Where(j => j.EmploymentType == filter.EmploymentType.Value);

        if (filter.WorkMode.HasValue)
            query = query.Where(j => j.WorkMode == filter.WorkMode.Value);

        if (filter.MinSalary.HasValue)
            query = query.Where(j => (j.MaxSalary ?? j.MinSalary) >= filter.MinSalary.Value);

        if (filter.MaxSalary.HasValue)
            query = query.Where(j => (j.MinSalary ?? j.MaxSalary) <= filter.MaxSalary.Value);

        if (!string.IsNullOrWhiteSpace(filter.Experience))
        {
            query = filter.Experience switch
            {
                "fresher" => query.Where(j => j.MinExperienceYears == 0),
                "1-3" => query.Where(j => j.MinExperienceYears <= 3 && j.MaxExperienceYears >= 1),
                "3-5" => query.Where(j => j.MinExperienceYears <= 5 && j.MaxExperienceYears >= 3),
                "5+" => query.Where(j => j.MaxExperienceYears >= 5 || j.MinExperienceYears >= 5),
                _ => query
            };
        }

        if (!string.IsNullOrWhiteSpace(filter.DatePosted))
        {
            var cutoff = filter.DatePosted switch
            {
                "1" => now.AddDays(-1),
                "7" => now.AddDays(-7),
                "30" => now.AddDays(-30),
                _ => (DateTime?)null
            };
            if (cutoff.HasValue)
                query = query.Where(j => (j.ApprovedAtUtc ?? j.CreatedAtUtc) >= cutoff.Value);
        }

        query = filter.SortBy switch
        {
            "salary_high" => query.OrderByDescending(j => j.MaxSalary ?? j.MinSalary ?? 0),
            "deadline" => query.OrderBy(j => j.ApplicationDeadlineUtc),
            _ => query.OrderByDescending(j => j.ApprovedAtUtc ?? j.CreatedAtUtc)
        };

        filter.Page = Math.Max(1, filter.Page);
        filter.PageSize = 8;
        filter.TotalCount = await query.CountAsync();
        filter.Jobs = await query
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        filter.Categories = await _context.JobCategories
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .ToListAsync();

        if (User.Identity?.IsAuthenticated == true && User.IsInRole(Roles.Candidate))
        {
            var userId = _userManager.GetUserId(User);
            var candidate = await _context.CandidateProfiles
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.UserId == userId);

            if (candidate != null)
            {
                var jobIds = filter.Jobs.Select(j => j.Id).ToList();
                filter.SavedJobIds = (await _context.SavedJobs
                    .AsNoTracking()
                    .Where(s => s.CandidateProfileId == candidate.Id && jobIds.Contains(s.JobId))
                    .Select(s => s.JobId)
                    .ToListAsync()).ToHashSet();

                filter.AppliedJobStatuses = await _context.Applications
                    .AsNoTracking()
                    .Where(a => a.CandidateProfileId == candidate.Id && jobIds.Contains(a.JobId))
                    .ToDictionaryAsync(a => a.JobId, a => a.Status);
            }
        }

        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var job = await _context.Jobs
            .AsNoTracking()
            .Include(j => j.CompanyProfile)
            .Include(j => j.Category)
            .Include(j => j.RecruiterProfile)
            .FirstOrDefaultAsync(j => j.Id == id);

        if (job == null)
            return NotFound();

        // Hide unapproved/draft jobs from public unless owner recruiter or admin
        if (job.Status != JobStatus.Approved)
        {
            var userId = _userManager.GetUserId(User);
            var isAdmin = User.IsInRole(Roles.Admin);
            var isOwner = userId != null && job.RecruiterProfile.UserId == userId;
            if (!isAdmin && !isOwner)
                return NotFound();
        }

        var vm = new JobDetailsViewModel
        {
            Job = job,
            SimilarJobs = await _context.Jobs
                .AsNoTracking()
                .Include(j => j.CompanyProfile)
                .Where(j => j.Id != job.Id && j.CategoryId == job.CategoryId && j.Status == JobStatus.Approved && j.IsActive && j.ApplicationDeadlineUtc >= DateTime.UtcNow)
                .OrderByDescending(j => j.ApprovedAtUtc ?? j.CreatedAtUtc)
                .Take(3)
                .ToListAsync()
        };

        if (User.Identity?.IsAuthenticated == true && User.IsInRole(Roles.Candidate))
        {
            var userId = _userManager.GetUserId(User);
            var candidate = await _context.CandidateProfiles
                .AsNoTracking()
                .Include(c => c.Resumes)
                .FirstOrDefaultAsync(c => c.UserId == userId);

            if (candidate != null)
            {
                vm.IsSaved = await _context.SavedJobs
                    .AnyAsync(s => s.CandidateProfileId == candidate.Id && s.JobId == job.Id);

                var app = await _context.Applications
                    .AsNoTracking()
                    .FirstOrDefaultAsync(a => a.CandidateProfileId == candidate.Id && a.JobId == job.Id);

                if (app != null)
                {
                    vm.HasApplied = true;
                    vm.ExistingApplicationStatus = app.Status;
                }

                vm.CandidateResumes = candidate.Resumes
                    .OrderByDescending(r => r.IsPrimary)
                    .ThenByDescending(r => r.UploadedAtUtc)
                    .ToList();
            }
        }

        return View(vm);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Candidate)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Apply(int jobId, int? resumeId, string? coverLetter)
    {
        var userId = _userManager.GetUserId(User)!;
        var candidate = await _context.CandidateProfiles
            .Include(c => c.User)
            .Include(c => c.Resumes)
            .FirstOrDefaultAsync(c => c.UserId == userId);

        if (candidate == null)
        {
            TempData["ErrorMessage"] = "Candidate profile not found.";
            return RedirectToAction(nameof(Details), new { id = jobId });
        }

        var job = await _context.Jobs
            .Include(j => j.RecruiterProfile)
            .Include(j => j.CompanyProfile)
            .FirstOrDefaultAsync(j => j.Id == jobId);

        if (job == null || !job.IsAcceptingApplications)
        {
            TempData["ErrorMessage"] = "This job is no longer accepting applications.";
            return RedirectToAction(nameof(Details), new { id = jobId });
        }

        var duplicate = await _context.Applications
            .AnyAsync(a => a.JobId == jobId && a.CandidateProfileId == candidate.Id);
        if (duplicate)
        {
            TempData["InfoMessage"] = "You have already applied for this position.";
            return RedirectToAction(nameof(Details), new { id = jobId });
        }

        Resume? selectedResume = null;
        if (resumeId.HasValue)
        {
            selectedResume = candidate.Resumes.FirstOrDefault(r => r.Id == resumeId.Value);
        }
        selectedResume ??= candidate.Resumes.OrderByDescending(r => r.IsPrimary).FirstOrDefault();

        var application = new Application
        {
            JobId = job.Id,
            CandidateProfileId = candidate.Id,
            ResumeId = selectedResume?.Id,
            CoverLetter = string.IsNullOrWhiteSpace(coverLetter) ? null : coverLetter.Trim(),
            Status = ApplicationStatus.Applied,
            AppliedAtUtc = DateTime.UtcNow
        };

        _context.Applications.Add(application);
        await _context.SaveChangesAsync();

        await _notificationService.CreateAsync(
            userId,
            "Application Received",
            $"Your application for '{job.Title}' at {job.CompanyProfile.CompanyName} has been submitted.",
            "Application",
            "/Candidate/Applications");

        await _notificationService.CreateAsync(
            job.RecruiterProfile.UserId,
            "New Job Application",
            $"{candidate.User.FullName} applied for '{job.Title}'.",
            "Application",
            "/Recruiter/Applications");

        TempData["SuccessMessage"] = $"Successfully applied for '{job.Title}'!";
        return RedirectToAction("Applications", "Candidate");
    }

    [HttpPost]
    [Authorize(Roles = Roles.Candidate)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleSave(int jobId, string? returnUrl = null)
    {
        var userId = _userManager.GetUserId(User)!;
        var candidate = await _context.CandidateProfiles.FirstOrDefaultAsync(c => c.UserId == userId);
        if (candidate == null)
            return RedirectToAction(nameof(Index));

        var existing = await _context.SavedJobs
            .FirstOrDefaultAsync(s => s.CandidateProfileId == candidate.Id && s.JobId == jobId);

        if (existing != null)
        {
            _context.SavedJobs.Remove(existing);
            TempData["InfoMessage"] = "Removed job from your saved list.";
        }
        else
        {
            var jobExists = await _context.Jobs.AnyAsync(j => j.Id == jobId && j.Status == JobStatus.Approved);
            if (jobExists)
            {
                _context.SavedJobs.Add(new SavedJob
                {
                    CandidateProfileId = candidate.Id,
                    JobId = jobId,
                    SavedAtUtc = DateTime.UtcNow
                });
                TempData["SuccessMessage"] = "Job saved to your bookmarks!";
            }
        }

        await _context.SaveChangesAsync();

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction(nameof(Details), new { id = jobId });
    }
}
