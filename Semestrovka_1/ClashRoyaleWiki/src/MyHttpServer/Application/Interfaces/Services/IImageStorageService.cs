namespace MyHttpServer.Application.Interfaces.Services;

public record ImageSaveResult(bool Success, string? Url = null, string? ErrorMessage = null)
{
    public static ImageSaveResult Ok(string url) => new(true, Url: url);
    public static ImageSaveResult Fail(string errorMessage) => new(false, ErrorMessage: errorMessage);
}

public interface IImageStorageService
{
    Task<ImageSaveResult> SaveBase64ImageAsync(
        string rawBase64,
        string? rawExtension,
        string fileNamePrefix,
        CancellationToken cancellationToken = default);
}