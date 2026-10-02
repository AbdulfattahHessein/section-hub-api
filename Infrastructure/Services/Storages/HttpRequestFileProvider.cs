using Application.Services.Storages;
using Microsoft.AspNetCore.Http;

namespace Infrastructure.Services.Storages;

public class HttpRequestFileProvider(IHttpContextAccessor accessor) : IRequestFileProvider
{
    private readonly IHttpContextAccessor _accessor = accessor;

    public async Task<RequestFile?> GetFileAsync(
        string fieldName = "file",
        CancellationToken cancellationToken = default
    )
    {
        var files = await GetFilesAsync(fieldName, cancellationToken);

        return files.FirstOrDefault();
    }

    public async Task<IReadOnlyList<RequestFile>> GetFilesAsync(
        string fieldName = "files",
        CancellationToken cancellationToken = default
    )
    {
        var httpContext = _accessor.HttpContext;

        var files =
            httpContext
                ?.Request?.Form?.Files.Where(f =>
                    string.IsNullOrEmpty(fieldName) || f.Name == fieldName
                )
                .ToList()
            ?? [];

        if (files.Count == 0)
            return [];

        var result = new List<RequestFile>(files.Count);

        foreach (var file in files)
        {
            var ms = new MemoryStream();

            await file.CopyToAsync(ms, cancellationToken);
            ms.Position = 0;

            result.Add(new RequestFile(ms, file.FileName, file.ContentType, file.Length));
        }

        return result;
    }
}
