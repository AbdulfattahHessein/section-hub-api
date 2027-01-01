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
        var content = excel.CreateWorkbook(
            "Students",
            ["Name", "UniversityCode", "Email"],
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
