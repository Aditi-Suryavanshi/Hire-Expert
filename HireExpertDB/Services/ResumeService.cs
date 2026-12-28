using HireExpert.Data;
using HireExpert.Models;
using Microsoft.EntityFrameworkCore;

namespace HireExpert.Services;

public class ResumeService : IResumeService
{
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _environment;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ResumeService> _logger;

    private static readonly Dictionary<string, string[]> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = new[] { "application/pdf" },
        [".doc"] = new[] { "application/msword", "application/octet-stream" },
        [".docx"] = new[] { "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "application/zip", "application/octet-stream" }
    };

    public ResumeService(
        ApplicationDbContext context,
        IWebHostEnvironment environment,
        IConfiguration configuration,
        ILogger<ResumeService> logger)
    {
        _context = context;
        _environment = environment;
        _configuration = configuration;
        _logger = logger;
    }

    private string GetStorageRoot()
    {
        var configured = _configuration["FileStorage:ResumeStoragePath"] ?? "App_Data/Resumes";
        var fullPath = Path.IsPathRooted(configured)
            ? configured
            : Path.Combine(_environment.ContentRootPath, configured);
        Directory.CreateDirectory(fullPath);
        return fullPath;
    }

    public async Task<(bool Success, string? Error, Resume? Resume)> SaveResumeAsync(int candidateProfileId, IFormFile file, bool setAsPrimary)
    {
        if (file == null || file.Length == 0)
            return (false, "Please select a resume file to upload.", null);

        var maxBytes = long.TryParse(_configuration["FileStorage:MaxResumeSizeBytes"], out var m) ? m : 5 * 1024 * 1024;
        if (file.Length > maxBytes)
            return (false, $"File size exceeds the maximum allowed limit of {maxBytes / (1024 * 1024)} MB.", null);

        var extension = Path.GetExtension(file.FileName)?.ToLowerInvariant() ?? string.Empty;
        if (!AllowedMimeTypes.TryGetValue(extension, out var validMimes))
            return (false, "Only PDF, DOC, and DOCX resume formats are allowed.", null);

        if (!validMimes.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
            return (false, "The uploaded file's content type does not match a valid resume format.", null);

        // Validate basic file header signature
        using (var headerStream = file.OpenReadStream())
        {
            var header = new byte[4];
            var bytesRead = await headerStream.ReadAsync(header.AsMemory(0, 4));
            if (bytesRead < 4)
                return (false, "The uploaded file appears to be empty or corrupted.", null);

            if (extension == ".pdf" && !(header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46))
                return (false, "Invalid PDF file signature.", null);

            if (extension == ".docx" && !(header[0] == 0x50 && header[1] == 0x4B))
                return (false, "Invalid DOCX file signature.", null);

            if (extension == ".doc" && !(header[0] == 0xD0 && header[1] == 0xCF && header[2] == 0x11 && header[3] == 0xE0))
                return (false, "Invalid DOC file signature.", null);
        }

        var safeOriginalName = Path.GetFileName(file.FileName);
        if (safeOriginalName.Length > 200)
            safeOriginalName = safeOriginalName[..200] + extension;

        var storedName = $"{candidateProfileId}_{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(GetStorageRoot(), storedName);

        try
        {
            await using var output = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await file.CopyToAsync(output);

            var hasExistingPrimary = await _context.Resumes
                .AnyAsync(r => r.CandidateProfileId == candidateProfileId && r.IsPrimary);

            var makePrimary = setAsPrimary || !hasExistingPrimary;
            if (makePrimary)
            {
                var existing = await _context.Resumes
                    .Where(r => r.CandidateProfileId == candidateProfileId && r.IsPrimary)
                    .ToListAsync();
                foreach (var item in existing)
                {
                    item.IsPrimary = false;
                }
            }

            var resume = new Resume
            {
                CandidateProfileId = candidateProfileId,
                OriginalFileName = safeOriginalName,
                StoredFileName = storedName,
                FileExtension = extension,
                ContentType = extension switch
                {
                    ".pdf" => "application/pdf",
                    ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    _ => "application/msword"
                },
                FileSizeBytes = file.Length,
                IsPrimary = makePrimary,
                UploadedAtUtc = DateTime.UtcNow
            };

            _context.Resumes.Add(resume);
            await _context.SaveChangesAsync();

            return (true, null, resume);
        }
        catch (Exception ex)
        {
            if (File.Exists(fullPath))
            {
                try { File.Delete(fullPath); } catch { /* ignore cleanup failure */ }
            }
            _logger.LogError(ex, "Error saving resume for candidate profile {CandidateProfileId}.", candidateProfileId);
            return (false, "An error occurred while saving your resume. Please try again.", null);
        }
    }

    public Task<(bool Success, string? Error, Stream? FileStream, string? ContentType, string? FileName)> GetResumeFileAsync(Resume resume)
    {
        var safeFileName = Path.GetFileName(resume.StoredFileName);
        var fullPath = Path.Combine(GetStorageRoot(), safeFileName);
        if (!File.Exists(fullPath))
            return Task.FromResult<(bool, string?, Stream?, string?, string?)>((false, "Resume file not found on server.", null, null, null));

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult<(bool, string?, Stream?, string?, string?)>((true, null, stream, resume.ContentType, resume.OriginalFileName));
    }

    public Task DeleteResumeFileAsync(Resume resume)
    {
        var safeFileName = Path.GetFileName(resume.StoredFileName);
        var fullPath = Path.Combine(GetStorageRoot(), safeFileName);
        if (File.Exists(fullPath))
        {
            try
            {
                File.Delete(fullPath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not delete resume file {FileName}.", safeFileName);
            }
        }
        return Task.CompletedTask;
    }
}
