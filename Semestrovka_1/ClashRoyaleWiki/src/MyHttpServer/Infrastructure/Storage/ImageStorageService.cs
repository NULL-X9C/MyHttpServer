using MyHttpServer.Application.Interfaces.Services;

namespace MyHttpServer.Infrastructure.Storage;

public class ImageStorageService : IImageStorageService
{
    private const int MaxImageBytes = 5 * 1024 * 1024;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".webp", ".png", ".jpg", ".jpeg"
    };

    private readonly string _cardsFolder;

    public ImageStorageService(string staticFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(staticFolder);
        _cardsFolder = Path.Combine(Path.GetFullPath(staticFolder), "images", "cards");
    }

    public async Task<ImageSaveResult> SaveBase64ImageAsync(
        string rawBase64,
        string? rawExtension,
        string fileNamePrefix,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawBase64))
            return ImageSaveResult.Fail("Не передано содержимое изображения.");

        string safePrefix = (fileNamePrefix ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(safePrefix) ||
            safePrefix.Contains("..") ||
            Path.GetFileName(safePrefix) != safePrefix)
        {
            return ImageSaveResult.Fail("Некорректное имя файла изображения.");
        }

        string ext = string.IsNullOrWhiteSpace(rawExtension)
            ? ".webp"
            : rawExtension.Trim().ToLowerInvariant();

        if (!ext.StartsWith('.'))
            ext = "." + ext;

        if (!AllowedExtensions.Contains(ext))
            return ImageSaveResult.Fail("Поддерживаются только изображения форматов .webp, .png, .jpg и .jpeg.");

        int commaIndex = rawBase64.IndexOf(',');
        string pureBase64 = commaIndex >= 0 ? rawBase64[(commaIndex + 1)..] : rawBase64;

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(pureBase64);
        }
        catch (FormatException)
        {
            return ImageSaveResult.Fail("Передан повреждённый файл изображения.");
        }

        if (bytes.Length == 0 || bytes.Length > MaxImageBytes)
            return ImageSaveResult.Fail("Размер изображения должен быть больше 0 и не превышать 5 МБ.");

        Directory.CreateDirectory(_cardsFolder);

        string fileName = $"{safePrefix}{ext}";
        string fullPath = Path.Combine(_cardsFolder, fileName);
        await File.WriteAllBytesAsync(fullPath, bytes, cancellationToken);

        return ImageSaveResult.Ok($"/images/cards/{fileName}");
    }
}