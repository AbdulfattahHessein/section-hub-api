using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Common.Students;
using Application.Database;
using Application.Database.Extensions;
using Application.Modules.Identity.Users;
using Application.Services.Reports;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Notifications;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Enrollments;

public sealed class Import(
    IAppDbContext context,
    IUserContext userContext,
    IPasswordService passwords,
    IExcelService excel
) : IResultRequestHandler<Import.Command, Import.Response>
{
    private const string ErrorCodePrefix = "Enrollments.Import";

    public sealed record Command(Guid SectionId, byte[] FileContent, string FileName)
        : IResultRequest<Response>,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromSectionAsync(db, SectionId, ct);
    }

    public sealed record Response(
        int Total,
        int CreatedUsers,
        int Enrolled,
        int Skipped,
        IReadOnlyList<StudentRoster.RowError> Errors
    );

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.SectionId).NotEmpty();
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
        var section = await context.Sections.SingleOrDefaultAsync(
            x => x.Id == command.SectionId,
            ct
        );
        if (section is null)
            return Section.Errors.NotFound(command.SectionId);

        if (!await context.Sections.CanTeachSectionAsync(context, userContext, section.Id, ct))
            return User.Errors.Forbidden();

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

        var studentRole = await context.Roles.SingleOrDefaultAsync(
            x => x.Name == Role.Names.Student,
            ct
        );
        if (studentRole is null)
            return Role.Errors.NotFoundByName(Role.Names.Student);

        var errors = roster.Errors.ToList();
        var codes = roster.Valid.Select(x => x.Code).ToList();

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
        var generatedEmails = roster
            .Valid.Where(x => !usersByCode.ContainsKey(x.Code))
            .Select(x => x.Email)
            .ToList();
        var takenEmails = await context
            .Users.Where(x => generatedEmails.Contains(x.Email))
            .Select(x => x.Email)
            .ToListAsync(ct);
        var takenEmailSet = new HashSet<string>(takenEmails, StringComparer.OrdinalIgnoreCase);

        var toCreate = new List<StudentRoster.Entry>();
        var candidateIds = new List<Guid>();
        var candidateRows = new Dictionary<Guid, StudentRoster.Entry>();

        foreach (var row in roster.Valid)
        {
            if (!usersByCode.TryGetValue(row.Code, out var user))
            {
                if (takenEmailSet.Contains(row.Email))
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
                continue;
            }

            if (!user.IsActive || user.UserType != UserType.Student)
            {
                errors.Add(
                    new StudentRoster.RowError(
                        row.Row,
                        row.Name,
                        row.Code,
                        "الكود مسجل لمستخدم ليس طالبا نشطا."
                    )
                );
                continue;
            }

            candidateIds.Add(user.Id);
            candidateRows[user.Id] = row;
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
            var row = candidateRows[id];
            if (enrolledSet.Contains(id))
            {
                errors.Add(
                    new StudentRoster.RowError(
                        row.Row,
                        row.Name,
                        row.Code,
                        "الطالب مسكن بالفعل في هذا السكشن."
                    )
                );
                continue;
            }
            if (inOtherSet.Contains(id))
            {
                errors.Add(
                    new StudentRoster.RowError(
                        row.Row,
                        row.Name,
                        row.Code,
                        "الطالب مسكن بالفعل في سكشن آخر لنفس المادة."
                    )
                );
                continue;
            }
            toEnrollExisting.Add(id);
        }

        // The addresses the sheet named for students who already have an account. Read before the
        // transaction: a mailbox a student chose is never overwritten, only an empty one filled.
        var namedAddresses = toEnrollExisting
            .Select(id => (Id: id, Address: candidateRows[id].NotificationEmail))
            .Where(x => !string.IsNullOrWhiteSpace(x.Address))
            .ToList();

        var namedIds = namedAddresses.Select(x => x.Id).ToList();
        var existingSettings = namedIds.Count == 0
            ? new Dictionary<Guid, UserNotificationSettings>()
            : await context.UserNotificationSettings
                .Where(x => namedIds.Contains(x.UserId))
                .ToDictionaryAsync(x => x.UserId, ct);

        await using var transaction = await context.Database.BeginTransactionAsync(ct);

        // The same section-row lock as the manual enrolment: concurrent imports (or an
        // import and an enrolment) serialize here, so the count below is committed data.
        await context
            .Sections.Where(x => x.Id == section.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.UpdatedAt, DateTimeOffset.UtcNow), ct);

        // Fail the whole import when seats are insufficient — nothing is saved yet.
        var enrolledCount = await context.SectionEnrollments.CountAsync(
            x => x.SectionId == section.Id,
            ct
        );
        if (enrolledCount + toEnrollExisting.Count + toCreate.Count > section.MaxCapacity)
            return SectionEnrollment.Errors.SectionFull();

        var createdUsers = new List<User>();
        var createdAddresses = new Dictionary<Guid, string>();
        foreach (var row in toCreate)
        {
            var user = StudentAccounts.Create(
                context,
                passwords,
                studentRole,
                row.Name,
                row.Code,
                row.Email
            );

            createdUsers.Add(user);

            if (!string.IsNullOrWhiteSpace(row.NotificationEmail))
                createdAddresses[user.Id] = row.NotificationEmail;
        }

        // A new account's login is the generated placeholder, so the sheet's address is the only
        // mailbox that could ever receive a notice for that student.
        foreach (var (studentId, address) in createdAddresses)
            context.UserNotificationSettings.Add(
                UserNotificationSettings.CreateDefaultWithEmail(studentId, address)
            );

        foreach (var (studentId, address) in namedAddresses)
        {
            if (existingSettings.TryGetValue(studentId, out var settings))
            {
                if (string.IsNullOrWhiteSpace(settings.NotificationEmail))
                    settings.SetNotificationEmail(address);
                continue;
            }

            context.UserNotificationSettings.Add(
                UserNotificationSettings.CreateDefaultWithEmail(studentId, address!)
            );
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
        await transaction.CommitAsync(ct);

        var orderedErrors = errors.OrderBy(x => x.Row).ToList().AsReadOnly();
        return new Response(
            roster.DataRowCount,
            createdUsers.Count,
            toEnrollExisting.Count + createdUsers.Count,
            orderedErrors.Count,
            orderedErrors
        );
    }
}
