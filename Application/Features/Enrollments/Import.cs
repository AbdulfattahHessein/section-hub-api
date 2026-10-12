using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Services.Reports;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Enrollments;

public sealed class Import(
    IAppDbContext context,
    IPasswordService passwords,
    IExcelService excel
) : IResultRequestHandler<Import.Command, Import.Response>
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

    public sealed record Command(Guid SectionId, byte[] FileContent, string FileName)
        : IResultRequest<Response>,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromSectionAsync(db, SectionId, ct);
    }

    public sealed record RowError(int Row, string? Name, string? UniversityCode, string Reason);

    public sealed record Response(
        int Total,
        int CreatedUsers,
        int Enrolled,
        int Skipped,
        IReadOnlyList<RowError> Errors
    );

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.SectionId).NotEmpty();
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
        var section = await context.Sections.SingleOrDefaultAsync(
            x => x.Id == command.SectionId,
            ct
        );
        if (section is null)
            return Section.Errors.NotFound(command.SectionId);

        IReadOnlyList<IReadOnlyList<string>> rows;
        try
        {
            rows = excel.ReadRows(command.FileContent);
        }
        catch
        {
            return new ValidationError("Enrollments.Import.InvalidFile", "تعذر قراءة ملف الإكسيل.");
        }

        if (rows.Count == 0)
            return new ValidationError("Enrollments.Import.EmptyFile", "ملف الإكسيل فارغ.");

        var nameIndex = FindColumn(rows[0], NameHeaders);
        var codeIndex = FindColumn(rows[0], CodeHeaders);

        if (nameIndex < 0 || codeIndex < 0)
            return new ValidationError(
                "Enrollments.Import.MissingColumns",
                "أعمدة الشيت يجب أن تحتوي على الاسم والكود الجامعي (Name, UniversityCode)."
            );

        var studentRole = await context.Roles.SingleOrDefaultAsync(
            x => x.Name == Role.Names.Student,
            ct
        );
        if (studentRole is null)
            return Role.Errors.NotFoundByName(Role.Names.Student);

        var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var valid = new List<(int Row, string Name, string Code)>();
        var errors = new List<RowError>();
        var dataRowCount = 0;

        for (var i = 1; i < rows.Count; i++)
        {
            var cells = rows[i];
            var name = Cell(cells, nameIndex);
            var code = Cell(cells, codeIndex);

            if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(code))
                continue;

            dataRowCount++;
            var excelRow = i + 1;

            if (dataRowCount > MaxDataRows)
                return new ValidationError(
                    "Enrollments.Import.TooManyRows",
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

            valid.Add((excelRow, name, code));
        }

        if (dataRowCount == 0)
            return new ValidationError(
                "Enrollments.Import.EmptyFile",
                "ملف الإكسيل لا يحتوي على بيانات."
            );

        var codes = valid.Select(x => x.Code).ToList();

        var existingUsers = await context
            .Users.Where(x => x.UniversityCode != null && codes.Contains(x.UniversityCode))
            .Select(x => new
            {
                x.Id,
                x.UniversityCode,
                x.IsActive,
                x.UserType,
            })
            .ToListAsync(ct);

        var usersByCode = existingUsers.ToDictionary(
            x => x.UniversityCode!,
            StringComparer.OrdinalIgnoreCase
        );

        // Emails are generated from codes; guard against a manually registered clash.
        var generatedEmails = valid
            .Where(x => !usersByCode.ContainsKey(x.Code))
            .Select(x => $"{x.Code}@{StudentEmailDomain}".ToLowerInvariant())
            .ToList();
        var takenEmails = await context
            .Users.Where(x => generatedEmails.Contains(x.Email))
            .Select(x => x.Email)
            .ToListAsync(ct);
        var takenEmailSet = new HashSet<string>(takenEmails, StringComparer.OrdinalIgnoreCase);

        var toCreate = new List<(int Row, string Name, string Code, string Email)>();
        var candidateIds = new List<Guid>();
        var candidateRows = new Dictionary<Guid, (string Name, string Code)>();

        foreach (var row in valid)
        {
            if (!usersByCode.TryGetValue(row.Code, out var user))
            {
                var email = $"{row.Code}@{StudentEmailDomain}".ToLowerInvariant();
                if (takenEmailSet.Contains(email))
                {
                    errors.Add(
                        new RowError(
                            row.Row,
                            row.Name,
                            row.Code,
                            $"البريد الإلكتروني '{email}' مسجل بالفعل."
                        )
                    );
                    continue;
                }
                toCreate.Add((row.Row, row.Name, row.Code, email));
                continue;
            }

            if (!user.IsActive || user.UserType != UserType.Student)
            {
                errors.Add(
                    new RowError(
                        row.Row,
                        row.Name,
                        row.Code,
                        "الكود مسجل لمستخدم ليس طالبا نشطا."
                    )
                );
                continue;
            }

            candidateIds.Add(user.Id);
            candidateRows[user.Id] = (row.Name, row.Code);
        }

        var enrolledIds = await context
            .SectionEnrollments.Where(x => x.SectionId == section.Id)
            .Select(x => x.StudentId)
            .ToListAsync(ct);
        var enrolledSet = new HashSet<Guid>(enrolledIds);

        var offeringSectionIds = await context
            .Sections.Where(x => x.CourseOfferingId == section.CourseOfferingId)
            .Select(x => x.Id)
            .ToListAsync(ct);

        var inOtherSection = await context
            .SectionEnrollments.Where(x =>
                offeringSectionIds.Contains(x.SectionId)
                && x.SectionId != section.Id
                && candidateIds.Contains(x.StudentId)
            )
            .Select(x => x.StudentId)
            .ToListAsync(ct);
        var inOtherSet = new HashSet<Guid>(inOtherSection);

        var toEnrollExisting = new List<Guid>();
        foreach (var id in candidateIds)
        {
            var (name, code) = candidateRows[id];
            var row = valid.First(x => x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)).Row;
            if (enrolledSet.Contains(id))
            {
                errors.Add(new RowError(row, name, code, "الطالب مسكن بالفعل في هذا السكشن."));
                continue;
            }
            if (inOtherSet.Contains(id))
            {
                errors.Add(
                    new RowError(
                        row,
                        name,
                        code,
                        "الطالب مسكن بالفعل في سكشن آخر لنفس المادة."
                    )
                );
                continue;
            }
            toEnrollExisting.Add(id);
        }

        // Fail the whole import when seats are insufficient — nothing is saved yet.
        if (enrolledSet.Count + toEnrollExisting.Count + toCreate.Count > section.MaxCapacity)
            return SectionEnrollment.Errors.SectionFull();

        var createdUsers = new List<User>();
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
            user.PasswordHash = passwords.HashPassword(user, row.Email);
            user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = studentRole.Id });
            context.Users.Add(user);
            createdUsers.Add(user);
        }

        foreach (var id in toEnrollExisting)
            context.SectionEnrollments.Add(
                new SectionEnrollment { SectionId = section.Id, StudentId = id }
            );

        foreach (var user in createdUsers)
            context.SectionEnrollments.Add(
                new SectionEnrollment { SectionId = section.Id, StudentId = user.Id }
            );

        await context.SaveChangesAsync(ct);

        var orderedErrors = errors.OrderBy(x => x.Row).ToList().AsReadOnly();
        return new Response(
            dataRowCount,
            createdUsers.Count,
            toEnrollExisting.Count + createdUsers.Count,
            orderedErrors.Count,
            orderedErrors
        );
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
