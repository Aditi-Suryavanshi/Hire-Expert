using System.Net;
using HireExpert.Data;
using HireExpert.Models;
using HireExpert.Services;
using HireExpert.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HireExpert.Controllers;

public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ApplicationDbContext _context;
    private readonly IEmailService _emailService;
    private readonly INotificationService _notificationService;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ApplicationDbContext context,
        IEmailService emailService,
        INotificationService notificationService,
        ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _context = context;
        _emailService = emailService;
        _notificationService = notificationService;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToDashboardForCurrentUser();

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user == null)
        {
            ModelState.AddModelError(string.Empty, "Invalid email address or password.");
            return View(model);
        }

        if (user.IsBlocked)
        {
            ModelState.AddModelError(string.Empty, "Your account has been suspended by an administrator. Please contact support.");
            return View(model);
        }

        if (!user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "Your account is currently deactivated. Please contact support to reactivate it.");
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(
            user.UserName!,
            model.Password,
            model.RememberMe,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            user.LastLoginAtUtc = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);

            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                return Redirect(model.ReturnUrl);

            return await RedirectToDashboardByRoleAsync(user);
        }

        if (result.IsLockedOut)
        {
            _logger.LogWarning("User account locked out due to repeated failed attempts.");
            ModelState.AddModelError(string.Empty, "Account temporarily locked due to too many failed login attempts. Please try again in 10 minutes.");
            return View(model);
        }

        ModelState.AddModelError(string.Empty, "Invalid email address or password.");
        return View(model);
    }

    [HttpGet]
    public IActionResult RegisterCandidate()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToDashboardForCurrentUser();

        return View(new RegisterCandidateViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegisterCandidate(RegisterCandidateViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var email = model.Email.Trim();
        if (await _userManager.FindByEmailAsync(email) != null)
        {
            ModelState.AddModelError(nameof(model.Email), "An account with this email address already exists.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = model.FullName.Trim(),
            MobileNumber = model.MobileNumber.Trim(),
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var createResult = await _userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            foreach (var error in createResult.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }

        // Always enforce Candidate role server-side
        await _userManager.AddToRoleAsync(user, Roles.Candidate);

        var profile = new CandidateProfile
        {
            UserId = user.Id,
            CreatedAtUtc = DateTime.UtcNow
        };
        _context.CandidateProfiles.Add(profile);
        await _context.SaveChangesAsync();

        // Send verification email if SMTP is configured
        var emailToken = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var confirmLink = Url.Action(nameof(ConfirmEmail), "Account",
            new { userId = user.Id, token = emailToken }, Request.Scheme);

        if (_emailService.IsConfigured && confirmLink != null)
        {
            await _emailService.SendEmailAsync(
                user.Email!,
                "Verify your HireExpert account",
                $"<p>Hello {WebUtility.HtmlEncode(user.FullName)},</p><p>Welcome to HireExpert! Please confirm your email by clicking <a href=\"{WebUtility.HtmlEncode(confirmLink)}\">here</a>.</p>");
        }

        await _notificationService.CreateAsync(
            user.Id,
            "Welcome to HireExpert!",
            "Complete your profile and upload your resume to start applying for jobs right away.",
            "Welcome",
            "/Candidate/Profile");

        await _signInManager.SignInAsync(user, isPersistent: false);
        TempData["SuccessMessage"] = "Your candidate account has been created successfully! Welcome to HireExpert.";
        return RedirectToAction("Dashboard", "Candidate");
    }

    [HttpGet]
    public IActionResult RegisterRecruiter()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToDashboardForCurrentUser();

        return View(new RegisterRecruiterViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegisterRecruiter(RegisterRecruiterViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var email = model.Email.Trim();
        if (await _userManager.FindByEmailAsync(email) != null)
        {
            ModelState.AddModelError(nameof(model.Email), "An account with this email address already exists.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = model.FullName.Trim(),
            MobileNumber = model.MobileNumber.Trim(),
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var createResult = await _userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            foreach (var error in createResult.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }

        // Always enforce Recruiter role server-side
        await _userManager.AddToRoleAsync(user, Roles.Recruiter);

        var recruiterProfile = new RecruiterProfile
        {
            UserId = user.Id,
            Designation = model.Designation?.Trim(),
            VerificationStatus = RecruiterVerificationStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };
        _context.RecruiterProfiles.Add(recruiterProfile);
        await _context.SaveChangesAsync();

        var companyProfile = new CompanyProfile
        {
            RecruiterProfileId = recruiterProfile.Id,
            CompanyName = model.CompanyName.Trim(),
            Website = model.CompanyWebsite?.Trim(),
            Address = model.CompanyAddress.Trim(),
            Industry = model.Industry.Trim(),
            Description = model.CompanyDescription.Trim(),
            ContactEmail = email,
            ContactNumber = model.MobileNumber.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };
        _context.CompanyProfiles.Add(companyProfile);
        await _context.SaveChangesAsync();

        await _notificationService.NotifyAdminsAsync(
            "New Recruiter Registration",
            $"{user.FullName} from {companyProfile.CompanyName} registered and is awaiting verification.",
            "Verification",
            "/Admin/RecruiterVerification");

        await _notificationService.CreateAsync(
            user.Id,
            "Verification Pending",
            "Thank you for registering! An administrator will verify your company profile before job publishing is enabled.",
            "Verification",
            "/Recruiter/CompanyProfile");

        await _signInManager.SignInAsync(user, isPersistent: false);
        TempData["InfoMessage"] = "Your recruiter account has been created and is pending admin verification.";
        return RedirectToAction("Dashboard", "Recruiter");
    }

    [HttpGet]
    public async Task<IActionResult> ConfirmEmail(string userId, string token)
    {
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(token))
        {
            TempData["ErrorMessage"] = "Invalid email confirmation link.";
            return RedirectToAction(nameof(Login));
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            TempData["ErrorMessage"] = "User account not found.";
            return RedirectToAction(nameof(Login));
        }

        var result = await _userManager.ConfirmEmailAsync(user, token);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded
            ? "Your email address has been verified!"
            : "Could not verify your email address. The link may have expired.";

        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user != null)
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var resetUrl = Url.Action(nameof(ResetPassword), "Account",
                new { email = user.Email, token }, Request.Scheme);

            if (_emailService.IsConfigured && resetUrl != null)
            {
                await _emailService.SendEmailAsync(
                    user.Email!,
                    "Reset your HireExpert password",
                    $"<p>Hello {WebUtility.HtmlEncode(user.FullName)},</p><p>You requested a password reset. Click <a href=\"{WebUtility.HtmlEncode(resetUrl)}\">here</a> to choose a new password.</p><p>If you did not make this request, you can safely ignore this email.</p>");
            }
            else
            {
                ViewBag.SmtpNotConfigured = true;
            }
        }

        ViewBag.Submitted = true;
        return View(model);
    }

    [HttpGet]
    public IActionResult ResetPassword(string? email, string? token)
    {
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(token))
        {
            TempData["ErrorMessage"] = "Invalid password reset link.";
            return RedirectToAction(nameof(Login));
        }

        return View(new ResetPasswordViewModel { Email = email, Token = token });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user == null)
        {
            TempData["SuccessMessage"] = "If an account exists for that email, the password has been reset.";
            return RedirectToAction(nameof(Login));
        }

        var result = await _userManager.ResetPasswordAsync(user, model.Token, model.Password);
        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = "Your password has been reset successfully. You may now sign in.";
            return RedirectToAction(nameof(Login));
        }

        foreach (var error in result.Errors)
            ModelState.AddModelError(string.Empty, error.Description);

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        TempData["SuccessMessage"] = "You have been signed out safely.";
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();

    private async Task<IActionResult> RedirectToDashboardByRoleAsync(ApplicationUser user)
    {
        if (await _userManager.IsInRoleAsync(user, Roles.Admin))
            return RedirectToAction("Dashboard", "Admin");
        if (await _userManager.IsInRoleAsync(user, Roles.Recruiter))
            return RedirectToAction("Dashboard", "Recruiter");
        return RedirectToAction("Dashboard", "Candidate");
    }

    private IActionResult RedirectToDashboardForCurrentUser()
    {
        if (User.IsInRole(Roles.Admin))
            return RedirectToAction("Dashboard", "Admin");
        if (User.IsInRole(Roles.Recruiter))
            return RedirectToAction("Dashboard", "Recruiter");
        return RedirectToAction("Dashboard", "Candidate");
    }
}
