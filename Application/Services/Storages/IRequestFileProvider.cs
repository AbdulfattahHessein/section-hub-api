namespace Application.Services.Storages;

public sealed record RequestFile(
    Stream Content,
    string FileName,
    string ContentType,
    long FileSizeInBytes
);

public interface IRequestFileProvider
{
    Task<RequestFile?> GetFileAsync(
        string fieldName = "file",
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<RequestFile>> GetFilesAsync(
        string fieldName = "files",
        CancellationToken cancellationToken = default
    );
}
