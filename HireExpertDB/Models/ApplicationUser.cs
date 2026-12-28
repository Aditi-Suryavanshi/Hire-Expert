using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace HireExpert.Models;

public class ApplicationUser : IdentityUser
{
    [Required, MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? MobileNumber { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsBlocked { get; set; } = false;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAtUtc { get; set; }

    public DateTime? LastLoginAtUtc { get; set; }

    // Navigation properties
    public CandidateProfile? CandidateProfile { get; set; }
    public RecruiterProfile? RecruiterProfile { get; set; }
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
    public ICollection<AdminLog> AdminLogs { get; set; } = new List<AdminLog>();
}
