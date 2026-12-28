using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HireExpert.Models;

public class Resume
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int CandidateProfileId { get; set; }

    [ForeignKey(nameof(CandidateProfileId))]
    public CandidateProfile CandidateProfile { get; set; } = null!;

    [Required, MaxLength(260)]
    public string OriginalFileName { get; set; } = string.Empty;

    [Required, MaxLength(260)]
    public string StoredFileName { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string FileExtension { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string ContentType { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }

    public bool IsPrimary { get; set; } = false;

    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAtUtc { get; set; }

    public ICollection<Application> Applications { get; set; } = new List<Application>();

    [NotMapped]
    public string FileSizeDisplay =>
        FileSizeBytes >= 1024 * 1024
            ? $"{FileSizeBytes / (1024.0 * 1024.0):0.00} MB"
            : $"{FileSizeBytes / 1024.0:0.0} KB";
}
