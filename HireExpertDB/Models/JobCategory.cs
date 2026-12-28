using System.ComponentModel.DataAnnotations;

namespace HireExpert.Models;

public class JobCategory
{
    [Key]
    public int Id { get; set; }

    [Required, MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(80)]
    public string IconClass { get; set; } = "bi-briefcase";

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAtUtc { get; set; }

    public ICollection<Job> Jobs { get; set; } = new List<Job>();
}
