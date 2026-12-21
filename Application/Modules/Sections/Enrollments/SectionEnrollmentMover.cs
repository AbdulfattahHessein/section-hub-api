using Application.Database;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Enrollments;

/// <summary>One student moving from one section to another within an offering.</summary>
public sealed record EnrollmentMove(Guid StudentId, Guid FromSectionId, Guid ToSectionId);

/// <summary>What the move attempt found.</summary>
public enum MoveOutcome
{
    Moved,
    StaleAssignment,
    AlreadyEnrolled,
}

/// <summary>
/// Moves students between sections in the caller's unit of work.
/// </summary>
/// <remarks>
/// The sections module owns the enrolment rows, so the exchange feature (which owns
/// the proposal and its approval) calls this instead of writing them itself - the
/// architecture test draws exactly that line. Nothing is saved here: the caller's
/// transaction commits the whole swap or none of it.
/// </remarks>
public static class SectionEnrollmentMover
{
    public static async Task<MoveOutcome> MoveAsync(
        this IAppDbContext context,
        IReadOnlyList<EnrollmentMove> moves,
        CancellationToken ct = default
    )
    {
        foreach (var move in moves)
        {
            if (
                !await context.SectionEnrollments.AnyAsync(
                    e => e.SectionId == move.FromSectionId && e.StudentId == move.StudentId,
                    ct
                )
            )
                return MoveOutcome.StaleAssignment;

            if (
                await context.SectionEnrollments.AnyAsync(
                    e => e.SectionId == move.ToSectionId && e.StudentId == move.StudentId,
                    ct
                )
            )
                return MoveOutcome.AlreadyEnrolled;
        }

        foreach (var move in moves)
        {
            var current = await context.SectionEnrollments.SingleAsync(
                e => e.SectionId == move.FromSectionId && e.StudentId == move.StudentId,
                ct
            );

            context.SectionEnrollments.Remove(current);
            context.SectionEnrollments.Add(
                new SectionEnrollment { SectionId = move.ToSectionId, StudentId = move.StudentId }
            );
        }

        return MoveOutcome.Moved;
    }
}
