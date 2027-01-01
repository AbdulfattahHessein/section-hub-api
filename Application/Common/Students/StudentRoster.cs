using Domain.Common;

namespace Application.Common.Students;

/// <summary>
/// One reading of a student roster sheet, shared by the two screens that accept one: the users
/// list and a section's enrolment. Both got their own copy of the header aliases, the row rules
/// and the generated email rule, and the copies had already drifted — one lowercased the
/// generated email, the other stored it as typed, so the same row produced two different
/// accounts depending on which screen read it.
/// </summary>
/// <remarks>
/// Pure: it reads rows already parsed from the workbook and returns either the rejected file or
/// the accepted rows. Each caller keeps its own error-code prefix (Users.Import / Enrollments.Import)
/// so its responses are unchanged, and its own meaning of what happens next.
/// </remarks>
public static class StudentRoster
{
    /// <summary>Every student email is the university code at this domain, lowercased.</summary>
    public const string EmailDomain = "sectionhub.local";

    public const long MaxFileSizeInBytes = 5 * 1024 * 1024;

    /// <summary>Rows of data (not counting the header) a sheet may carry.</summary>
    public const int MaxDataRows = 2000;

    private const int MaxNameLength = 256;
    private const int MaxCodeLength = 50;

    private static readonly string[] NameHeaders = Aliases(
        "Name",
        "StudentName",
        "الاسم",
        "اسم الطالب",
        "الإسم"
    );

    private static readonly string[] CodeHeaders = Aliases(
        "UniversityCode",
        "Code",
        "StudentCode",
        "الكود الجامعي",
        "الكود",
        "كود الطالب"
    );

    /// <summary>
    /// The optional third column: a mailbox the student's notices may be copied to. Optional on
    /// purpose - a class list that carries no addresses keeps the generated login and gets no
    /// mail, which is what every sheet did before the column existed.
    /// </summary>
    private static readonly string[] EmailHeaders = Aliases(
        "Email",
        "NotificationEmail",
        // What the downloaded template prints: the same column, named so nobody reads it as the
        // sign-in address. Old sheets headed "Email" keep working.
        "NotificationEmail (بريد التنبيهات)",
        "Mail",
        "البريد الإلكتروني",
        "البريد الالكتروني",
        "الإيميل",
        "الايميل",
        "البريد"
    );

    /// <summary>An accepted row: a student to create or to enrol.</summary>
    /// <param name="Email">The login address, generated from the code. Never the sheet's.</param>
    /// <param name="NotificationEmail">
    /// The mailbox the sheet named for notices, or null when the column is absent or the cell is
    /// blank. It never replaces the login: the student still signs in with the generated address.
    /// </param>
    public sealed record Entry(
        int Row,
        string Name,
        string Code,
        string Email,
        string? NotificationEmail = null
    );

    /// <summary>A rejected row, reported back to the uploader.</summary>
    public sealed record RowError(int Row, string? Name, string? UniversityCode, string Reason);

    /// <summary>
    /// <paramref name="Failure"/> is set when the whole file was rejected (nothing can be
    /// imported); otherwise <paramref name="Valid"/> and <paramref name="Errors"/> hold the rows
    /// that survived and the ones that did not.
    /// </summary>
    public sealed record Outcome(
        Error? Failure,
        IReadOnlyList<Entry> Valid,
        IReadOnlyList<RowError> Errors,
        int DataRowCount
    );

