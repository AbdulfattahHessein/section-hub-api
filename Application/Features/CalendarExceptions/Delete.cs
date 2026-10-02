using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.CalendarExceptions;

public sealed class Delete(IAppDbContext context)
    : IResultRequestHandler<Delete.Command, BaseResponse>
{
    public sealed record Command(Guid Id) : IResultRequest<BaseResponse>;

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var exception = await context.AcademicCalendarExceptions.SingleOrDefaultAsync(
            x => x.Id == command.Id,
            ct
        );

        if (exception is null)
            return AcademicCalendarException.Errors.NotFound(command.Id);

        // ملاحظة: حذف الإجازة لا يعيد الجلسات الملغاة تلقائيا. أعد جدولتها يدويا عند الحاجة.
        context.AcademicCalendarExceptions.Remove(exception);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(exception.Id);
    }
}
