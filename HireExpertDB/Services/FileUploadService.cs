namespace HireExpert.Services;

public class FileUploadService : IFileUploadService
{
    private readonly IWebHostEnvironment _environment;
    private readonly IConfiguration _configuration;

    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
    private static readonly string[] AllowedContentTypes = { "image/jpeg", "image/png", "image/webp" };

    public FileUploadService(IWebHostEnvironment environment, IConfiguration configuration)
    {
        _environment = environment;
        _configuration = configuration;
    }

    public async Task<(bool Success, string? Error, string? RelativeUrl)> SaveImageAsync(IFormFile file, string subFolder, string? oldRelativeUrl = null)
    {
        if (file == null || file.Length == 0)
            return (false, "Please select an image file.", null);

        var maxBytes = long.TryParse(_configuration["FileStorage:MaxImageSizeBytes"], out var m) ? m : 2 * 1024 * 1024;
        if (file.Length > maxBytes)
            return (false, $"Image size must not exceed {maxBytes / (1024 * 1024)} MB.", null);

        var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant() ?? string.Empty;
        if (!AllowedExtensions.Contains(ext) || !AllowedContentTypes.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
            return (false, "Only JPG, JPEG, PNG, and WEBP images are allowed.", null);

        var safeFolder = Path.GetFileName(subFolder);
        var uploadDir = Path.Combine(_environment.WebRootPath, "uploads", safeFolder);
        Directory.CreateDirectory(uploadDir);

        var fileName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(uploadDir, fileName);

        await using (var stream = new FileStream(fullPath, FileMode.CreateNew))
        {
            await file.CopyToAsync(stream);
        }

        if (!string.IsNullOrWhiteSpace(oldRelativeUrl) && oldRelativeUrl.StartsWith($"/uploads/{safeFolder}/", StringComparison.OrdinalIgnoreCase))
        {
            var oldName = Path.GetFileName(oldRelativeUrl);
            var oldPath = Path.Combine(uploadDir, oldName);
            if (File.Exists(oldPath))
            {
                try { File.Delete(oldPath); } catch { /* ignore */ }
            }
        }

        return (true, null, $"/uploads/{safeFolder}/{fileName}");
    }
}
