using HireExpert.Data;
using HireExpert.Models;

namespace HireExpert.Services;

public class AdminLogService : IAdminLogService
{
    private readonly ApplicationDbContext _context;

    public AdminLogService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task LogAsync(string adminUserId, string action, string relatedEntity, string description, string? relatedEntityId = null)
    {
        var log = new AdminLog
        {
            AdminUserId = adminUserId,
            Action = action.Length > 120 ? action[..120] : action,
            RelatedEntity = relatedEntity.Length > 120 ? relatedEntity[..120] : relatedEntity,
            RelatedEntityId = relatedEntityId,
            Description = description.Length > 1000 ? description[..1000] : description,
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.AdminLogs.Add(log);
        await _context.SaveChangesAsync();
    }
}
