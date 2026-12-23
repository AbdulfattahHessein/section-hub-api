using Xunit;

namespace SectionHub.ArchitectureTests.Architecture;

/// <summary>
/// The Application layer does not couple through namespaces — every handler talks to the
/// shared <c>IAppDbContext</c>, so a namespace-level matrix reports perfect isolation and
/// hides everything. This is where the Application boundaries actually live, or fail to.
/// </summary>
/// <remarks>
/// Three rules are enforced:
/// <list type="number">
/// <item>
/// a module reads only the tables it declared here — a new edge is an intentional act, not
/// something that slips in with a feature;
/// </item>
/// <item>
/// a module writes only its own tables. Ownership of data is the boundary that matters in a
/// modular monolith; reads are cheap, writes are not;
/// </item>
/// <item>
/// shared helpers are measured like everything else. A read tucked into
/// <c>Application.Common</c> is still a cross-module read, so they declare it too — and
/// being query builders, they never write.
/// </item>
/// </list>
/// The full matrix, including per-table detail, is printed by <see cref="ModuleMapReport"/>.
/// </remarks>
public sealed class TableCouplingTests
{
    /// <summary>Modules that own an aggregate and its tables.</summary>
    private static readonly string[] DomainModules =
    [
        "Academic",
        "Attendance",
        "Curriculum",
        "Grading",
        "Identity",
        "Notifications",
        "Sections",
        "Swaps",
        "Venues",
    ];

    /// <summary>
    /// Projection modules: no aggregate, no tables, no writes. They exist to join several
    /// modules into one screen or one answer, so they read widely by design.
    /// </summary>
    private static readonly string[] ReadModules =
    [
        "Dashboard", // the landing page: today's sessions, attendance, the current week
        "Lookup", // reference data for dropdowns
        "Students", // the student profile screen
        "Timetable", // the weekly grid
    ];

    /// <summary>
    /// Shared helpers. They read across modules by design — walking an arbitrary row back to
    /// its academic year means looking at whichever table owns it — but they own no data and
    /// write nothing. They are listed here so that reaching across a module boundary from a
    /// helper is a declared act rather than a hiding place.
    /// </summary>
    private static readonly string[] SharedAreas =
    [
        "Common.Academic", // Application\Common\Academic — rows back to their academic year
        "Common.Attendance", // Application\Common\Attendance — the stored absence thresholds
        "Common.CQRS", // Application\Common\CQRS — the archived-year guard
        "Common.Venues", // Application\Common\Venues — venue clash queries
        "Database.Extensions", // Application\Database\Extensions — data scope and permissions
    ];

    /// <summary>
    /// The contract: an area — a module, or one of <see cref="SharedAreas"/> — and the
    /// modules whose tables it may read through <c>IAppDbContext</c>. Every edge is the
    /// status quo made explicit, with the reason it exists, so the next reader does not have
    /// to guess whether it is load-bearing.
    /// </summary>
    private static readonly Dictionary<string, string[]> AllowedReads = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        // A course offering points at an instructor, and a course cannot be removed while
        // sections still teach it.
        ["Academic"] = ["Academic", "Identity", "Sections"],

        // A record belongs to a session (Sections) and to the student who attended (Identity).
        ["Attendance"] = ["Attendance", "Identity", "Sections"],

        // A week belongs to a course offering, and who may write it is decided by the
        // sections that teach that offering (its lead or one of its TAs) - so the access
        // check reads Sections too. It writes nothing there.
        ["Curriculum"] = ["Academic", "Curriculum", "Sections"],

        // Read model: who attended what, in which week.
        ["Dashboard"] = ["Attendance", "Curriculum", "Sections"],

        // A grade is anchored to an enrolment (Sections), to the week its assessment item
        // belongs to (Curriculum), and to the offering it was taught in (Academic).
        ["Grading"] = ["Academic", "Curriculum", "Grading", "Identity", "Sections"],

        ["Identity"] = ["Identity"],

        // Reference data: dropdowns need the codes of every module that has one.
        ["Lookup"] = ["Academic", "Curriculum", "Identity", "Sections", "Venues"],

        // The in-system rows live here; emailing one means reading the recipient's address
        // (Identity) and their channel settings (this module).
        ["Notifications"] = ["Identity", "Notifications"],

