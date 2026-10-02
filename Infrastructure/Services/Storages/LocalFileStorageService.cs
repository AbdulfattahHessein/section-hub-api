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
        var targetPath = WwwRootPath;

        if (!string.IsNullOrWhiteSpace(folderPath))
        {
            targetPath = Path.Combine(targetPath, folderPath);
        }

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
            : $"/{folderPath}/{uniqueFileName}";

        return relativePath;
    }

    public Task DeleteAsync(string fileUrl, CancellationToken cancellationToken = default)
    {
        var relativePath = fileUrl.TrimStart('/');
        var filePath = Path.Combine(WwwRootPath, relativePath);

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
        var relativePath = fileUrl.TrimStart('/');
        var filePath = Path.Combine(WwwRootPath, relativePath);

        if (File.Exists(filePath))
        {
            return Task.FromResult<Stream?>(
                new FileStream(filePath, FileMode.Open, FileAccess.Read)
            );
        }

        return Task.FromResult<Stream?>(null);
    }
}
