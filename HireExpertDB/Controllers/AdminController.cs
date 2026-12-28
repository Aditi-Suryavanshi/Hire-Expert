using HireExpert.Data;
using HireExpert.Models;
using HireExpert.Services;
using HireExpert.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HireExpert.Controllers;

[Authorize(Roles = Roles.Admin)]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly INotificationService _notificationService;
    private readonly IAdminLogService _adminLogService;
    private readonly IReportService _reportService;

    public AdminController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        INotificationService notificationService,
        IAdminLogService adminLogService,
        IReportService reportService)
    {
        _context = context;
        _userManager = userManager;
        _signInManager = signInManager;
        _notificationService = notificationService;
        _adminLogService = adminLogService;
        _reportService = reportService;
    }

    private string AdminId => _userManager.GetUserId(User)!;

    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        var now = DateTime.UtcNow;
        var sixMonthsAgo = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-5);

        var usersDates = await _context.Users.AsNoTracking()
            .Where(u => u.CreatedAtUtc >= sixMonthsAgo)
            .Select(u => u.CreatedAtUtc)
            .ToListAsync();

        var jobsDates = await _context.Jobs.AsNoTracking()
            .Where(j => j.CreatedAtUtc >= sixMonthsAgo)
            .Select(j => j.CreatedAtUtc)
            .ToListAsync();

        var monthLabels = new List<string>();
        var monthlyRegs = new List<int>();
        var monthlyJobs = new List<int>();

        for (var i = 0; i < 6; i++)
        {
            var monthStart = sixMonthsAgo.AddMonths(i);
            var monthEnd = monthStart.AddMonths(1);
            monthLabels.Add(monthStart.ToString("MMM yyyy"));
            monthlyRegs.Add(usersDates.Count(d => d >= monthStart && d < monthEnd));
            monthlyJobs.Add(jobsDates.Count(d => d >= monthStart && d < monthEnd));
        }

        var appStats = await _context.Applications.AsNoTracking()
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        var allStatuses = Enum.GetValues<ApplicationStatus>();

        var vm = new AdminDashboardViewModel
        {
            TotalUsers = await _context.Users.AsNoTracking().CountAsync(),
            TotalCandidates = await _context.CandidateProfiles.AsNoTracking().CountAsync(),
            TotalRecruiters = await _context.RecruiterProfiles.AsNoTracking().CountAsync(),
            VerifiedRecruiters = await _context.RecruiterProfiles.AsNoTracking().CountAsync(r => r.VerificationStatus == RecruiterVerificationStatus.Approved),
            PendingRecruiters = await _context.RecruiterProfiles.AsNoTracking().CountAsync(r => r.VerificationStatus == RecruiterVerificationStatus.Pending),
            TotalJobs = await _context.Jobs.AsNoTracking().CountAsync(),
            ActiveJobs = await _context.Jobs.AsNoTracking().CountAsync(j => j.Status == JobStatus.Approved && j.IsActive && j.ApplicationDeadlineUtc >= now),
            PendingJobs = await _context.Jobs.AsNoTracking().CountAsync(j => j.Status == JobStatus.PendingApproval),
            TotalApplications = await _context.Applications.AsNoTracking().CountAsync(),
            UnreadContactMessages = await _context.ContactMessages.AsNoTracking().CountAsync(m => m.Status == ContactMessageStatus.New),
            MonthLabels = monthLabels,
            MonthlyRegistrations = monthlyRegs,
            MonthlyJobPostings = monthlyJobs,
            ApplicationStatusLabels = allStatuses.Select(s => HireExpert.Helpers.BadgeHelper.ApplicationStatusLabel(s)).ToList(),
            ApplicationStatusCounts = allStatuses.Select(s => appStats.FirstOrDefault(x => x.Status == s)?.Count ?? 0).ToList(),
            RecentRegistrations = await _context.Users.AsNoTracking().OrderByDescending(u => u.CreatedAtUtc).Take(6).ToListAsync(),
            RecentJobs = await _context.Jobs.AsNoTracking().Include(j => j.CompanyProfile).Include(j => j.Category).OrderByDescending(j => j.CreatedAtUtc).Take(6).ToListAsync(),
            RecentLogs = await _context.AdminLogs.AsNoTracking().Include(l => l.AdminUser).OrderByDescending(l => l.CreatedAtUtc).Take(8).ToListAsync()
        };

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Candidates(string? q)
    {
        var query = _context.CandidateProfiles
            .AsNoTracking()
            .Include(c => c.User)
            .Include(c => c.Applications)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(c => c.User.FullName.Contains(term) || (c.User.Email != null && c.User.Email.Contains(term)));
        }

        var list = await query
            .OrderByDescending(c => c.CreatedAtUtc)
            .Select(c => new AdminCandidateListItem
            {
                UserId = c.UserId,
                CandidateProfileId = c.Id,
                FullName = c.User.FullName,
                Email = c.User.Email ?? string.Empty,
                MobileNumber = c.User.MobileNumber,
                Location = c.CurrentLocation,
                ApplicationCount = c.Applications.Count,
                IsActive = c.User.IsActive,
                IsBlocked = c.User.IsBlocked,
                CreatedAtUtc = c.User.CreatedAtUtc
            })
            .ToListAsync();

        ViewBag.Search = q;
        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> CandidateProfile(int id)
    {
        var candidate = await _context.CandidateProfiles
            .AsNoTracking()
            .Include(c => c.User)
            .Include(c => c.Skills)
            .Include(c => c.Educations)
            .Include(c => c.Experiences)
            .Include(c => c.Resumes)
            .Include(c => c.Applications).ThenInclude(a => a.Job).ThenInclude(j => j.CompanyProfile)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (candidate == null) return NotFound();
        return View(candidate);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetUserStatus(string userId, string statusAction, string returnAction = "Candidates")
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound();

        if (user.Id == AdminId)
        {
            TempData["ErrorMessage"] = "You cannot deactivate or block your own administrator account.";
            return RedirectToAction(returnAction);
        }

        switch (statusAction.ToLowerInvariant())
        {
            case "activate":
                user.IsActive = true;
                user.IsBlocked = false;
                break;
            case "deactivate":
                user.IsActive = false;
                break;
            case "block":
                user.IsBlocked = true;
                user.IsActive = false;
                break;
            default:
                return BadRequest();
        }

        user.UpdatedAtUtc = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);
        await _adminLogService.LogAsync(AdminId, $"User {statusAction}", "ApplicationUser", $"Changed account status of {user.Email} to {statusAction}.", user.Id);

        TempData["SuccessMessage"] = $"Account status for {user.FullName} updated to {statusAction}.";
        return RedirectToAction(returnAction);
    }

    [HttpGet]
    public async Task<IActionResult> Recruiters(string? q, RecruiterVerificationStatus? status)
    {
        var query = _context.RecruiterProfiles
            .AsNoTracking()
            .Include(r => r.User)
            .Include(r => r.CompanyProfile)
            .Include(r => r.Jobs)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(r =>
                r.User.FullName.Contains(term) ||
                (r.User.Email != null && r.User.Email.Contains(term)) ||
                (r.CompanyProfile != null && r.CompanyProfile.CompanyName.Contains(term)));
        }

        if (status.HasValue)
            query = query.Where(r => r.VerificationStatus == status.Value);

        ViewBag.Search = q;
        ViewBag.StatusFilter = status;
        var list = await query.OrderByDescending(r => r.CreatedAtUtc).ToListAsync();
        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> RecruiterVerification()
    {
        var list = await _context.RecruiterProfiles
            .AsNoTracking()
            .Include(r => r.User)
            .Include(r => r.CompanyProfile)
            .Where(r => r.VerificationStatus == RecruiterVerificationStatus.Pending || r.VerificationStatus == RecruiterVerificationStatus.AdditionalInfoRequested)
            .OrderBy(r => r.CreatedAtUtc)
            .ToListAsync();

        return View(list);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyRecruiter(int id, RecruiterVerificationStatus status, string? notes, string returnAction = "RecruiterVerification")
    {
        var recruiter = await _context.RecruiterProfiles
            .Include(r => r.User)
            .Include(r => r.CompanyProfile)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (recruiter == null) return NotFound();

        recruiter.VerificationStatus = status;
        recruiter.VerificationNotes = notes?.Trim();
        recruiter.UpdatedAtUtc = DateTime.UtcNow;

        if (status == RecruiterVerificationStatus.Approved)
        {
            recruiter.VerifiedAtUtc = DateTime.UtcNow;
            recruiter.VerifiedByAdminId = AdminId;
        }

        await _context.SaveChangesAsync();

        var companyName = recruiter.CompanyProfile?.CompanyName ?? recruiter.User.FullName;
        var msg = status switch
        {
            RecruiterVerificationStatus.Approved => $"Congratulations! {companyName} has been verified. You can now submit jobs for publishing.",
            RecruiterVerificationStatus.Rejected => $"Your verification request for {companyName} was rejected. {(string.IsNullOrWhiteSpace(notes) ? "" : "Reason: " + notes)}",
            RecruiterVerificationStatus.AdditionalInfoRequested => $"Admin requested additional information for {companyName}: {notes}",
            _ => $"Your verification status is now {status}."
        };

        await _notificationService.CreateAsync(
            recruiter.UserId,
            $"Verification Status: {HireExpert.Helpers.BadgeHelper.VerificationStatusLabel(status)}",
            msg,
            "Verification",
            "/Recruiter/CompanyProfile");

        await _adminLogService.LogAsync(AdminId, $"Recruiter {status}", "RecruiterProfile", $"Set verification for {companyName} to {status}.", recruiter.Id.ToString());

        TempData["SuccessMessage"] = $"Recruiter verification status for {companyName} updated to {status}.";
        return RedirectToAction(returnAction);
    }

    [HttpGet]
    public async Task<IActionResult> Jobs(string? status)
    {
        var now = DateTime.UtcNow;
        var query = _context.Jobs
            .AsNoTracking()
            .Include(j => j.CompanyProfile)
            .Include(j => j.Category)
            .Include(j => j.Applications)
            .AsQueryable();

        query = (status ?? "all").ToLowerInvariant() switch
        {
            "pending" or "pendingapproval" => query.Where(j => j.Status == JobStatus.PendingApproval),
            "approved" => query.Where(j => j.Status == JobStatus.Approved),
            "rejected" => query.Where(j => j.Status == JobStatus.Rejected),
            "active" => query.Where(j => j.Status == JobStatus.Approved && j.IsActive && j.ApplicationDeadlineUtc >= now),
            "expired" => query.Where(j => j.Status == JobStatus.Expired || j.ApplicationDeadlineUtc < now),
            _ => query
        };

        ViewBag.StatusFilter = status ?? "all";
        var jobs = await query.OrderByDescending(j => j.CreatedAtUtc).ToListAsync();
        return View(jobs);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateJobStatus(int id, JobStatus status, string? rejectionReason, bool? isFeatured)
    {
        var job = await _context.Jobs
            .Include(j => j.RecruiterProfile)
            .Include(j => j.CompanyProfile)
            .FirstOrDefaultAsync(j => j.Id == id);

        if (job == null) return NotFound();

        job.Status = status;
        job.UpdatedAtUtc = DateTime.UtcNow;

        if (status == JobStatus.Approved)
        {
            job.ApprovedAtUtc = DateTime.UtcNow;
            job.ApprovedByAdminId = AdminId;
            job.IsActive = true;
            job.RejectionReason = null;
        }
        else if (status == JobStatus.Rejected)
        {
            job.RejectionReason = rejectionReason?.Trim();
            job.IsActive = false;
        }
        else if (status == JobStatus.Expired)
        {
            job.IsActive = false;
        }

        if (isFeatured.HasValue)
            job.IsFeatured = isFeatured.Value;

        await _context.SaveChangesAsync();

        await _notificationService.CreateAsync(
            job.RecruiterProfile.UserId,
            $"Job {HireExpert.Helpers.BadgeHelper.JobStatusLabel(status)}",
            status == JobStatus.Rejected && !string.IsNullOrWhiteSpace(rejectionReason)
                ? $"Your job '{job.Title}' was rejected. Reason: {rejectionReason}"
                : $"Your job '{job.Title}' status was updated to {HireExpert.Helpers.BadgeHelper.JobStatusLabel(status)}.",
            "JobApproval",
            "/Recruiter/ManageJobs");

        await _adminLogService.LogAsync(AdminId, $"Job {status}", "Job", $"Updated job '{job.Title}' ({job.CompanyProfile.CompanyName}) to {status}.", job.Id.ToString());

        TempData["SuccessMessage"] = $"Job '{job.Title}' updated to {status}.";
        return RedirectToAction(nameof(Jobs));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleJobActive(int id)
    {
        var job = await _context.Jobs.FirstOrDefaultAsync(j => j.Id == id);
        if (job == null) return NotFound();

        job.IsActive = !job.IsActive;
        job.UpdatedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        await _adminLogService.LogAsync(AdminId, job.IsActive ? "Job Activated" : "Job Deactivated", "Job", $"Set IsActive={job.IsActive} for '{job.Title}'.", job.Id.ToString());
        TempData["SuccessMessage"] = job.IsActive ? "Job activated." : "Job deactivated.";
        return RedirectToAction(nameof(Jobs));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteJob(int id)
    {
        var job = await _context.Jobs.FirstOrDefaultAsync(j => j.Id == id);
        if (job == null) return NotFound();

        var title = job.Title;
        _context.Jobs.Remove(job);
        await _context.SaveChangesAsync();

        await _adminLogService.LogAsync(AdminId, "Job Deleted", "Job", $"Deleted job '{title}'.", id.ToString());
        TempData["SuccessMessage"] = $"Job '{title}' deleted.";
        return RedirectToAction(nameof(Jobs));
    }

    [HttpGet]
    public async Task<IActionResult> Categories()
    {
        var list = await _context.JobCategories
            .AsNoTracking()
            .Include(c => c.Jobs)
            .OrderBy(c => c.Name)
            .ToListAsync();
        return View(list);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCategory(int? id, string name, string? description, string? iconClass, bool isActive = true)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["ErrorMessage"] = "Category name is required.";
            return RedirectToAction(nameof(Categories));
        }

        var cleanName = name.Trim();
        var duplicate = await _context.JobCategories
            .AnyAsync(c => c.Name.ToLower() == cleanName.ToLower() && (!id.HasValue || c.Id != id.Value));

        if (duplicate)
        {
            TempData["ErrorMessage"] = $"A category named '{cleanName}' already exists.";
            return RedirectToAction(nameof(Categories));
        }

        if (id.HasValue)
        {
            var cat = await _context.JobCategories.FindAsync(id.Value);
            if (cat == null) return NotFound();
            cat.Name = cleanName;
            cat.Description = description?.Trim();
            cat.IconClass = string.IsNullOrWhiteSpace(iconClass) ? "bi-briefcase" : iconClass.Trim();
            cat.IsActive = isActive;
            cat.UpdatedAtUtc = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            await _adminLogService.LogAsync(AdminId, "Category Updated", "JobCategory", $"Updated category '{cleanName}'.", cat.Id.ToString());
            TempData["SuccessMessage"] = "Category updated.";
        }
        else
        {
            var cat = new JobCategory
            {
                Name = cleanName,
                Description = description?.Trim(),
                IconClass = string.IsNullOrWhiteSpace(iconClass) ? "bi-briefcase" : iconClass.Trim(),
                IsActive = isActive,
                CreatedAtUtc = DateTime.UtcNow
            };
            _context.JobCategories.Add(cat);
            await _context.SaveChangesAsync();
            await _adminLogService.LogAsync(AdminId, "Category Created", "JobCategory", $"Created category '{cleanName}'.", cat.Id.ToString());
            TempData["SuccessMessage"] = "Category added.";
        }

        return RedirectToAction(nameof(Categories));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        var cat = await _context.JobCategories.Include(c => c.Jobs).FirstOrDefaultAsync(c => c.Id == id);
        if (cat == null) return NotFound();

        if (cat.Jobs.Count > 0)
        {
            TempData["ErrorMessage"] = $"Cannot delete '{cat.Name}' because {cat.Jobs.Count} job(s) reference it. Deactivate it instead.";
            return RedirectToAction(nameof(Categories));
        }

        _context.JobCategories.Remove(cat);
        await _context.SaveChangesAsync();
        await _adminLogService.LogAsync(AdminId, "Category Deleted", "JobCategory", $"Deleted category '{cat.Name}'.", id.ToString());
        TempData["SuccessMessage"] = "Category deleted.";
        return RedirectToAction(nameof(Categories));
    }

    [HttpGet]
    public async Task<IActionResult> Applications(ApplicationStatus? status, int page = 1)
    {
        var query = _context.Applications
            .AsNoTracking()
            .Include(a => a.CandidateProfile).ThenInclude(c => c.User)
            .Include(a => a.Job).ThenInclude(j => j.CompanyProfile)
            .Include(a => a.Job).ThenInclude(j => j.RecruiterProfile).ThenInclude(r => r.User)
            .AsQueryable();

        if (status.HasValue)
            query = query.Where(a => a.Status == status.Value);

        const int pageSize = 15;
        var total = await query.CountAsync();
        page = Math.Max(1, page);
        var list = await query
            .OrderByDescending(a => a.AppliedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        ViewBag.StatusFilter = status;
        ViewBag.Page = page;
        ViewBag.TotalPages = (int)Math.Ceiling((double)total / pageSize);
        ViewBag.TotalCount = total;
        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> Interviews()
    {
        var list = await _context.Interviews
            .AsNoTracking()
            .Include(i => i.Application).ThenInclude(a => a.Job).ThenInclude(j => j.CompanyProfile)
            .Include(i => i.Application).ThenInclude(a => a.CandidateProfile).ThenInclude(c => c.User)
            .OrderByDescending(i => i.ScheduledAtUtc)
            .ToListAsync();
        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> ContactMessages()
    {
        var list = await _context.ContactMessages
            .AsNoTracking()
            .OrderByDescending(m => m.CreatedAtUtc)
            .ToListAsync();
        return View(list);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateContactStatus(int id, ContactMessageStatus status)
    {
        var msg = await _context.ContactMessages.FindAsync(id);
        if (msg == null) return NotFound();

        msg.Status = status;
        msg.UpdatedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Message marked as {status}.";
        return RedirectToAction(nameof(ContactMessages));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteContactMessage(int id)
    {
        var msg = await _context.ContactMessages.FindAsync(id);
        if (msg != null)
        {
            _context.ContactMessages.Remove(msg);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Contact message deleted.";
        }
        return RedirectToAction(nameof(ContactMessages));
    }

    [HttpGet]
    public async Task<IActionResult> Reports(string reportType = "applications", DateTime? fromDate = null, DateTime? toDate = null)
    {
        var from = (fromDate ?? DateTime.UtcNow.AddDays(-90)).Date;
        var to = (toDate ?? DateTime.UtcNow).Date;
        var data = await BuildReportDataAsync(reportType, from, to);

        var vm = new AdminReportFilterViewModel
        {
            ReportType = reportType,
            FromDate = from,
            ToDate = to,
            Title = data.Title,
            Headers = data.Headers,
            Rows = data.Rows
        };
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> ExportReport(string format, string reportType = "applications", DateTime? fromDate = null, DateTime? toDate = null)
    {
        var from = (fromDate ?? DateTime.UtcNow.AddDays(-90)).Date;
        var to = (toDate ?? DateTime.UtcNow).Date;
        var data = await BuildReportDataAsync(reportType, from, to);

        await _adminLogService.LogAsync(AdminId, $"Exported {format.ToUpperInvariant()} Report", "Report", $"Exported '{data.Title}' ({from:yyyy-MM-dd} to {to:yyyy-MM-dd}).");

        if (string.Equals(format, "pdf", StringComparison.OrdinalIgnoreCase))
        {
            var pdfBytes = _reportService.GeneratePdf(data);
            return File(pdfBytes, "application/pdf", $"HireExpert_{reportType}_{DateTime.UtcNow:yyyyMMdd}.pdf");
        }

        var xlsxBytes = _reportService.GenerateExcel(data);
        return File(xlsxBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"HireExpert_{reportType}_{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpGet]
    public async Task<IActionResult> ActivityLogs()
    {
        var logs = await _context.AdminLogs
            .AsNoTracking()
            .Include(l => l.AdminUser)
            .OrderByDescending(l => l.CreatedAtUtc)
            .Take(200)
            .ToListAsync();
        return View(logs);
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
        await _adminLogService.LogAsync(AdminId, "Password Changed", "ApplicationUser", "Administrator updated their password.");
        TempData["SuccessMessage"] = "Password updated successfully.";
        return RedirectToAction(nameof(Settings));
    }

    private async Task<ReportTableData> BuildReportDataAsync(string reportType, DateTime from, DateTime to)
    {
        var fromUtc = DateTime.SpecifyKind(from, DateTimeKind.Utc);
        var toUtc = DateTime.SpecifyKind(to.AddDays(1).AddSeconds(-1), DateTimeKind.Utc);
        var subtitle = $"Period: {from:dd MMM yyyy} – {to:dd MMM yyyy}";

        switch (reportType.ToLowerInvariant())
        {
            case "candidates":
                var cands = await _context.CandidateProfiles.AsNoTracking()
                    .Include(c => c.User).Include(c => c.Applications)
                    .Where(c => c.CreatedAtUtc >= fromUtc && c.CreatedAtUtc <= toUtc)
                    .OrderByDescending(c => c.CreatedAtUtc)
                    .ToListAsync();
                return new ReportTableData(
                    "Candidate Registration Report",
                    subtitle,
                    new List<string> { "ID", "Full Name", "Email", "Location", "Experience", "Applications", "Registered" },
                    cands.Select(c => new List<string>
                    {
                        c.Id.ToString(),
                        c.User.FullName,
                        c.User.Email ?? "",
                        c.CurrentLocation ?? "—",
                        $"{c.TotalExperienceYears:0.#} yrs",
                        c.Applications.Count.ToString(),
                        c.CreatedAtUtc.ToString("dd MMM yyyy")
                    }).ToList());

            case "recruiters":
                var recs = await _context.RecruiterProfiles.AsNoTracking()
                    .Include(r => r.User).Include(r => r.CompanyProfile).Include(r => r.Jobs)
                    .Where(r => r.CreatedAtUtc >= fromUtc && r.CreatedAtUtc <= toUtc)
                    .OrderByDescending(r => r.CreatedAtUtc)
                    .ToListAsync();
                return new ReportTableData(
                    "Recruiter & Company Report",
                    subtitle,
                    new List<string> { "ID", "Recruiter", "Company", "Email", "Verification", "Jobs Posted", "Registered" },
                    recs.Select(r => new List<string>
                    {
                        r.Id.ToString(),
                        r.User.FullName,
                        r.CompanyProfile?.CompanyName ?? "—",
                        r.User.Email ?? "",
                        r.VerificationStatus.ToString(),
                        r.Jobs.Count.ToString(),
                        r.CreatedAtUtc.ToString("dd MMM yyyy")
                    }).ToList());

            case "jobs":
                var jobs = await _context.Jobs.AsNoTracking()
                    .Include(j => j.CompanyProfile).Include(j => j.Category).Include(j => j.Applications)
                    .Where(j => j.CreatedAtUtc >= fromUtc && j.CreatedAtUtc <= toUtc)
                    .OrderByDescending(j => j.CreatedAtUtc)
                    .ToListAsync();
                return new ReportTableData(
                    "Job Posting Report",
                    subtitle,
                    new List<string> { "ID", "Title", "Company", "Category", "Location", "Status", "Applicants", "Posted" },
                    jobs.Select(j => new List<string>
                    {
                        j.Id.ToString(),
                        j.Title,
                        j.CompanyProfile.CompanyName,
                        j.Category.Name,
                        j.LocationDisplay,
                        j.Status.ToString(),
                        j.Applications.Count.ToString(),
                        j.CreatedAtUtc.ToString("dd MMM yyyy")
                    }).ToList());

            default:
                var apps = await _context.Applications.AsNoTracking()
                    .Include(a => a.CandidateProfile).ThenInclude(c => c.User)
                    .Include(a => a.Job).ThenInclude(j => j.CompanyProfile)
                    .Where(a => a.AppliedAtUtc >= fromUtc && a.AppliedAtUtc <= toUtc)
                    .OrderByDescending(a => a.AppliedAtUtc)
                    .ToListAsync();
                return new ReportTableData(
                    "Applications Report",
                    subtitle,
                    new List<string> { "ID", "Candidate", "Job Title", "Company", "Status", "Applied Date" },
                    apps.Select(a => new List<string>
                    {
                        a.Id.ToString(),
                        a.CandidateProfile.User.FullName,
                        a.Job.Title,
                        a.Job.CompanyProfile.CompanyName,
                        HireExpert.Helpers.BadgeHelper.ApplicationStatusLabel(a.Status),
                        a.AppliedAtUtc.ToString("dd MMM yyyy")
                    }).ToList());
        }
    }
}
