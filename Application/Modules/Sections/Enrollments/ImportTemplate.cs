using Application.Common;
using Application.Common.CQRS;
using Application.Services.Reports;
using Domain.Common;

namespace Application.Modules.Sections.Enrollments;

public sealed class ImportTemplate(IExcelService excel)
    : IResultRequestHandler<ImportTemplate.Query, FileDownloadResult>
{
    public sealed record Query() : IResultRequest<FileDownloadResult>;

    public Task<Result<FileDownloadResult>> Handle(Query query, CancellationToken ct = default)
    {
        // Same column, same meaning as the users import: the mailbox notices are copied to, never
        // the sign-in address, which is always the code at the placeholder domain.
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
                "section-enrollments-template.xlsx",
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                content
            )
        );
    }
}
