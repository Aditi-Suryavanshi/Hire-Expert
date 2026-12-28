using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HireExpert.Models;

public class Interview
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int ApplicationId { get; set; }

    [ForeignKey(nameof(ApplicationId))]
    public Application Application { get; set; } = null!;

    public DateTime ScheduledAtUtc { get; set; }

    public InterviewMode Mode { get; set; } = InterviewMode.VideoCall;

    [MaxLength(400)]
    public string? MeetingLinkOrLocation { get; set; }

    [MaxLength(1500)]
    public string? Instructions { get; set; }

    public InterviewStatus Status { get; set; } = InterviewStatus.Scheduled;

    [MaxLength(1000)]
    public string? FeedbackNotes { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAtUtc { get; set; }
}
