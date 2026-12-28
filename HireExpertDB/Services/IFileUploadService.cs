namespace HireExpert.Services;

public interface IFileUploadService
{
    Task<(bool Success, string? Error, string? RelativeUrl)> SaveImageAsync(IFormFile file, string subFolder, string? oldRelativeUrl = null);
}
