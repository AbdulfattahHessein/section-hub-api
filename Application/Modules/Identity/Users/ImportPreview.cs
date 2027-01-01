using Application.Authentication;
using Application.Common.CQRS;
using Application.Common.Students;
using Application.Database;
using Application.Services.Reports;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Users;

/// <summary>
/// The same reading of the sheet as <see cref="Import"/>, without writing anything: which rows
/// would be created and which are rejected, so the uploader can look at the sheet before it
/// turns into accounts. It shares the parser, the duplicate rules and the error prefix with the
/// import, so a preview can never promise a different outcome from the import that follows.
/// </summary>
public sealed class ImportPreview(IAppDbContext context, IExcelService excel)
    : IResultRequestHandler<ImportPreview.Command, ImportPreview.Response>
{
    private const string ErrorCodePrefix = "Users.Import";

    public sealed record Command(byte[] FileContent, string FileName) : IResultRequest<Response>;

    /// <summary>One data row of the sheet: what it holds and what the import would do with it.</summary>
    /// <param name="Email">The sign-in address, generated from the code.</param>
    /// <param name="NotificationEmail">
    /// The mailbox the sheet named for notices, shown beside the generated one so the uploader can
    /// see both before saving and know which is which.
    /// </param>
    public sealed record PreviewRow(
        int Row,
        string Name,
        string UniversityCode,
        string Email,
        string? NotificationEmail,
        bool WillCreate,
        string? Reason
    );

    public sealed record Response(
        int Total,
        int WillCreate,
        int Skipped,
        IReadOnlyList<PreviewRow> Rows
    );

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.FileContent)
                .NotEmpty()
                .WithMessage("ملف الإكسيل مطلوب.")
                .Must(b => b.Length <= StudentRoster.MaxFileSizeInBytes)
                .WithMessage("حجم الملف يتجاوز الحد المسموح (5MB).");
            RuleFor(x => x.FileName)
                .NotEmpty()
                .WithMessage("اسم الملف مطلوب.")
                .Must(n => n.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
                .WithMessage("صيغة الملف يجب أن تكون xlsx.");
        }
    }

    public async Task<Result<Response>> Handle(Command command, CancellationToken ct = default)
    {
        IReadOnlyList<IReadOnlyList<string>> rows;
        try
        {
            rows = excel.ReadRows(command.FileContent);
        }
        catch
        {
            return new ValidationError($"{ErrorCodePrefix}.InvalidFile", "تعذر قراءة ملف الإكسيل.");
        }

        var roster = StudentRoster.Parse(rows, ErrorCodePrefix);
        if (roster.Failure is { } failure)
            return failure;

        var role = await context.Roles.SingleOrDefaultAsync(x => x.Name == Role.Names.Student, ct);
        if (role is null)
            return Role.Errors.NotFoundByName(Role.Names.Student);

        var codes = roster.Valid.Select(x => x.Code).ToList();
        var emails = roster.Valid.Select(x => x.Email).ToList();

        var existingCodes = await context
            .Users.Where(x => x.UniversityCode != null && codes.Contains(x.UniversityCode))
            .Select(x => x.UniversityCode!)
            .ToListAsync(ct);

        var existingEmails = await context
            .Users.Where(x => emails.Contains(x.Email))
            .Select(x => x.Email)
            .ToListAsync(ct);

        var existingCodeSet = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        var existingEmailSet = new HashSet<string>(
            existingEmails,
            StringComparer.OrdinalIgnoreCase
        );

        var preview = new List<PreviewRow>(roster.DataRowCount);
        var willCreate = 0;

        foreach (var row in roster.Valid)
        {
            string? reason = null;
            if (existingCodeSet.Contains(row.Code))
                reason = $"الكود الجامعي '{row.Code}' مسجل بالفعل.";
            else if (existingEmailSet.Contains(row.Email))
                reason = $"البريد الإلكتروني '{row.Email}' مسجل بالفعل.";

            if (reason is null)
                willCreate++;

            preview.Add(
                new PreviewRow(
                    row.Row,
                    row.Name,
                    row.Code,
                    row.Email,
                    row.NotificationEmail,
                    reason is null,
                    reason
                )
            );
        }

        // Rejected rows (bad name, bad code, duplicate inside the sheet) are shown too, in the
        // sheet's own order, so nothing is silently dropped between preview and import.
        foreach (var error in roster.Errors)
            preview.Add(
                new PreviewRow(
                    error.Row,
                    error.Name ?? string.Empty,
                    error.UniversityCode ?? string.Empty,
                    string.Empty,
                    null,
                    false,
                    error.Reason
                )
            );

        var ordered = preview.OrderBy(x => x.Row).ToList().AsReadOnly();

        return new Response(
            roster.DataRowCount,
            willCreate,
            ordered.Count(x => !x.WillCreate),
            ordered
        );
    }
    }
