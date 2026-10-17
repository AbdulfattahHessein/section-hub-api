namespace Domain.Common;

public record Error(string Code, string? Description = null)
{
    public string Code { get; init; } = Code;
    public string? Description { get; init; } = Description;

    public static implicit operator string(Error error) => error.Code;

    public static implicit operator Error(string code) => new(code);
}

public record ValidationError(string Code, string? Description = null) : Error(Code, Description)
{
    public static implicit operator string(ValidationError error) => error.Code;

    public static implicit operator ValidationError(string code) => new(code);
}

public record NotFoundError(string Code, string? Description = null) : Error(Code, Description)
{
    public static implicit operator string(NotFoundError error) => error.Code;

    public static implicit operator NotFoundError(string code) => new(code);
}

public record UnauthorizedError(string Code, string? Description = null) : Error(Code, Description)
{
    public static implicit operator string(UnauthorizedError error) => error.Code;

    public static implicit operator UnauthorizedError(string code) => new(code);
}

public record ForbiddenError(string Code, string? Description = null) : Error(Code, Description)
{
    public static implicit operator string(ForbiddenError error) => error.Code;

    public static implicit operator ForbiddenError(string code) => new(code);
}
