using Domain.Common.Exceptions;
using EntityFramework.Exceptions.Common;
using FluentValidation;
using Humanizer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace Api.Infrastructure;

internal sealed class GlobalExceptionHandler(
    IHostEnvironment environment,
    ILogger<GlobalExceptionHandler> logger
) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception ex,
        CancellationToken cancellationToken
    )
    {
        if (ex is ValidationException validationException)
        {
            await WriteValidationErrorAsync(httpContext, validationException, cancellationToken);
            return true;
        }

        logger.LogError(ex, "Unhandled exception occurred");

        var (statusCode, message) = MapException(ex);
        httpContext.Response.StatusCode = statusCode;

        await httpContext.Response.WriteAsJsonAsync(
            BuildErrorResponse(message, ex),
            cancellationToken
        );

        return true;
    }

    private static async Task WriteValidationErrorAsync(
        HttpContext httpContext,
        ValidationException validationException,
        CancellationToken cancellationToken
    )
    {
        httpContext.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;

        var errors = validationException
            .Errors.GroupBy(x => x.PropertyName.Camelize())
            .ToDictionary(g => g.Key, g => g.Select(x => x.ErrorMessage));

        // The title is read by the person who sent the request, so it is Arabic like every other
        // sentence the API returns; "Validation failed" over Arabic field messages was the one
        // response that spoke two languages at once.
        await httpContext.Response.WriteAsJsonAsync(
            new ValidationErrorResponse("بيانات الطلب غير صحيحة.", errors),
            cancellationToken
        );
    }

    private ErrorResponse BuildErrorResponse(string message, Exception ex)
    {
        // Internal details never leave the server outside the development environment.
        if (!environment.IsDevelopment())
            return new ErrorResponse(message);

        return new ErrorResponse(
            message,
            ex.InnerException?.Message,
            ex.StackTrace?.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .ToArray()
        );
    }

    private static (int StatusCode, string Message) MapException(Exception ex) =>
        ex switch
        {
            UnauthorizedAccessException => (
                StatusCodes.Status401Unauthorized,
                "unauthorized, please login"
            ),

            DbEntityRecordNotFoundException => (StatusCodes.Status404NotFound, ex.Message),

            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "The record was modified by another user."
            ),

            UniqueConstraintException => (
                StatusCodes.Status409Conflict,
                "A record with the same unique value already exists."
            ),

            ReferenceConstraintException => (
                StatusCodes.Status400BadRequest,
                "The operation violates a foreign key constraint."
            ),

            CannotInsertNullException => (
                StatusCodes.Status400BadRequest,
                "A required field is missing."
            ),

            MaxLengthExceededException => (
                StatusCodes.Status400BadRequest,
                "One or more values exceed the maximum allowed length."
            ),

            NumericOverflowException => (
                StatusCodes.Status400BadRequest,
                "A numeric value is outside the allowed range."
            ),

            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred."),
        };
}

internal sealed record ErrorResponse(
    string Message,
    string? InnerExceptionMessage = null,
    string[]? StackTrace = null
);

internal sealed record ValidationErrorResponse(
    string Message,
    IDictionary<string, IEnumerable<string>> Errors
);
