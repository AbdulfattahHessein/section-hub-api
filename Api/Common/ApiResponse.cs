using System.Text.Json.Serialization;

namespace Api.Common;

public record ApiResponse
{
    protected ApiResponse() { }

    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// The domain error code behind a failure (<c>User.Deleted</c>, <c>User.LastAdmin</c>), so a
    /// screen can pick its own copy for a case it knows instead of matching on the sentence.
    /// Null on success, and left out of the payload when it is null.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Code { get; set; }
    public IDictionary<string, string[]>? Errors { get; set; }

    public static ApiResponse<T> Success<T>(T data, string message = "Succeeded") =>
        new(data) { Message = message };

    public static ApiResponse Success(string message = "Succeeded") => new() { Message = message };

    public static ApiResponse Failure(string message = "Failed", string? code = null) =>
        new() { Message = message, Code = code };

    public static ApiResponse Failure(
        IDictionary<string, string[]> errors,
        string message = "Failed"
    ) => new() { Message = message, Errors = errors };
}

public record ApiResponse<T>(T Data) : ApiResponse;
