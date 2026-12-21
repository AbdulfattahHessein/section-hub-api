using Domain.Modules.Swaps;
using Xunit;

namespace SectionHub.ApplicationTests.Swaps;

/// <summary>
/// The matcher is the risky part of the exchange feature: it decides who may swap
/// with whom, and a wrong cycle would move a student whose target section nobody
/// is leaving. These pin the shapes the business asked for - direct swaps, rings,
/// the length cap, FIFO between competing cycles - on a pure function.
/// </summary>
public sealed class SwapCycleFinderTests
{
    private static readonly DateTimeOffset Base = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private static SwapEdge Edge(Guid student, Guid from, Guid to, int minutes) =>
        new(Guid.NewGuid(), student, from, to, Base.AddMinutes(minutes));

    private static Guid Id() => Guid.NewGuid();

    [Fact]
    public void A_direct_swap_is_one_cycle_of_two()
    {
        var s1 = Id();
        var s2 = Id();
        var a = Id();
        var b = Id();

        var cycles = SwapCycleFinder.Find([Edge(a, s1, s2, 0), Edge(b, s2, s1, 1)], maxLength: 5);

        var cycle = Assert.Single(cycles);
        Assert.Equal(2, cycle.Count);
        Assert.Equal(
            new[] { a, b }.OrderBy(x => x),
            cycle.Select(e => e.StudentId).OrderBy(x => x)
        );
    }

    [Fact]
    public void A_three_student_ring_is_found()
    {
        var s1 = Id();
        var s2 = Id();
        var s3 = Id();

        var cycles = SwapCycleFinder.Find(
            [Edge(Id(), s1, s2, 0), Edge(Id(), s2, s3, 1), Edge(Id(), s3, s1, 2)],
            maxLength: 5
        );

        var cycle = Assert.Single(cycles);
        Assert.Equal(3, cycle.Count);
        Assert.All(cycle, e => Assert.Contains(e.ToSectionId, cycle.Select(x => x.FromSectionId)));
    }

    [Fact]
    public void A_longer_ring_is_found()
    {
        var sections = Enumerable.Range(0, 5).Select(_ => Id()).ToList();

        var edges = sections
            .Select((s, i) => Edge(Id(), s, sections[(i + 1) % sections.Count], i))
            .ToList();

        var cycles = SwapCycleFinder.Find(edges, maxLength: 5);

        Assert.Equal(5, Assert.Single(cycles).Count);
    }

    [Fact]
    public void A_ring_longer_than_the_cap_is_ignored()
    {
        var s1 = Id();
        var s2 = Id();
        var s3 = Id();

        var cycles = SwapCycleFinder.Find(
            [Edge(Id(), s1, s2, 0), Edge(Id(), s2, s3, 1), Edge(Id(), s3, s1, 2)],
            maxLength: 2
        );

        Assert.Empty(cycles);
    }

    [Fact]
    public void Two_disjoint_swaps_are_both_returned()
    {
        var (s1, s2, s3, s4) = (Id(), Id(), Id(), Id());

        var cycles = SwapCycleFinder.Find(
            [
                Edge(Id(), s1, s2, 0),
                Edge(Id(), s2, s1, 1),
                Edge(Id(), s3, s4, 2),
                Edge(Id(), s4, s3, 3),
            ],
            maxLength: 5
        );

        Assert.Equal(2, cycles.Count);
        Assert.All(cycles, c => Assert.Equal(2, c.Count));
    }

    [Fact]
    public void A_student_appears_in_at_most_one_returned_cycle()
    {
        var (s1, s2, s3) = (Id(), Id(), Id());
        var shared = Id();

        // shared can close a 2-cycle (with d) or take part in a 3-cycle (with b, c).
        var cycles = SwapCycleFinder.Find(
            [
                Edge(shared, s1, s2, 0),
                Edge(Id(), s2, s3, 1),
                Edge(Id(), s3, s1, 2),
                Edge(Id(), s2, s1, 3),
            ],
            maxLength: 5
        );

        var students = cycles.SelectMany(c => c.Select(e => e.StudentId)).ToList();
        Assert.Equal(students.Count, students.Distinct().Count());
    }

    [Fact]
    public void The_shortest_oldest_cycle_wins_when_cycles_overlap()
    {
        var (s1, s2, s3) = (Id(), Id(), Id());
        var (a, b, c, d) = (Id(), Id(), Id(), Id());

        // a can close a 2-cycle (with d) or take part in a 3-cycle (with b, c).
        // Both start at a's request, so the shorter one is taken and a appears once.
        var cycles = SwapCycleFinder.Find(
            [
                Edge(a, s1, s2, 0),
                Edge(b, s2, s3, 1),
                Edge(c, s3, s1, 2),
                Edge(d, s2, s1, 3),
            ],
            maxLength: 5
        );

        var only = Assert.Single(cycles);
        Assert.Equal(2, only.Count);
        Assert.Contains(only, e => e.StudentId == a);
        Assert.Contains(only, e => e.StudentId == d);
    }

    [Fact]
    public void An_older_ring_wins_even_when_a_newer_short_cycle_shares_a_student()
    {
        var (s1, s2, s3) = (Id(), Id(), Id());
        var (older, shared, newer, extra) = (Id(), Id(), Id(), Id());

        // older + shared + newer form a 3-ring anchored at t=0.
        // shared + extra form a 2-cycle anchored at t=4.
        // Both contain shared's request, so FIFO has to pick the older ring.
        var cycles = SwapCycleFinder.Find(
            [
                Edge(older, s3, s1, 0),
                Edge(shared, s1, s2, 4),
                Edge(newer, s2, s3, 5),
                Edge(extra, s2, s1, 6),
            ],
            maxLength: 5
        );

        var only = Assert.Single(cycles);
        Assert.Equal(3, only.Count);
        Assert.Contains(only, e => e.StudentId == older);
        Assert.DoesNotContain(only, e => e.StudentId == extra);
    }

    [Fact]
    public void A_request_to_the_current_section_is_ignored()
    {
        var s1 = Id();

        Assert.Empty(SwapCycleFinder.Find([Edge(Id(), s1, s1, 0)], maxLength: 5));
    }

    [Fact]
    public void A_lone_request_matches_nothing()
    {
        Assert.Empty(SwapCycleFinder.Find([Edge(Id(), Id(), Id(), 0)], maxLength: 5));
    }
}
