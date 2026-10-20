using Domain.Modules.Sections;
using Xunit;

namespace SectionHub.ApplicationTests.Sessions;

/// <summary>
/// A makeup exists because a meeting did not happen, so it stands in for one session and no
/// more. Keeping the graph one level deep means the timetable never has to explain a chain of
/// surrogates, and "which week is this making up?" always has one answer.
/// </summary>
public sealed class SessionMakeupTests
{
    [Fact]
    public void A_meeting_can_be_compensated()
    {
        var session = new ActualSectionSession { Status = SessionStatus.Cancelled };

        Assert.True(session.CanBeCompensated);
    }

    [Fact]
    public void A_makeup_cannot_be_compensated_again()
    {
        var makeup = new ActualSectionSession
        {
            Status = SessionStatus.Makeup,
            MakeupForSessionId = Guid.NewGuid(),
        };

        Assert.False(makeup.CanBeCompensated);
    }
}
