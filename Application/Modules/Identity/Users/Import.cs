using Application.Authentication;
using Application.Common.CQRS;
using Application.Common.Students;
using Application.Database;
using Application.Services.Reports;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Notifications;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Users;

public sealed class Import(IAppDbContext context, IPasswordService passwords, IExcelService excel)
    : IResultRequestHandler<Import.Command, Import.Response>
{
    private const string ErrorCodePrefix = "Users.Import";

    public sealed record Command(byte[] FileContent, string FileName) : IResultRequest<Response>;

    public sealed record Response(
        int Total,
        int Created,
        int Skipped,
        IReadOnlyList<StudentRoster.RowError> Errors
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

        var errors = roster.Errors.ToList();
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

        var toCreate = new List<StudentRoster.Entry>();
        foreach (var row in roster.Valid)
        {
            if (existingCodeSet.Contains(row.Code))
            {
                errors.Add(
                    new StudentRoster.RowError(
                        row.Row,
                        row.Name,
                        row.Code,
                        $"الكود الجامعي '{row.Code}' مسجل بالفعل."
                    )
                );
                continue;
            }
            if (existingEmailSet.Contains(row.Email))
            {
                errors.Add(
                    new StudentRoster.RowError(
                        row.Row,
                        row.Name,
                        row.Code,
                        $"البريد الإلكتروني '{row.Email}' مسجل بالفعل."
                    )
                );
                continue;
            }
            toCreate.Add(row);
        }

        var created = new List<(User User, string? Address)>();
        foreach (var row in toCreate)
            created.Add((
                StudentAccounts.Create(context, passwords, role, row.Name, row.Code, row.Email),
                row.NotificationEmail
            ));

        // A sheet that carried a real mailbox is the one chance to fill the address a student's
        // notices are copied to: the login stays the generated placeholder, so without this row
        // every notice for that student would be skipped as undeliverable.
        foreach (var (user, address) in created)
        {
            if (string.IsNullOrWhiteSpace(address))
                continue;

            context.UserNotificationSettings.Add(
                UserNotificationSettings.CreateDefaultWithEmail(user.Id, address)
            );
        }

        await context.SaveChangesAsync(ct);

        var orderedErrors = errors.OrderBy(x => x.Row).ToList().AsReadOnly();
        return new Response(
            roster.DataRowCount,
            toCreate.Count,
            orderedErrors.Count,
            orderedErrors
        );
    }
}
