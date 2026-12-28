using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HireExpert.Models;

public class CompanyProfile
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int RecruiterProfileId { get; set; }

    [ForeignKey(nameof(RecruiterProfileId))]
    public RecruiterProfile RecruiterProfile { get; set; } = null!;

    [Required, MaxLength(180)]
    public string CompanyName { get; set; } = string.Empty;

    [MaxLength(260)]
    public string? LogoPath { get; set; }

    [MaxLength(260)]
    public string? Website { get; set; }

    [MaxLength(120)]
    public string? Industry { get; set; }

    [MaxLength(60)]
    public string? CompanySize { get; set; }

    public int? FoundedYear { get; set; }

    [MaxLength(300)]
    public string? Address { get; set; }

    [MaxLength(100)]
    public string? City { get; set; }

    [MaxLength(100)]
    public string? State { get; set; }

    [MaxLength(100)]
    public string? Country { get; set; }

    [MaxLength(2500)]
    public string? Description { get; set; }

    [MaxLength(150), EmailAddress]
    public string? ContactEmail { get; set; }

    [MaxLength(25)]
    public string? ContactNumber { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAtUtc { get; set; }

    public ICollection<Job> Jobs { get; set; } = new List<Job>();
}
