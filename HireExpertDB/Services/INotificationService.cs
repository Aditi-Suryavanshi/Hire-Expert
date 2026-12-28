using HireExpert.Models;

namespace HireExpert.Services;

public interface INotificationService
{
    Task CreateAsync(string userId, string title, string message, string type = "Info", string? linkUrl = null);
    Task NotifyAdminsAsync(string title, string message, string type = "Info", string? linkUrl = null);
    Task<int> GetUnreadCountAsync(string userId);
}