        // Sections reads Attendance and Grading for one reason only: a session that already
        // carries evidence must be cancelled, not deleted. See Sessions\Delete.cs.
        ["Sections"] =
        [
            "Academic",
            "Attendance",
            "Curriculum",
            "Grading",
            "Identity",
            "Sections",
            "Venues",
        ],

        // Read model: one student's own record across modules.
        ["Students"] = ["Academic", "Attendance", "Grading", "Identity", "Sections"],

        // A swap names its student (Identity), the offering that bounds it (Academic) and
        // the two sections it moves between (Sections).
        ["Swaps"] = ["Academic", "Identity", "Sections"],

        // Read model: the weekly grid of sessions and their venues.
        ["Timetable"] = ["Identity", "Sections", "Venues"],

        // A venue clash can only be judged against the sections already booked into it.
        ["Venues"] = ["Sections", "Venues"],

        // ---- shared helpers: read across modules by design, write nothing ----

        // A year resolver is handed the id of some row and has to ask whichever table owns
        // it. Curriculum, Grading and Swaps are here because their rows can also be the target.
        ["Common.Academic"] = ["Academic", "Curriculum", "Grading", "Sections", "Swaps"],

        // The archived-year guard looks up the year the command targets.
        ["Common.CQRS"] = ["Academic"],

        // The absence thresholds are one row the attendance module owns.
        ["Common.Attendance"] = ["Attendance"],

        // Clash detection runs against the slots already booked into a section.
        ["Common.Venues"] = ["Sections"],

