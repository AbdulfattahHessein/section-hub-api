namespace Api.Common;

public record ApiResponse
{
    protected ApiResponse() { }

    public string Message { get; set; } = string.Empty;
    public IDictionary<string, string[]>? Errors { get; set; }

    public static ApiResponse<T> Success<T>(T data, string message = "Succeeded") =>
        new(data) { Message = message };

    public static ApiResponse Success(string message = "Succeeded") => new() { Message = message };

    public static ApiResponse Failure(string message = "Failed") => new() { Message = message };

    public static ApiResponse Failure(
        IDictionary<string, string[]> errors,
        string message = "Failed"
    ) => new() { Message = message, Errors = errors };
}

public record ApiResponse<T>(T Data) : ApiResponse;
