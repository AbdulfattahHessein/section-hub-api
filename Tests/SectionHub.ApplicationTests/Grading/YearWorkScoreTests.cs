using Application.Common.Grading;
using Xunit;

namespace SectionHub.ApplicationTests.Grading;

/// <summary>
/// The year-work rule the gradebook, the transcript and the student profile all read: bonus
/// points are added, then the total is capped at the offering maximum. Three views sharing one
/// rule can only stay in agreement if the rule itself is pinned.
/// </summary>
public sealed class YearWorkScoreTests
{
    [Fact]
    public void The_raw_total_adds_the_bonus_to_the_earned_grade()
    {
        var score = new YearWorkScore(Earned: 19, Bonus: 3, Max: 20);

        Assert.Equal(22, score.Raw);
        Assert.Equal(20, score.Capped);
        Assert.True(score.IsCapped);
    }

    [Fact]
    public void A_total_under_the_maximum_is_left_alone()
    {
        var score = new YearWorkScore(Earned: 12.5m, Bonus: 2, Max: 20);

        Assert.Equal(14.5m, score.Raw);
        Assert.Equal(14.5m, score.Capped);
        Assert.False(score.IsCapped);
    }

    [Fact]
    public void A_total_exactly_at_the_maximum_is_not_capped()
    {
        var score = new YearWorkScore(Earned: 20, Bonus: 0, Max: 20);

        Assert.Equal(20, score.Capped);
        Assert.False(score.IsCapped);
    }
}
