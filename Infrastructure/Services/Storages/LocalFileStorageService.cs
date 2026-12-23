using Application.Services.Storages;
using Microsoft.AspNetCore.Hosting;

namespace Infrastructure.Services.Storages;

public class LocalFileStorageService(IWebHostEnvironment webHostEnvironment) : IFileStorageService
{
    private string WwwRootPath
    {
        get
        {
            var wwwroot = Path.Combine(webHostEnvironment.ContentRootPath, "wwwroot");
            if (!Directory.Exists(wwwroot))
            {
                Directory.CreateDirectory(wwwroot);
            }
            return wwwroot;
        }
    }

    public async Task<string> UploadAsync(
        Stream fileStream,
        string fileName,
        string contentType,
        string folderPath,
        CancellationToken cancellationToken = default
    )
    {
        var targetPath = ResolvePath(folderPath);

        if (!Directory.Exists(targetPath))
        {
            Directory.CreateDirectory(targetPath);
        }

        var uniqueFileName = $"{Guid.NewGuid()}_{Path.GetFileName(fileName)}";
        var filePath = Path.Combine(targetPath, uniqueFileName);

        using (var fileStreamOutput = new FileStream(filePath, FileMode.Create))
        {
            await fileStream.CopyToAsync(fileStreamOutput, cancellationToken);
        }

        var relativePath = string.IsNullOrWhiteSpace(folderPath)
            ? $"/{uniqueFileName}"
            : $"/{folderPath.Trim('/')}/{uniqueFileName}";

        return relativePath;
    }

    public Task DeleteAsync(string fileUrl, CancellationToken cancellationToken = default)
    {
        var filePath = ResolvePath(fileUrl);

        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }

        return Task.CompletedTask;
    }

    public Task<Stream?> DownloadAsync(
        string fileUrl,
        CancellationToken cancellationToken = default
    )
    {
        var filePath = ResolvePath(fileUrl);

        if (File.Exists(filePath))
        {
            return Task.FromResult<Stream?>(
                new FileStream(filePath, FileMode.Open, FileAccess.Read)
            );
        }

        return Task.FromResult<Stream?>(null);
    }

    /// <summary>
    /// Maps a stored relative path to a real one and refuses anything that would
    /// land outside wwwroot. The paths come from the database and from request
    /// payloads, so `..` must not be able to reach the rest of the disk.
    /// </summary>
    private string ResolvePath(string relativePath)
    {
        var root = Path.GetFullPath(WwwRootPath);
        var full = Path.GetFullPath(
            Path.Combine(root, (relativePath ?? string.Empty).TrimStart('/', '\\'))
        );

        var inside =
            full.Equals(root, StringComparison.OrdinalIgnoreCase)
            || full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        if (!inside)
            throw new UnauthorizedAccessException(
                $"Path '{relativePath}' escapes the storage root."
            );

        return full;
    }
}
