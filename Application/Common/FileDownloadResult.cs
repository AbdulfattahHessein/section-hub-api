namespace Application.Common;

public sealed record FileDownloadResult(string FileName, string ContentType, byte[] Content);
