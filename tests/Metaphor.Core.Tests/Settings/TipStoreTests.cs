using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Tests.Settings;

/// <summary>The first-time tips' store (#1109): <c>"tipsHeard"</c> in the settings file, beside <c>welcomed</c>.</summary>
[Trait("Category", "Unit")]
public sealed class TipStoreTests
{
    private readonly RecordingAnnouncer said = new();
    private readonly List<string> logged = [];
    private string? file = """{ "welcomed": true } // mine""";

    private ModSettings Current => ModSettings.Parse(file, SampleSettings.Catalogue, logged.Add);

    private bool Set(IReadOnlyList<string> path, string value)
    {
        if (SettingsText.Set(file, path, value) is not { } after)
        {
            return false;
        }
        file = after;
        return true;
    }

    private TipStore Launch() => new(() => Current, Set);

    [Fact]
    public void ATipIsQueuedNeverInterruptingAndKeptBesideWhatThePlayerWrote()
    {
        Assert.True(Launch().Say("a", "Press F.", said));

        var line = Assert.Single(said.Said);
        Assert.False(line.Interrupt);
        Assert.True(Current.HasHeardTip("a"));
        Assert.Contains("// mine", file, StringComparison.Ordinal);
        Assert.True(Current.Welcomed);
    }

    [Fact]
    public void ATipIsSaidOnceAcrossLaunchesAndEachIdOnItsOwn()
    {
        Launch().Say("a", "One.", said);
        Launch().Say("a", "One.", said);
        Launch().Say("b", "Two.", said);

        Assert.Equal(["One.", "Two."], said.Said.Select(line => line.Text));
        Assert.Equal(["a", "b"], Current.HeardTips);
    }

    [Fact]
    public void AnEmptyTipSaysAndMarksNothing()
    {
        Assert.False(Launch().Say("a", " ", said));

        Assert.Empty(said.Said);
        Assert.False(Current.HasHeardTip("a"));
    }

    [Fact]
    public void AFailedWriteDoesNotRepeatTheTipInThisRunButSaysItNextLaunch()
    {
        var failing = new TipStore(() => Current, (_, _) => false);
        failing.Say("a", "One.", said);
        failing.Say("a", "One.", said);
        Launch().Say("a", "One.", said);

        Assert.Equal(2, said.Said.Count);
    }

    [Fact]
    public void ReplayForgetsEveryTipAndAFileThatIsNotAListCountsAsNone()
    {
        var tips = Launch();
        tips.Say("a", "One.", said);
        Assert.True(tips.Replay());
        tips.Say("a", "One.", said);

        Assert.Equal(2, said.Said.Count);

        file = """{ "tipsHeard": "yes" }""";
        Assert.Empty(Current.HeardTips);
        Assert.Contains(logged, line => line.Contains("tipsHeard", StringComparison.Ordinal));
    }
}
