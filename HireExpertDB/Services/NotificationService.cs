using HireExpert.Data;
using HireExpert.Hubs;
using HireExpert.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace HireExpert.Services;

public class NotificationService : INotificationService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IHubContext<NotificationHub> _hubContext;

    public NotificationService(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IHubContext<NotificationHub> hubContext)
    {
        _context = context;
        _userManager = userManager;
        _hubContext = hubContext;
    }

    public async Task CreateAsync(string userId, string title, string message, string type = "Info", string? linkUrl = null)
    {
        var notification = new Notification
        {
            UserId = userId,
            Title = title.Length > 180 ? title[..180] : title,
            Message = message.Length > 1000 ? message[..1000] : message,
            Type = type,
            LinkUrl = linkUrl,
            IsRead = false,
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.Notifications.Add(notification);
        await _context.SaveChangesAsync();

        var unreadCount = await GetUnreadCountAsync(userId);
        await _hubContext.Clients.Group($"user:{userId}").SendAsync("ReceiveNotification", new
        {
            id = notification.Id,
            title = notification.Title,
            message = notification.Message,
            type = notification.Type,
            linkUrl = notification.LinkUrl,
            createdAt = notification.CreatedAtUtc.ToString("o"),
            unreadCount
        });
    }

    public async Task NotifyAdminsAsync(string title, string message, string type = "Info", string? linkUrl = null)
    {
        var admins = await _userManager.GetUsersInRoleAsync(Roles.Admin);
        foreach (var admin in admins)
        {
            await CreateAsync(admin.Id, title, message, type, linkUrl);
        }
    }

    public async Task<int> GetUnreadCountAsync(string userId)
    {
        return await _context.Notifications
            .AsNoTracking()
            .CountAsync(n => n.UserId == userId && !n.IsRead);
    }
}
