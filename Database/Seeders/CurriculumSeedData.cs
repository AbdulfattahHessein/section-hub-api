using Application.Database;
using Domain.Modules.Curriculum;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Database.Seeders;

/// <summary>
/// Demo curriculum for CS211 / Fall 2026: weeks 1-3 (published) with resources
/// and a section notice. Idempotent: skips whatever already exists.
/// </summary>
internal static class CurriculumSeedData
{
    /// <summary>
    /// Two or three weeks written the way a TA actually writes them, on the courses that exist,
    /// so the weekly content is visible without anyone typing anything. Idempotent: a week that
    /// already has content is left alone.
    /// </summary>
    private static readonly (string Code, int Week, string Title, string Body, string LinkTitle, string Url)[] Examples =
    [
        (
            "CS351",
            5,
            "الجدولة في أنظمة التشغيل",
            "النهارده هنقارن بين خوارزميات الجدولة: FCFS و Round Robin و Priority. "
                + "ركّزوا على حساب متوسط زمن الانتظار لكل خوارزمية، وهنشوف الفرق بينها على نفس مجموعة العمليات في المعمل.",
            "سلايدات المحاضرة",
            "https://example.com/cs351/w5-scheduling.pdf"
        ),
        (
            "CS401",
            4,
            "معمل الشبكات: إعداد الراوتر",
            "المعمل ده عملي بالكامل: هنوصل الشبكة ونظبط عنوان IP لكل جهاز، وبعدها نتأكد إن الأجهزة شايفة بعض "
                + "بأمر ping. جهّزوا الكابل واللابتوب قبل المعمل.",
            "خطوات المعمل",
            "https://example.com/cs401/lab4-router.pdf"
        ),
        (
            "CS101",
            2,
            "الجداول في Excel",
            "أول أسبوع عملي في Excel: إدخال البيانات في جدول، ثم استخدام SUM و AVERAGE و IF. "
                + "التمرين في آخر المحاضرة بيتصحح في المعمل.",
            "ملف التمرين",
            "https://example.com/cs101/w2-excel.xlsx"
        ),
    ];

