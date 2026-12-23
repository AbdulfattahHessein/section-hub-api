using System.Diagnostics.CodeAnalysis;

namespace Domain.Common;

public record Result
{
    public readonly Error? Error;

    [MemberNotNullWhen(false, nameof(Error))]
    public virtual bool IsSucceeded => Error is null;

    [MemberNotNullWhen(true, nameof(Error))]
    public virtual bool IsFailed => !IsSucceeded;

    internal Result() { }

    internal Result(Error error)
    {
        Error = error ?? throw new ArgumentNullException(nameof(error), "Error cannot be null");
    }

    public static implicit operator Result(Error error) => new(error);

    public static Result Success() => new();

    public static Result Failure(Error error) => new(error);

    public TResult Match<TResult>(Func<TResult> onSuccess, Func<Error, TResult> onFailure)
    {
        return IsSucceeded ? onSuccess() : onFailure(Error);
    }
}

public record Result<TValue> : Result
    where TValue : notnull
{
    public readonly TValue? Value;

    // The error is the only honest discriminator. A successful Result<T> always carries a
    // value (the constructor rejects null), while a failed one never does — but for a value
    // type (a tuple, a struct) Value can never be null, so checking Value reported every
    // failure as a success with a default value.
    [MemberNotNullWhen(true, nameof(Value))]
    public override bool IsSucceeded => Error is null;

    [MemberNotNullWhen(false, nameof(Value))]
    public override bool IsFailed => Error is not null;

    internal Result(TValue value)
        : base()
    {
        Value = value ?? throw new ArgumentNullException(nameof(value), "Value cannot be null");
    }

    internal Result(Error error)
        : base(error) { }

    public static implicit operator Result<TValue>(TValue value) => new(value);

    public static implicit operator TValue?(Result<TValue> result) => result.Value;

    public static implicit operator Result<TValue>(Error error) => new(error);

    public static implicit operator Error?(Result<TValue> result) => result.Error;

    public static Result<TValue> Success(TValue value) => new(value);

    public TResult Match<TResult>(Func<TValue, TResult> onSuccess, Func<Error, TResult> onFailure)
    {
        return IsSucceeded ? onSuccess(Value) : onFailure(Error);
    }
    }
