using Application.Common.Students;
using Xunit;

namespace SectionHub.ApplicationTests.Students;

/// <summary>
/// The roster sheet is the one file two screens accept — the users list and a section's
/// enrolment — so its rules live in one place and are pinned here: a sheet one screen takes
/// must not be refused by the other, and the reasons a row is refused are what the uploader
/// reads back.
/// </summary>
public sealed class StudentRosterTests
{
    private const string Prefix = "Test.Import";

    [Theory]
    [InlineData("Name", "UniversityCode")]
    [InlineData("الاسم", "الكود الجامعي")]
    [InlineData("اسم الطالب", "كود الطالب")]
    [InlineData("student name", "student code")]
    [InlineData("STUDENT_NAME", "CODE")]
    [InlineData("  Name  ", "\tCode")]
    public void Headers_are_matched_by_alias_case_and_separators(
        string nameHeader,
        string codeHeader
    )
    {
        var outcome = StudentRoster.Parse(
            Sheet([nameHeader, codeHeader], ["منى", "20230001"]),
            Prefix
        );

        Assert.Null(outcome.Failure);
        var entry = Assert.Single(outcome.Valid);
        Assert.Equal("منى", entry.Name);
        Assert.Equal("20230001", entry.Code);
    }

    [Fact]
    public void A_sheet_without_the_name_column_is_rejected_whole()
    {
        var outcome = StudentRoster.Parse(Sheet(["Code"], ["20230001"]), Prefix);

        var failure = Assert.IsAssignableFrom<Domain.Common.ValidationError>(outcome.Failure);
        Assert.Equal("Test.Import.MissingColumns", failure.Code);
        Assert.Empty(outcome.Valid);
    }

    [Fact]
    public void An_empty_sheet_is_rejected_whole()
    {
        var outcome = StudentRoster.Parse(Sheet(), Prefix);

        var failure = Assert.IsAssignableFrom<Domain.Common.ValidationError>(outcome.Failure);
        Assert.Equal("Test.Import.EmptyFile", failure.Code);
    }

    [Fact]
    public void A_sheet_with_only_a_header_is_rejected_whole()
    {
        var outcome = StudentRoster.Parse(Sheet(["Name", "Code"]), Prefix);

        var failure = Assert.IsAssignableFrom<Domain.Common.ValidationError>(outcome.Failure);
        Assert.Equal("Test.Import.EmptyFile", failure.Code);
        Assert.Equal(0, outcome.DataRowCount);
    }

    [Fact]
    public void Blank_rows_are_layout_and_do_not_count_as_data()
    {
        var outcome = StudentRoster.Parse(
            Sheet(["Name", "Code"], ["", "  "], ["سارة", "20230002"], [""]),
            Prefix
        );

        Assert.Null(outcome.Failure);
        Assert.Equal(1, outcome.DataRowCount);
        Assert.Single(outcome.Valid);
    }

    [Fact]
    public void A_generated_email_is_the_code_lowercased_at_the_student_domain()
    {
        var outcome = StudentRoster.Parse(Sheet(["Name", "Code"], ["أحمد", "CS-2023A"]), Prefix);

        Assert.Null(outcome.Failure);
        var entry = Assert.Single(outcome.Valid);
        Assert.Equal($"cs-2023a@{StudentRoster.EmailDomain}", entry.Email);
    }

    [Theory]
    [InlineData("", "20230001", "الاسم مطلوب.")]
    [InlineData("  ", "20230001", "الاسم مطلوب.")]
    [InlineData("طالب", "", "الكود الجامعي مطلوب.")]
    [InlineData("طالب", " ", "الكود الجامعي مطلوب.")]
    public void A_missing_requirement_refuses_only_its_row(
        string name,
        string code,
        string expectedReason
    )
    {
        var outcome = StudentRoster.Parse(
            Sheet(["Name", "Code"], [name, code], ["سليم", "20230009"]),
            Prefix
        );

        Assert.Null(outcome.Failure);
        Assert.Single(outcome.Valid);
        var error = Assert.Single(outcome.Errors);
        Assert.Equal(expectedReason, error.Reason);
        Assert.Equal(2, error.Row);
    }

    [Fact]
    public void An_over_long_name_is_refused_with_its_own_reason()
    {
        var outcome = StudentRoster.Parse(
            Sheet(["Name", "Code"], [new string('ن', 257), "20230003"]),
            Prefix
        );

        var error = Assert.Single(outcome.Errors);
        Assert.Equal("الاسم أطول من الحد المسموح.", error.Reason);
        Assert.Empty(outcome.Valid);
    }

    [Fact]
    public void An_over_long_code_is_refused_with_its_own_reason()
    {
        var outcome = StudentRoster.Parse(
            Sheet(["Name", "Code"], ["طالب", new string('9', 51)]),
            Prefix
        );

        var error = Assert.Single(outcome.Errors);
        Assert.Equal("الكود الجامعي أطول من الحد المسموح.", error.Reason);
    }