        // Data scope: which sections, staff and enrolments the current user may see, which
        // means reading their roles first. Offerings are here because the curriculum scope
        // walks a section or an enrolment back to the offering that owns the week.
        ["Database.Extensions"] = ["Academic", "Identity", "Sections"],
    };

    private static readonly IReadOnlyDictionary<string, SortedSet<TableAccess>> Reads =
        DbContextCoupling.Reads();

    private static readonly IReadOnlyDictionary<string, SortedSet<TableAccess>> Writes =
        DbContextCoupling.Writes();

    public static TheoryData<string, string> UndeclaredReads()
    {
        var data = new TheoryData<string, string>();

        foreach (var area in AllowedReads.Keys)
        foreach (var owner in AllowedReads.Keys)
            if (
                !owner.Equals(area, StringComparison.OrdinalIgnoreCase)
                && !AllowedReads[area].Contains(owner, StringComparer.OrdinalIgnoreCase)
            )
                data.Add(area, owner);

        return data;
    }

    [Fact]
    public void The_declared_areas_are_exactly_the_ones_that_exist()
    {
        Assert.Equal(
            AllowedReads.Keys.OrderBy(area => area, StringComparer.Ordinal),
            Reads.Keys.OrderBy(area => area, StringComparer.Ordinal)
        );

        Assert.Equal(
            AllowedReads.Keys.OrderBy(area => area, StringComparer.Ordinal),
            DomainModules
                .Concat(ReadModules)
                .Concat(SharedAreas)
                .OrderBy(area => area, StringComparer.Ordinal)
        );
    }

    [Theory]
    [MemberData(nameof(UndeclaredReads))]
    public void An_area_does_not_read_an_undeclared_table(string from, string owner)
    {
        var tables = Reads[from].Where(access => access.Owner == owner).ToList();

        Assert.True(
            tables.Count == 0,
            $"{from} reads {owner}'s tables: {string.Join(", ", tables)}.\n"
                + $"{from} declares: [{string.Join(", ", AllowedReads[from])}]"
                + "\nIf the read is legitimate, add it to AllowedReads in this test."
        );
    }

    /// <summary>
    /// The other half of the contract: it must not drift into fiction. A declared edge that
    /// nothing uses is a permission waiting to be abused, so it is removed promptly.
    /// </summary>
    [Fact]
    public void A_declared_read_is_actually_used()
    {
        var unused = new List<string>();

        foreach (var (module, allowed) in AllowedReads)
        foreach (var owner in allowed)
            if (
                !owner.Equals(module, StringComparison.OrdinalIgnoreCase)
                && !Owners(module, Reads).Contains(owner, StringComparer.OrdinalIgnoreCase)
            )
                unused.Add($"{module} -> {owner}");

        Assert.True(
            unused.Count == 0,
            "These reads are declared but never performed; tighten AllowedReads in this test:\n  "
                + string.Join("\n  ", unused)
        );
    }

    /// <summary>
    /// The boundary that actually matters. Reading another module's table is a detail;
    /// writing it means two modules own the same data.
    /// </summary>
    [Fact]
    public void A_module_writes_only_its_own_tables()
    {
        var violations = DomainModules
            .Concat(ReadModules)
            .SelectMany(module =>
                Writes[module]
                    .Where(access =>
                        !access.Owner.Equals(module, StringComparison.OrdinalIgnoreCase)
                    )
                    .Select(access => $"{module} writes {access}")
            )
            .ToList();

        Assert.True(
            violations.Count == 0,
            "A module is writing another module's data:\n  "
                + string.Join("\n  ", violations)
                + "\nMove the write into the owning module and call it from here."
        );
    }

    /// <summary>
    /// Shared helpers build queries; they own no rows. Handing one the pen would mean the
    /// write has no owner to change it.
    /// </summary>
    [Fact]
    public void A_shared_helper_writes_nothing()
    {
        var violations = SharedAreas
            .Where(area => Writes.TryGetValue(area, out var writes) && writes.Count > 0)
            .Select(area => $"{area} writes {string.Join(", ", Writes[area])}")
            .ToList();

        Assert.True(
            violations.Count == 0,
            "Shared helpers must not change data; the write belongs to the owning module:\n  "
                + string.Join("\n  ", violations)
        );
    }

    [Fact]
    public void A_read_model_writes_nothing()
    {
        var violations = ReadModules
            .Where(module => Writes[module].Count > 0)
            .Select(module => $"{module} writes {string.Join(", ", Writes[module])}")
            .ToList();

        Assert.True(
            violations.Count == 0,
            "These modules are projections; they must not own or change data:\n  "
                + string.Join("\n  ", violations)
        );
    }

    /// <summary>
    /// Every table in the context belongs to a module we have classified, so no data can
    /// appear unowned.
    /// </summary>
    [Fact]
    public void Every_table_belongs_to_a_declared_module()
    {
        var orphans = DbContextCoupling
            .Owners()
            .Where(pair => !AllowedReads.ContainsKey(pair.Value))
            .Select(pair => $"{pair.Key} -> {pair.Value}")
            .ToList();

        Assert.True(
            orphans.Count == 0,
            "These DbSets belong to no declared module:\n  "
                + string.Join("\n  ", orphans)
                + "\nGive each one an owning module."
        );
    }

    /// <summary>
    /// Tables the persistence layer owns — the outbox, today — are reached through a port
    /// (<c>IOutboxWriter</c>, in Application), never directly. A module that writes its own
    /// rows and an infrastructure queue's rows has two reasons to change.
    /// </summary>
    [Fact]
    public void No_module_touches_an_infrastructure_table()
    {
        var violations = Reads
            .SelectMany(pair => pair.Value.Select(access => (Module: pair.Key, Access: access)))
            .Concat(
                Writes.SelectMany(pair =>
                    pair.Value.Select(access => (Module: pair.Key, Access: access))
                )
            )
            .Where(item => item.Access.Owner == DbContextCoupling.Infrastructure)
            .Select(item => $"{item.Module} touches {item.Access}")
            .ToList();

        Assert.True(
            violations.Count == 0,
            "Application modules are reaching past the persistence layer:\n  "
                + string.Join("\n  ", violations)
                + "\nGo through a port instead."
        );
    }

    [Fact]
    public void The_instrument_actually_sees_table_accesses()
    {
        // A canary for the extractor itself. It read nothing until we learned that async
        // handler bodies live in nested types with an empty namespace — if this ever drops
        // to near zero again, the boundary assertions above have become vacuous.
        Assert.True(
            Reads.Values.Sum(accesses => accesses.Count) > 50,
            $"Only {Reads.Values.Sum(a => a.Count)} table accesses found; the reader is broken."
        );

        // The write detector has no such safety net, so prove it fires: every domain module
        // owns tables and therefore writes, and no projection module does.
        Assert.All(
            DomainModules,
            module =>
                Assert.True(
                    Writes[module].Count > 0,
                    $"No writes detected for {module}; the write detector is broken."
                )
        );
    }

    private static HashSet<string> Owners(
        string area,
        IReadOnlyDictionary<string, SortedSet<TableAccess>> matrix
    ) => matrix.TryGetValue(area, out var accesses) ? [.. accesses.Select(a => a.Owner)] : [];
}
