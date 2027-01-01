using Application.Database;
using Domain.Modules.Academic;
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

    /// <summary>
    /// Every week of every course, written the way the course would actually run: a topic per
    /// week from that course's own outline, a short brief, and the slides for the lecture. The
    /// demo data is meant to look like a term in progress, not like a placeholder.
    /// Idempotent: a week that already has content is left exactly as it is.
    /// </summary>
    private static readonly Dictionary<string, string[]> Outlines = new()
    {
        ["CS101"] =
        [
            "مقدمة في الحاسب ومكوناته",
            "الجداول في Excel",
            "الصيغ والدوال الأساسية",
            "الرسوم البيانية وقراءة النتائج",
            "أنظمة العد والتحويل بينها",
            "المنطق الرقمي والبوابات",
            "مقدمة في البرمجة بالمخططات",
            "المتغيرات والشروط",
            "التكرار والحلقات",
            "المصفوفات والقوائم",
            "أساسيات الشبكات والإنترنت",
            "أمن المعلومات للمستخدم",
            "مشروع صغير ومراجعة نهائية",
        ],
        ["CS211"] =
        [
            "مراجعة البرمجة والكائنات",
            "تحليل التعقيد الزمني",
            "المصفوفات والقوائم المترابطة",
            "المكدس والطابور",
            "القوائم المرتبطة المزدوجة",
            "الشجرة الثنائية والاجتياز",
            "شجرة البحث الثنائية",
            "الأشجار المتوازنة",
            "خرائط التجزئة",
            "الأولوية والأكوام",
            "الترتيب: الخوارزميات الأساسية",
            "البحث والمقارنة بين الخوارزميات",
            "مشروع تطبيقي ومراجعة",
        ],
        ["CS251"] =
        [
            "مقدمة في قواعد البيانات",
            "نماذج البيانات ومخطط ER",
            "التحويل إلى الجداول",
            "SQL: الاستعلامات الأساسية",
            "SQL: الربط بين الجداول",
            "الدوال التجميعية والتجميع",
            "الاستعلامات الفرعية",
            "التطبيع حتى الصورة الثالثة",
            "الفهارس وتحسين الأداء",
            "المعاملات والتحكم في التزامن",
            "الأمان والصلاحيات",
            "الاتصال بقاعدة البيانات من التطبيق",
            "مشروع قاعدة بيانات ومراجعة",
        ],
        ["CS301"] =
        [
            "مقدمة في تحليل الخوارزميات",
            "الرموز المقاربة O و Θ",
            "فرّق تسُد",
            "الترتيب بالدمج والترتيب السريع",
            "البرمجة الديناميكية",
            "الطمع والاختيار الأمثل",
            "الرسوم البيانية: التمثيل والاجتياز",
            "أقصر المسارات",
            "الشجرة الممتدة الصغرى",
            "تدفق الشبكات",
            "المسائل الصعبة NP",
            "الخوارزميات التقريبية",
            "مراجعة وحل مسائل",
        ],
        ["CS351"] =
        [
            "مقدمة في أنظمة التشغيل",
            "بنية نظام التشغيل والنواة",
            "إدارة العمليات",
            "التزامن والأقفال",
            "الجدولة في أنظمة التشغيل",
            "الجمود Deadlock",
            "إدارة الذاكرة",
            "الذاكرة الافتراضية",
            "نظام الملفات",
            "إدارة الأقراص والـ I/O",
            "الحماية والصلاحيات",
            "الأنظمة الموزعة والمقارنة",
            "مراجعة ومشروع",
        ],
        ["CS401"] =
        [
            "مقدمة في شبكات الحاسب",
            "نموذج الطبقات TCP/IP",
            "الطبقة الفيزيائية والوسط الناقل",
            "معمل الشبكات: إعداد الراوتر",
            "العنونة IP وتقسيم الشبكات",
            "بروتوكولات التوجيه",
            "طبقة النقل: TCP و UDP",
            "التحكم في الازدحام",
            "DNS وخدمات التطبيقات",
            "HTTP والبريد",
            "الشبكات اللاسلكية",
            "الأمن في الشبكات",
            "معمل ختامي ومراجعة",
        ],
    };

    private static readonly string[] GenericOutline =
    [
        "مقدمة وتوصيف المقرر",
        "المفاهيم الأساسية",
        "الأدوات والبيئة العملية",
        "تطبيق عملي أول",
        "الموضوع الثاني",
        "التطبيق عليه",
        "الموضوع الثالث",
        "التطبيق عليه",
        "الموضوع الرابع",
        "المراجعة النصفية",
        "الموضوع الخامس",
        "مشروع صغير",
        "عرض المشاريع والمراجعة النهائية",
    ];

    private static readonly string[] Practice =
    [
        "جهّزوا الأسئلة قبل المحاضرة، والتمرين في آخر المحاضرة بيتصحح في المعمل.",
        "المحاضرة نظرية، ووراها معمل تطبيقي على نفس الموضوع.",
        "ركّزوا على الأمثلة اللي في السلايدات؛ في معمل الأسبوع ده هنحل زيها خطوة بخطوة.",
        "الموضوع ده بيتبني على اللي قبله، فراجعوا سلايدات الأسبوع اللي فات قبل المحاضرة.",
    ];

    private static async Task SeedEveryWeekAsync(
        IAppDbContext context,
        CancellationToken cancellationToken
    )
    {
        var offerings = await context
            .CourseOfferings.AsNoTracking()
            .Include(x => x.Course)
            .Include(x => x.Term)
            .ToListAsync(cancellationToken);
        if (offerings.Count == 0)
            return;

        var termIds = offerings.Select(x => x.TermId).Distinct().ToList();
        var types = await context
            .TermWeeks.AsNoTracking()
            .Where(x => termIds.Contains(x.TermId))
            .ToListAsync(cancellationToken);

        var existing = await context
            .CurriculumWeeks.AsNoTracking()
            .Select(x => new { x.CourseOfferingId, x.WeekNumber })
            .ToListAsync(cancellationToken);
        var taken = existing
            .Select(x => (x.CourseOfferingId, x.WeekNumber))
            .ToHashSet();

        // Weeks that were written in English by the earlier demo seed read as leftovers next to
        // the Arabic outline, so the same week gets the course's own topic instead.
        var existingWeeks = await context
            .CurriculumWeeks
            .Where(x => x.IsPublished)
            .ToListAsync(cancellationToken);
        var repaired = 0;
        foreach (var week in existingWeeks)
        {
            var offering = offerings.FirstOrDefault(x => x.Id == week.CourseOfferingId);
            if (offering is null || !Outlines.TryGetValue(offering.Course.Code, out var own))
                continue;
            if (week.Title.Any(c => c >= 0x0600 && c <= 0x06FF))
                continue;
            var topic = own[(week.WeekNumber - 1) % own.Length];
            week.Title = topic;
            week.Objectives =
                $"محاضرة الأسبوع {week.WeekNumber}: {topic}. "
                + Practice[(week.WeekNumber - 1) % Practice.Length];
            repaired++;
        }
        if (repaired > 0)
            await context.SaveChangesAsync(cancellationToken);

        var created = new List<CurriculumWeek>();
        foreach (var offering in offerings)
        {
            var weeks = Application.Modules.Academic.TermWeeks.TermCalendar.Weeks(
                offering.Term.StartDate,
                offering.Term.EndDate
            );
            var outline = Outlines.TryGetValue(offering.Course.Code, out var own)
                ? own
                : GenericOutline;
            var overrides = types
                .Where(x => x.TermId == offering.TermId)
                .ToDictionary(x => x.WeekNumber, x => x.Type);

            foreach (var week in weeks)
            {
                // A holiday or exam week keeps its number; it just does not hold a lecture.
                if (overrides.TryGetValue(week.Number, out var type) && !type.IsTeaching())
                    continue;
                if (taken.Contains((offering.Id, week.Number)))
                    continue;

                var topic = outline[(week.Number - 1) % outline.Length];
                created.Add(
                    new CurriculumWeek
                    {
                        CourseOfferingId = offering.Id,
                        WeekNumber = week.Number,
                        Title = topic,
                        Objectives =
                            $"محاضرة الأسبوع {week.Number}: {topic}. "
                            + Practice[(week.Number - 1) % Practice.Length],
                        IsPublished = true,
                    }
                );
            }
        }

        if (created.Count == 0)
            return;

        await context.CurriculumWeeks.AddRangeAsync(created, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        var resources = new List<CurriculumResource>();
        foreach (var week in created)
        {
            var code = offerings.First(x => x.Id == week.CourseOfferingId).Course.Code;
            resources.Add(
                new CurriculumResource
                {
                    CurriculumWeekId = week.Id,
                    Title = $"سلايدات الأسبوع {week.WeekNumber}",
                    ResourceType = ResourceType.Pdf,
                    Url = $"https://example.com/{code.ToLowerInvariant()}/w{week.WeekNumber}-slides.pdf",
                    IsPublic = true,
                }
            );
            if (week.WeekNumber % 3 == 0)
            {
                resources.Add(
                    new CurriculumResource
                    {
                        CurriculumWeekId = week.Id,
                        Title = $"تمرين الأسبوع {week.WeekNumber}",
                        ResourceType = ResourceType.Link,
                        Url = $"https://example.com/{code.ToLowerInvariant()}/w{week.WeekNumber}-practice",
                        IsPublic = true,
                    }
                );
            }
        }
        await context.CurriculumResources.AddRangeAsync(resources, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    public static async Task SeedAsync(
        IAppDbContext context,
        CancellationToken cancellationToken = default
    )
    {
        await SeedExamplesAsync(context, cancellationToken);
        await SeedEveryWeekAsync(context, cancellationToken);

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

            // The demo seed fills empty weeks and never augments one that already has material.
            // Matching on title or URL is not enough: once a week's real material replaced the
            // placeholders, a restart used to re-add the whole demo set beside it.
            if (await context.CurriculumResources.AnyAsync(x => x.CurriculumWeekId == week.Id, cancellationToken))
                continue;

            foreach (var (title, type, url, isPublic) in w.Resources)
            {
                // Title alone is not enough: the same file used to arrive twice with two
                // different titles (the English "Slides - Week 2" and the Arabic slides row), and
                // the week ended up listing one PDF twice. URL is the identity of a resource.
                var exists = await context.CurriculumResources.AnyAsync(
                    x =>
                        x.CurriculumWeekId == week.Id
                        && (x.Title == title || x.Url == url),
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