    [Fact]
    public void A_code_repeated_in_the_sheet_is_refused_regardless_of_case()
    {
        var outcome = StudentRoster.Parse(
            Sheet(["Name", "Code"], ["الأول", "cs2023004"], ["الثاني", "CS2023004"]),
            Prefix
        );

        var error = Assert.Single(outcome.Errors);
        Assert.Equal(3, error.Row);
        Assert.Contains("CS2023004", error.Reason, StringComparison.Ordinal);
        Assert.Single(outcome.Valid);
    }

    [Fact]
    public void A_sheet_over_the_row_limit_is_rejected_whole()
    {
        var rows = new List<IReadOnlyList<string>> { new[] { "Name", "Code" } };
        for (var i = 0; i <= StudentRoster.MaxDataRows; i++)
            rows.Add(new[] { $"طالب {i}", $"2023{i:D5}" });

        var outcome = StudentRoster.Parse(rows, Prefix);

        var failure = Assert.IsAssignableFrom<Domain.Common.ValidationError>(outcome.Failure);
        Assert.Equal("Test.Import.TooManyRows", failure.Code);
        Assert.Contains(
            StudentRoster.MaxDataRows.ToString(),
            failure.Description!,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void Reported_rows_keep_their_excel_number_and_the_order_of_the_sheet()
    {
        var outcome = StudentRoster.Parse(
            Sheet(["Name", "Code"], ["سليم", "20230005"], ["", "20230006"], ["هدى", "20230007"]),
            Prefix
        );

        Assert.Null(outcome.Failure);
        Assert.Equal(3, outcome.DataRowCount);
        Assert.Equal(new[] { "20230005", "20230007" }, outcome.Valid.Select(x => x.Code));
        Assert.Equal(new[] { 2, 4 }, outcome.Valid.Select(x => x.Row));
        Assert.Equal(3, Assert.Single(outcome.Errors).Row);
    }

    [Theory]
    [InlineData("Email")]
    [InlineData("NotificationEmail")]
    // Exactly what the downloaded template prints.
    [InlineData("NotificationEmail (بريد التنبيهات)")]
    [InlineData("البريد الإلكتروني")]
    [InlineData("الايميل")]
    public void A_real_address_in_the_optional_email_column_travels_with_the_row(string header)
    {
        var outcome = StudentRoster.Parse(
            Sheet(["Name", "UniversityCode", header], ["منى", "20230001", "mona@example.com"]),
            Prefix
        );

        Assert.Null(outcome.Failure);
        var entry = Assert.Single(outcome.Valid);
        Assert.Equal("mona@example.com", entry.NotificationEmail);

        // The column names where a notice may go; it never becomes the login, which is still the
        // code at the placeholder domain.
        Assert.Equal($"20230001@{StudentRoster.EmailDomain}", entry.Email);
    }

    [Fact]
    public void A_sheet_without_the_email_column_leaves_every_row_without_an_address()
    {
        var outcome = StudentRoster.Parse(
            Sheet(["Name", "UniversityCode"], ["منى", "20230001"]),
            Prefix
        );

        Assert.Null(outcome.Failure);
        Assert.Null(Assert.Single(outcome.Valid).NotificationEmail);
    }

    [Fact]
    public void A_blank_email_cell_is_no_address_rather_than_an_error()
    {
        var outcome = StudentRoster.Parse(
            Sheet(["Name", "UniversityCode", "Email"], ["منى", "20230001", "  "]),
            Prefix
        );

        Assert.Null(outcome.Failure);
        Assert.Empty(outcome.Errors);
        Assert.Null(Assert.Single(outcome.Valid).NotificationEmail);
    }

    [Theory]
    [InlineData("mona.example.com")]
    [InlineData("mona@")]
    [InlineData("@example.com")]
    [InlineData("mona@@example.com")]
    [InlineData("mona@example")]
    [InlineData("mo na@example.com")]
    public void An_email_cell_that_is_not_an_address_refuses_only_its_row(string address)
    {
        var outcome = StudentRoster.Parse(
            Sheet(
                ["Name", "UniversityCode", "Email"],
                ["منى", "20230001", address],
                ["سليم", "20230002", "saleem@example.com"]
            ),
            Prefix
        );

        Assert.Null(outcome.Failure);
        Assert.Single(outcome.Valid);
        var error = Assert.Single(outcome.Errors);
        Assert.Equal("البريد الإلكتروني غير صحيح.", error.Reason);
        Assert.Equal(2, error.Row);
    }

    private static List<IReadOnlyList<string>> Sheet(params string[][] rows) =>
        rows.Select(row => (IReadOnlyList<string>)row).ToList();
}
