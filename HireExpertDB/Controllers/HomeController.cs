using System.Diagnostics;
using HireExpert.Data;
using HireExpert.Models;
using HireExpert.Services;
using HireExpert.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HireExpert.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly INotificationService _notificationService;
    private readonly ILogger<HomeController> _logger;

    public HomeController(
        ApplicationDbContext context,
        INotificationService notificationService,
        ILogger<HomeController> logger)
    {
        _context = context;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        var now = DateTime.UtcNow;

        var activeJobsQuery = _context.Jobs
            .AsNoTracking()
            .Where(j => j.Status == JobStatus.Approved && j.IsActive && j.ApplicationDeadlineUtc >= now);

        var featuredJobs = await activeJobsQuery
            .Include(j => j.CompanyProfile)
            .Include(j => j.Category)
            .OrderByDescending(j => j.IsFeatured)
            .ThenByDescending(j => j.ApprovedAtUtc ?? j.CreatedAtUtc)
            .Take(6)
            .ToListAsync();

        var popularCategories = await _context.JobCategories
            .AsNoTracking()
            .Where(c => c.IsActive)
            .Select(c => new CategoryCountViewModel
            {
                Id = c.Id,
                Name = c.Name,
                IconClass = c.IconClass,
                Description = c.Description,
                ActiveJobCount = c.Jobs.Count(j => j.Status == JobStatus.Approved && j.IsActive && j.ApplicationDeadlineUtc >= now)
            })
            .OrderByDescending(c => c.ActiveJobCount)
            .ThenBy(c => c.Name)
            .ToListAsync();

        var model = new HomePageViewModel
        {
            FeaturedJobs = featuredJobs,
            PopularCategories = popularCategories,
            TotalActiveJobs = await activeJobsQuery.CountAsync(),
            TotalVerifiedCompanies = await _context.RecruiterProfiles
                .AsNoTracking()
                .CountAsync(r => r.VerificationStatus == RecruiterVerificationStatus.Approved),
            TotalCandidates = await _context.CandidateProfiles.AsNoTracking().CountAsync(),
            TotalApplications = await _context.Applications.AsNoTracking().CountAsync()
        };

        return View(model);
    }

    public async Task<IActionResult> Companies(string? q)
    {
        var now = DateTime.UtcNow;
        var query = _context.CompanyProfiles
            .AsNoTracking()
            .Include(c => c.RecruiterProfile)
            .Where(c => c.RecruiterProfile.VerificationStatus == RecruiterVerificationStatus.Approved);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(c => c.CompanyName.Contains(term) || (c.Industry != null && c.Industry.Contains(term)) || (c.City != null && c.City.Contains(term)));
        }

        var companies = await query
            .Select(c => new CompanyDirectoryItemViewModel
            {
                CompanyId = c.Id,
                CompanyName = c.CompanyName,
                LogoPath = c.LogoPath,
                Industry = c.Industry,
                City = c.City,
                State = c.State,
                CompanySize = c.CompanySize,
                Website = c.Website,
                Description = c.Description,
                OpenJobCount = c.Jobs.Count(j => j.Status == JobStatus.Approved && j.IsActive && j.ApplicationDeadlineUtc >= now)
            })
            .OrderByDescending(c => c.OpenJobCount)
            .ThenBy(c => c.CompanyName)
            .ToListAsync();

        ViewBag.SearchQuery = q;
        return View(companies);
    }

    public IActionResult About() => View();

    [HttpGet]
    public IActionResult Contact() => View(new ContactFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Contact(ContactFormViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var contactMessage = new ContactMessage
        {
            FullName = model.FullName.Trim(),
            Email = model.Email.Trim(),
            Subject = model.Subject.Trim(),
            Message = model.Message.Trim(),
            Status = ContactMessageStatus.New,
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.ContactMessages.Add(contactMessage);
        await _context.SaveChangesAsync();

        await _notificationService.NotifyAdminsAsync(
            "New Contact Message",
            $"{contactMessage.FullName} sent a message: {contactMessage.Subject}",
            "Contact",
            "/Admin/ContactMessages");

        TempData["SuccessMessage"] = "Thank you for contacting HireExpert! Your message has been received and our team will get back to you shortly.";
        return RedirectToAction(nameof(Contact));
    }

    public IActionResult Privacy() => View();

    public IActionResult Terms() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
