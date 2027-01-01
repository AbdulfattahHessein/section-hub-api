using Application.Common;
using Application.Common.CQRS;
using Application.Services.Reports;
using Domain.Common;

namespace Application.Modules.Identity.Users;

public sealed class ImportTemplate(IExcelService excel)
    : IResultRequestHandler<ImportTemplate.Query, FileDownloadResult>
{
    public sealed record Query() : IResultRequest<FileDownloadResult>;

    public Task<Result<FileDownloadResult>> Handle(Query query, CancellationToken ct = default)
    {
        // The third column is the mailbox notices are copied to, never the sign-in address: a
        // student signs in with the code at the placeholder domain whatever the sheet says. The
        // header says so in both languages, because "Email" in a users screen reads as the login.
        var content = excel.CreateWorkbook(
            "Students",
            ["Name", "UniversityCode", "NotificationEmail (بريد التنبيهات)"],
            [
                ["أحمد محمود", "20260001", ""],
                ["منى خالد", "20260002", ""],
            ]
        );

        return Task.FromResult<Result<FileDownloadResult>>(
            new FileDownloadResult(
                "students-import-template.xlsx",
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                content
            )
        );
    }
}
