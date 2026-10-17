using Application.Database;
using Domain.Modules.Grading;
using Microsoft.EntityFrameworkCore;

namespace Database.Seeders;

/// <summary>
/// Demo gradebook for CS211 / Fall 2026: Quiz 1 + Lab Task 1 with grades for
/// enrolled students and a sample bonus. Idempotent: skips existing records.
/// </summary>
internal static class GradingSeedData
{
    public static async Task SeedAsync(
        IAppDbContext context,
        CancellationToken cancellationToken = default
    )
    {
        var offering = await context
            .CourseOfferings.Include(x => x.Course)
            .Include(x => x.Term)
                .ThenInclude(x => x.AcademicYear)
            .SingleOrDefaultAsync(
                x =>
                    x.Course.Code == AcademicSeedData.CourseCode1
                    && x.Term.TermType == Domain.Modules.Academic.TermType.Fall
                    && x.Term.AcademicYear.Name == AcademicSeedData.YearName,
                cancellationToken
            );
        if (offering is null)
            return;

        var week1 = await context.CurriculumWeeks.SingleOrDefaultAsync(
            x => x.CourseOfferingId == offering.Id && x.WeekNumber == 1,
            cancellationToken
        );
        var ta = await context.Users.SingleOrDefaultAsync(
            x => x.Email == "ta@sectionhub.local",
            cancellationToken
        );
        if (ta is null)
            return;

        var items = new[]
        {
            new
            {
                Title = "Quiz 1",
                Category = AssessmentCategory.Quiz,
                MaxScore = 10m,
                WeekId = (Guid?)week1?.Id,
            },
            new
            {
                Title = "Lab Task 1",
                Category = AssessmentCategory.LabTask,
                MaxScore = 5m,
                WeekId = (Guid?)week1?.Id,
            },
        };

        var created = new List<(Guid Id, decimal Max)>();
        foreach (var item in items)
        {
            var existing = await context.AssessmentItems.SingleOrDefaultAsync(
                x => x.CourseOfferingId == offering.Id && x.Title == item.Title,
                cancellationToken
            );
            if (existing is null)
            {
                existing = new AssessmentItem
                {
                    CourseOfferingId = offering.Id,
                    CurriculumWeekId = item.WeekId,
                    Title = item.Title,
                    Category = item.Category,
                    MaxScore = item.MaxScore,
                };
                await context.AssessmentItems.AddAsync(existing, cancellationToken);
                await context.SaveChangesAsync(cancellationToken);
            }

            created.Add((existing.Id, existing.MaxScore));
        }

        var studentIds = await context
            .SectionEnrollments.Include(x => x.Section)
            .Where(x => x.Section.CourseOfferingId == offering.Id)
            .Select(x => x.StudentId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var rnd = new Random(211);
        foreach (var studentId in studentIds)
        {
            foreach (var (itemId, max) in created)
            {
                var exists = await context.StudentGradeRecords.AnyAsync(
                    x => x.AssessmentItemId == itemId && x.StudentId == studentId,
                    cancellationToken
                );
                if (exists)
                    continue;

                // Half-step scores only (0.5 increments).
                var steps = (int)(max * 2);
                var score = Math.Round(rnd.Next(0, steps + 1) * 0.5m, 1);
                await context.StudentGradeRecords.AddAsync(
                    new StudentGradeRecord
                    {
                        AssessmentItemId = itemId,
                        StudentId = studentId,
                        Score = score,
                        Notes = null,
                        RecordedBy_TA_Id = ta.Id,
                    },
                    cancellationToken
                );
            }
        }

        await context.SaveChangesAsync(cancellationToken);

        // One sample bonus for the first student.
        var first = studentIds.FirstOrDefault();
        if (first != Guid.Empty)
        {
            var bonusExists = await context.StudentBonusRecords.AnyAsync(
                x => x.StudentId == first && x.CourseOfferingId == offering.Id,
                cancellationToken
            );
            if (!bonusExists)
            {
                await context.StudentBonusRecords.AddAsync(
                    new StudentBonusRecord
                    {
                        StudentId = first,
                        CourseOfferingId = offering.Id,
                        Points = 1,
                        Reason = "حل مسألة إضافية على البورد",
                        AwardedBy_TA_Id = ta.Id,
                    },
                    cancellationToken
                );
                await context.SaveChangesAsync(cancellationToken);
            }
        }
    }
}