    private static async Task SeedExamplesAsync(
        IAppDbContext context,
        CancellationToken cancellationToken
    )
    {
        foreach (var example in Examples)
        {
            var offering = await context
                .CourseOfferings.Include(x => x.Course)
                .Include(x => x.Term)
                    .ThenInclude(x => x.AcademicYear)
                .Where(x =>
                    x.Course.Code == example.Code
                    && x.Term.AcademicYear.Name == AcademicSeedData.YearName
                )
                .OrderBy(x => x.Term.TermType)
                .FirstOrDefaultAsync(cancellationToken);
            if (offering is null)
                continue;

            var exists = await context.CurriculumWeeks.AnyAsync(
                x => x.CourseOfferingId == offering.Id && x.WeekNumber == example.Week,
                cancellationToken
            );
            if (exists)
                continue;

            var week = new CurriculumWeek
            {
                CourseOfferingId = offering.Id,
                WeekNumber = example.Week,
                Title = example.Title,
                Objectives = example.Body,
                IsPublished = true,
            };
            await context.CurriculumWeeks.AddAsync(week, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            await context.CurriculumResources.AddAsync(
                new CurriculumResource
                {
                    CurriculumWeekId = week.Id,
                    Title = example.LinkTitle,
                    ResourceType = ResourceType.Pdf,
                    Url = example.Url,
                    IsPublic = true,
                },
                cancellationToken
            );
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public static async Task SeedAsync(
        IAppDbContext context,
        CancellationToken cancellationToken = default
    )
    {
        await SeedExamplesAsync(context, cancellationToken);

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

        var weeks = new[]
        {
            new
            {
                Number = 1,
                Title = "Arrays & Complexity Analysis",
                Objectives = "مراجعة المصفوفات وتحليل التعقيد Big-O",
                Resources = new (string Title, ResourceType Type, string Url, bool IsPublic)[]
                {
                    (
                        "Slides - Week 1",
                        ResourceType.Slides,
                        "https://example.com/cs211/w1-slides.pdf",
                        true
                    ),
                    ("Lab Sheet 1", ResourceType.Pdf, "https://example.com/cs211/lab1.pdf", true),
                    (
                        "Model Solution - Lab 1",
                        ResourceType.Pdf,
                        "https://example.com/cs211/lab1-solution.pdf",
                        false
                    ),
                },
            },
            new
            {
                Number = 2,
                Title = "Linked Lists",
                Objectives = "القوائم المرتبطة: تنفيذ وعمليات أساسية",
                Resources = new (string Title, ResourceType Type, string Url, bool IsPublic)[]
                {
                    (
                        "Slides - Week 2",
                        ResourceType.Slides,
                        "https://example.com/cs211/w2-slides.pdf",
                        true
                    ),
                    (
                        "Starter Code Repo",
                        ResourceType.Link,
                        "https://example.com/cs211/w2-starter",
                        true
                    ),
                },
            },
            new
            {
                Number = 3,
                Title = "Stacks & Queues",
                Objectives = "المكدس والطابور وتطبيقات عملية",
                Resources = new (string Title, ResourceType Type, string Url, bool IsPublic)[]
                {
                    (
                        "Slides - Week 3",
                        ResourceType.Slides,
                        "https://example.com/cs211/w3-slides.pdf",
                        true
                    ),
                    (
                        "Lecture Video",
                        ResourceType.Video,
                        "https://example.com/cs211/w3-video",
                        true
                    ),
                },
            },
        };

        CurriculumWeek? week1 = null;
        foreach (var w in weeks)
        {
            var week = await context.CurriculumWeeks.SingleOrDefaultAsync(
                x => x.CourseOfferingId == offering.Id && x.WeekNumber == w.Number,
                cancellationToken
            );
            if (week is null)
            {
                week = new CurriculumWeek
                {
                    CourseOfferingId = offering.Id,
                    WeekNumber = w.Number,
                    Title = w.Title,
                    Objectives = w.Objectives,
                    IsPublished = true,
                };
                await context.CurriculumWeeks.AddAsync(week, cancellationToken);
                await context.SaveChangesAsync(cancellationToken);
            }

            if (w.Number == 1)
                week1 = week;

            foreach (var (title, type, url, isPublic) in w.Resources)
            {
                var exists = await context.CurriculumResources.AnyAsync(
                    x => x.CurriculumWeekId == week.Id && x.Title == title,
                    cancellationToken
                );
                if (exists)
                    continue;

                await context.CurriculumResources.AddAsync(
                    new CurriculumResource
                    {
                        CurriculumWeekId = week.Id,
                        Title = title,
                        ResourceType = type,
                        Url = url,
                        IsPublic = isPublic,
                    },
                    cancellationToken
                );
            }
        }

        await context.SaveChangesAsync(cancellationToken);

        // A notice from the S1 TA on week 1.
        if (week1 is not null)
        {
            var section = await context.Sections.SingleOrDefaultAsync(
                x => x.CourseOfferingId == offering.Id && x.SectionNumber == "S1",
                cancellationToken
            );
            var ta = await context.Users.SingleOrDefaultAsync(
                x => x.Email == "ta@sectionhub.local",
                cancellationToken
            );
            if (section is not null && ta is not null)
            {
                var noticeExists = await context.SectionNotices.AnyAsync(
                    x => x.SectionId == section.Id && x.CurriculumWeekId == week1.Id,
                    cancellationToken
                );
                if (!noticeExists)
                {
                    await context.SectionNotices.AddAsync(
                        new SectionNotice
                        {
                            SectionId = section.Id,
                            CurriculumWeekId = week1.Id,
                            TA_Id = ta.Id,
                            Content = "يا شباب جهزوا بيئة العمل (JDK + VS Code) قبل السكشن.",
                        },
                        cancellationToken
                    );
                    await context.SaveChangesAsync(cancellationToken);
                }
            }
        }
    }
}