    /// <summary>
    /// Reads a roster sheet. <paramref name="errorCodePrefix"/> is joined with the rule that
    /// failed, e.g. <c>Users.Import.EmptyFile</c>.
    /// </summary>
    public static Outcome Parse(IReadOnlyList<IReadOnlyList<string>> rows, string errorCodePrefix)
    {
        if (rows.Count == 0)
            return Reject(errorCodePrefix, "EmptyFile", "ملف الإكسيل فارغ.");

        var nameIndex = FindColumn(rows[0], NameHeaders);
        var codeIndex = FindColumn(rows[0], CodeHeaders);

        if (nameIndex < 0 || codeIndex < 0)
            return Reject(
                errorCodePrefix,
                "MissingColumns",
                "أعمدة الشيت يجب أن تحتوي على الاسم والكود الجامعي (Name, UniversityCode)."
            );

        var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var valid = new List<Entry>();
        var errors = new List<RowError>();
        var dataRowCount = 0;

        // Absent column: no row can name a mailbox, and nothing else about the sheet changes.
        var emailIndex = FindColumn(rows[0], EmailHeaders);

        for (var i = 1; i < rows.Count; i++)
        {
            var cells = rows[i];
            var name = Cell(cells, nameIndex);
            var code = Cell(cells, codeIndex);
            var notificationEmail = emailIndex >= 0 ? Cell(cells, emailIndex) : string.Empty;

            // Fully blank rows are layout, not data.
            if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(code))
                continue;

            dataRowCount++;
            var excelRow = i + 1;

            if (dataRowCount > MaxDataRows)
                return Reject(
                    errorCodePrefix,
                    "TooManyRows",
                    $"عدد الصفوف يتجاوز الحد المسموح ({MaxDataRows})."
                );

            string? reason = null;
            if (string.IsNullOrWhiteSpace(name))
                reason = "الاسم مطلوب.";
            else if (name.Length > MaxNameLength)
                reason = "الاسم أطول من الحد المسموح.";
            else if (string.IsNullOrWhiteSpace(code))
                reason = "الكود الجامعي مطلوب.";
            else if (code.Length > MaxCodeLength)
                reason = "الكود الجامعي أطول من الحد المسموح.";
            else if (!seenCodes.Add(code))
                reason = $"الكود الجامعي '{code}' مكرر داخل الشيت.";
            // A mailbox that is not a mailbox would swallow every notice for that student, so the
            // row is refused rather than stored - the same rule the settings screen applies.
            else if (notificationEmail.Length > 0 && !IsValidAddress(notificationEmail))
                reason = "البريد الإلكتروني غير صحيح.";

            if (reason is not null)
            {
                errors.Add(new RowError(excelRow, name, code, reason));
                continue;
            }

            valid.Add(
                new Entry(
                    excelRow,
                    name,
                    code,
                    Email(code),
                    notificationEmail.Length == 0 ? null : notificationEmail
                )
            );
        }

        if (dataRowCount == 0)
            return Reject(errorCodePrefix, "EmptyFile", "ملف الإكسيل لا يحتوي على بيانات.");

        return new Outcome(null, valid, errors, dataRowCount);
    }

    /// <summary>The account email a student's code produces. Codes are typed freely, emails are not.</summary>
    public static string Email(string code) => $"{code}@{EmailDomain}".ToLowerInvariant();

    /// <summary>
    /// Whether a cell holds a real mailbox: one @, something on both sides of it and a dotted
    /// domain. Deliberately loose - a university may hand out any address it likes - but tight
    /// enough to catch the typo a class list is full of.
    /// </summary>
    public static bool IsValidAddress(string address)
    {
        var value = address.Trim();

        if (value.Length is 0 or > 256 || value.Any(char.IsWhiteSpace))
            return false;

        var at = value.IndexOf('@');
        if (at <= 0 || at != value.LastIndexOf('@') || at == value.Length - 1)
            return false;

        var domain = value[(at + 1)..];
        return domain.Contains('.') && !domain.StartsWith('.') && !domain.EndsWith('.');
    }

    private static Outcome Reject(string errorCodePrefix, string rule, string message) =>
        new(
            new ValidationError($"{errorCodePrefix}.{rule}", message),
            Array.Empty<Entry>(),
            Array.Empty<RowError>(),
            0
        );

    private static int FindColumn(IReadOnlyList<string> header, string[] aliases)
    {
        for (var i = 0; i < header.Count; i++)
        {
            if (aliases.Contains(Normalize(header[i])))
                return i;
        }
        return -1;
    }

    /// <summary>
    /// Case, spaces, underscores and the brackets a header is decorated with are how it is typed,
    /// not what it means — and both sides of the comparison have to be read the same way. The
    /// aliases used to be listed pre-collapsed ("universitycode") while the sheet's header was
    /// collapsed before comparing: the English pairs survived it, the multi-word Arabic ones never
    /// matched, so a sheet headed «الكود الجامعي» was refused with "missing columns".
    /// </summary>
    private static string[] Aliases(params string[] aliases) => aliases.Select(Normalize).ToArray();

    private static string Normalize(string value) =>
        string.Concat(value.Where(char.IsLetterOrDigit)).ToLowerInvariant();

    private static string Cell(IReadOnlyList<string> cells, int index) =>
        index < cells.Count ? cells[index].Trim() : string.Empty;
}
