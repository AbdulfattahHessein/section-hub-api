using Application.Common.Deployment;
using Xunit;

namespace SectionHub.ApplicationTests.Deployment;

/// <summary>
/// One file on the host used to be enough to delete every table and reseed the demo on top, in
/// production as anywhere else. The decision is now three facts that all have to agree, and the
/// tests state which one wins when they do not.
/// </summary>
public sealed class DemoResetDecisionTests
{
    [Fact]
    public void A_production_deployment_refuses_the_flag_whatever_the_setting_says()
    {
        var decision = DemoResetDecision.Decide(
            allowSetting: true,
            flagPresent: true,
            isProduction: true
        );

        Assert.False(decision.Allowed);
        Assert.Equal(DemoResetDecision.ProductionReason, decision.Reason);
        // The request was made and not carried out, so the log has to say so.
        Assert.True(decision.ShouldWarn);
    }

    [Fact]
    public void A_flag_with_the_setting_off_deletes_nothing()
    {
        var decision = DemoResetDecision.Decide(
            allowSetting: false,
            flagPresent: true,
            isProduction: false
        );

        Assert.False(decision.Allowed);
        Assert.Equal(DemoResetDecision.DisabledReason, decision.Reason);
        Assert.True(decision.ShouldWarn);
    }

    [Fact]
    public void A_flag_with_the_setting_on_runs_outside_production()
    {
        var decision = DemoResetDecision.Decide(
            allowSetting: true,
            flagPresent: true,
            isProduction: false
        );

        Assert.True(decision.Allowed);
        Assert.False(decision.ShouldWarn);
    }

    [Fact]
    public void A_start_with_no_flag_is_the_normal_case_and_says_nothing()
    {
        var withSetting = DemoResetDecision.Decide(
            allowSetting: true,
            flagPresent: false,
            isProduction: false
        );
        var withoutSetting = DemoResetDecision.Decide(
            allowSetting: false,
            flagPresent: false,
            isProduction: false
        );

        Assert.False(withSetting.Allowed);
        Assert.False(withoutSetting.Allowed);
        Assert.False(withSetting.ShouldWarn);
        Assert.False(withoutSetting.ShouldWarn);
    }

    [Fact]
    public void The_setting_is_read_from_a_named_key()
    {
        // The Database project reads configuration directly, so the key has one owner.
        Assert.Equal("Settings:AllowDemoReset", DemoResetDecision.AllowSettingKey);
    }
}
