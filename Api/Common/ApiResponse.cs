namespace Api.Common;

public class ApiResponse
{
    public string Message { get; set; } = string.Empty;
    public IDictionary<string, string[]>? Errors { get; set; }
}

public class ApiResponse<T> : ApiResponse
{
    public T? Data { get; set; }
}

public static class ApiResponses
{
    public static ApiResponse<T> Success<T>(T data, string message = "Succeeded") =>
        new() { Data = data, Message = message };

    public static ApiResponse Success(string message = "Succeeded") => new() { Message = message };

    public static ApiResponse Failure(string message = "Failed") => new() { Message = message };

    public static ApiResponse Failure(
        IDictionary<string, string[]> errors,
        string message = "Failed"
    ) => new() { Message = message, Errors = errors };
}
