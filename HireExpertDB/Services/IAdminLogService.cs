namespace HireExpert.Services;

public interface IAdminLogService
{
    Task LogAsync(string adminUserId, string action, string relatedEntity, string description, string? relatedEntityId = null);
}
