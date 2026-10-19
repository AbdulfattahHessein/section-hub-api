using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Services.Reports;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Users;

public sealed class Import(IAppDbContext context, IPasswordService passwords, IExcelService excel)
    : IResultRequestHandler<Import.Command, Import.Response>
{
    private const string StudentEmailDomain = "sectionhub.local";
    private const long MaxFileSizeInBytes = 5 * 1024 * 1024;
    private const int MaxDataRows = 2000;

    private static readonly string[] NameHeaders =
    [
        "name",
        "studentname",
        "student name",
        "الاسم",
        "اسم الطالب",
        "الإسم",
    ];

    private static readonly string[] CodeHeaders =
    [
        "universitycode",
        "university code",
        "code",
        "studentcode",
        "student code",
        "الكود الجامعي",
        "الكود",
        "كود الطالب",
    ];

    public sealed record Command(byte[] FileContent, string FileName) : IResultRequest<Response>;

    public sealed record RowError(int Row, string? Name, string? UniversityCode, string Reason);

    public sealed record Response(
        int Total,
        int Created,
        int Skipped,
        IReadOnlyList<RowError> Errors
    );

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.FileContent)
                .NotEmpty()
                .WithMessage("ملف الإكسيل مطلوب.")
                .Must(b => b.Length <= MaxFileSizeInBytes)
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
            return new ValidationError("Users.Import.InvalidFile", "تعذر قراءة ملف الإكسيل.");
        }

        if (rows.Count == 0)
            return new ValidationError("Users.Import.EmptyFile", "ملف الإكسيل فارغ.");

        var header = rows[0];
        var nameIndex = FindColumn(header, NameHeaders);
        var codeIndex = FindColumn(header, CodeHeaders);

        if (nameIndex < 0 || codeIndex < 0)
            return new ValidationError(
                "Users.Import.MissingColumns",
                "أعمدة الشيت يجب أن تحتوي على الاسم والكود الجامعي (Name, UniversityCode)."
            );

        var role = await context.Roles.SingleOrDefaultAsync(x => x.Name == Role.Names.Student, ct);
        if (role is null)
            return Role.Errors.NotFoundByName(Role.Names.Student);

        var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var valid = new List<(int Row, string Name, string Code, string Email)>();
        var errors = new List<RowError>();
        var dataRowCount = 0;

        for (var i = 1; i < rows.Count; i++)
        {
            var cells = rows[i];
            var name = Cell(cells, nameIndex);
            var code = Cell(cells, codeIndex);

            if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(code))
                continue; // skip fully blank rows silently

            dataRowCount++;
            var excelRow = i + 1;

            if (dataRowCount > MaxDataRows)
                return new ValidationError(
                    "Users.Import.TooManyRows",
                    $"عدد الصفوف يتجاوز الحد المسموح ({MaxDataRows})."
                );

            if (string.IsNullOrWhiteSpace(name))
            {
                errors.Add(new RowError(excelRow, name, code, "الاسم مطلوب."));
                continue;
            }
            if (name.Length > 256)
            {
                errors.Add(new RowError(excelRow, name, code, "الاسم أطول من الحد المسموح."));
                continue;
            }
            if (string.IsNullOrWhiteSpace(code))
            {
                errors.Add(new RowError(excelRow, name, code, "الكود الجامعي مطلوب."));
                continue;
            }
            if (code.Length > 50)
            {
                errors.Add(
                    new RowError(excelRow, name, code, "الكود الجامعي أطول من الحد المسموح.")
                );
                continue;
            }
            if (!seenCodes.Add(code))
            {
                errors.Add(
                    new RowError(excelRow, name, code, $"الكود الجامعي '{code}' مكرر داخل الشيت.")
                );
                continue;
            }

            valid.Add((excelRow, name, code, $"{code}@{StudentEmailDomain}"));
        }

        if (dataRowCount == 0)
            return new ValidationError(
                "Users.Import.EmptyFile",
                "ملف الإكسيل لا يحتوي على بيانات."
            );

        var codes = valid.Select(x => x.Code).ToList();
        var emails = valid.Select(x => x.Email).ToList();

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

        var toCreate = new List<(int Row, string Name, string Code, string Email)>();
        foreach (var row in valid)
        {
            if (existingCodeSet.Contains(row.Code))
            {
                errors.Add(
                    new RowError(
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
                    new RowError(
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

        foreach (var row in toCreate)
        {
            var user = new User
            {
                Name = row.Name,
                Email = row.Email,
                PasswordHash = string.Empty,
                UniversityCode = row.Code,
                IsActive = true,
                UserType = UserType.Student,
            };
            // Initial password equals the generated email; the student changes it after login.
            user.PasswordHash = passwords.HashPassword(user, row.Email);
            user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
            context.Users.Add(user);
        }

        await context.SaveChangesAsync(ct);

        var orderedErrors = errors.OrderBy(x => x.Row).ToList().AsReadOnly();
        return new Response(dataRowCount, toCreate.Count, orderedErrors.Count, orderedErrors);
    }

    private static int FindColumn(IReadOnlyList<string> header, string[] aliases)
    {
        for (var i = 0; i < header.Count; i++)
        {
            var normalized = header[i].Replace(" ", "").Replace("_", "").ToLowerInvariant();
            if (aliases.Contains(normalized))
                return i;
        }
        return -1;
    }

    private static string Cell(IReadOnlyList<string> cells, int index) =>
        index < cells.Count ? cells[index].Trim() : string.Empty;
}
