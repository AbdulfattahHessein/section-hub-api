namespace Application.Services.Storages;

public interface IFileStorageService
{
    Task<string> UploadAsync(
        Stream fileStream,
        string fileName,
        string contentType,
        string folderPath,
        CancellationToken cancellationToken = default
    );
    Task DeleteAsync(string fileUrl, CancellationToken cancellationToken = default);
    Task<Stream?> DownloadAsync(string fileUrl, CancellationToken cancellationToken = default);
}
