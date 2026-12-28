using HireExpert.Models;

namespace HireExpert.Services;

public interface IResumeService
{
    Task<(bool Success, string? Error, Resume? Resume)> SaveResumeAsync(int candidateProfileId, IFormFile file, bool setAsPrimary);
    Task<(bool Success, string? Error, Stream? FileStream, string? ContentType, string? FileName)> GetResumeFileAsync(Resume resume);
    Task DeleteResumeFileAsync(Resume resume);
}
