using System.Text.Json;
using Metaphor.Features.Field;

namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The virtual walk's players, transcript and summary (#1871): the follow-the-mod player, who hears only the
/// mod, reaches each test map's target; with the guidance broken it fails and the summary says why; the scripted route
/// reaches every target over the ground. These are the golden walks the full check runs.</summary>
[Trait("Category", "Unit")]
public sealed class FieldWalkPlayerTests
{
    [Theory]
    [InlineData("tower")]
    [InlineData("square")]
    [InlineData("bend")]
    public void FollowingOnlyTheModReachesTheRowsTarget(string map)
    {
        var report = FieldWalks.Run(map, new FollowTheModPlayer());

        Assert.True(report.Summary.Reached, report.Summary.ToText());
        Assert.Null(report.Summary.Why);
        Assert.Equal(0, report.Summary.Bumps);
    }

    [Fact]
    public void TheBendsBeepTurnsAtItsRoutePoint()
    {
        var report = FieldWalks.Run("bend", new FollowTheModPlayer());

        Assert.Equal(1, report.Summary.RoutePoints);
        Assert.Equal(1, report.Summary.ObjectivePresses);
    }

    [Fact]
    public void WithItsGuidanceBrokenThePlayerFailsAndTheSummarySaysWhy()
    {
        var report = FieldWalks.Run("bend-broken", new FollowTheModPlayer(), budgetMilliseconds: 20_000);

        var summary = report.Summary;
        Assert.False(summary.Reached);
        Assert.Equal(20_000, summary.Milliseconds);
        Assert.InRange(summary.Bumps, 5, int.MaxValue);
        Assert.InRange(summary.DeadEnds, 1, int.MaxValue);
        Assert.StartsWith("the 20 s budget ran out; the guidance led into walls: ", summary.Why);
        // It never got past the hall's west wall, at x 100.
        Assert.InRange(summary.X, -100, 100);
    }

    [Theory]
    [InlineData("tower")]
    [InlineData("square")]
    [InlineData("bend")]
    [InlineData("bend-broken")]
    public void TheShortestRouteReachesEveryTarget(string map)
    {
        var report = FieldWalks.Run(map, new ScriptedRoutePlayer());

        Assert.True(report.Summary.Reached, report.Summary.ToText());
    }

    [Fact]
    public void WithNoObjectiveThePlayerGivesUpOnTheModsAnswer()
    {
        // The corridor has no objective table: the mod says so, twice, and the player stops.
        using var field = VirtualField.Start(TestMaps.Corridor);
        var session = new WalkSession(field, 20_000);

        new FollowTheModPlayer().Play(session);

        var summary = WalkSummary.Of("corridor", "follow-the-mod", session);
        Assert.False(summary.Reached);
        Assert.Equal(2, summary.ObjectivePresses);
        Assert.Equal($"the player gave up: the mod gave no guidance: \"{ObjectiveGuide.NoObjectiveText}\"", summary.Why);
    }

    [Fact]
    public void TheSummaryCountsEachNoMarkerAnswer()
    {
        // With no goal the walk runs on past the lookout, where the next row has no marker.
        using var field = VirtualField.Start(TestMaps.Tower with { Goal = null });
        var session = new WalkSession(field, 20_000);
        session.Press(FieldBindings.Default.ObjectiveKey);
        session.Hold(4000, WalkKeys.W);

        session.Press(FieldBindings.Default.ObjectiveKey);
        session.Press(FieldBindings.Default.ObjectiveKey);

        var summary = WalkSummary.Of("tower", "by hand", session);
        Assert.Equal(2, summary.NoMarker);
        Assert.Equal(3, summary.ObjectivePresses);
    }

    [Fact]
    public void TheTranscriptHasEveryLineAndCueWithItsTimeAndPlace()
    {
        var report = FieldWalks.Run("tower", new FollowTheModPlayer());

        var transcript = report.Transcript;
        Assert.Equal(transcript.OrderBy(entry => entry.Ms).Select(entry => entry.Ms), transcript.Select(entry => entry.Ms));
        var guiding = Assert.Single(transcript, entry => entry is { Kind: EntryKind.Said, Text: "Guiding to the objective" });
        Assert.Equal((5, 0f), (guiding.Map, guiding.X));
        Assert.Contains(transcript, entry => entry.Kind == EntryKind.Cue && entry.Text.StartsWith("hold Guidance 880 Hz", StringComparison.Ordinal));
        var reached = Assert.Single(transcript, entry => entry is { Kind: EntryKind.Said, Text: "Reached the objective" });
        Assert.Equal(200, reached.Y, 0.01);
    }

    [Fact]
    public void TheReportIsJsonWithTheSummaryAndTranscript()
    {
        var report = FieldWalks.Run("square", new FollowTheModPlayer());

        using var json = JsonDocument.Parse(report.ToJson());

        var summary = json.RootElement.GetProperty("summary");
        Assert.True(summary.GetProperty("reached").GetBoolean());
        Assert.Equal("follow-the-mod", summary.GetProperty("player").GetString());
        Assert.Equal("said", json.RootElement.GetProperty("transcript")[1].GetProperty("kind").GetString());
    }

    [Fact]
    public void FiveSecondsWithNothingSaidOrPlayedIsALongSilence()
    {
        // The tower has no exit for the landmark chime: standing still, nothing sounds.
        using var field = VirtualField.Start(TestMaps.Tower);
        var session = new WalkSession(field, 20_000);

        session.Hold(8000);

        var summary = WalkSummary.Of("tower", "idle", session);
        var silence = Assert.Single(summary.Silences);
        Assert.InRange(silence.ToMs - silence.FromMs, WalkSummary.SilenceMilliseconds, 8000);
        Assert.Equal(8000, silence.ToMs);
    }

    [Fact]
    public void ComingBackToASquareLeftEarlierIsALoop()
    {
        using var field = VirtualField.Start(TestMaps.Corridor);
        var session = new WalkSession(field, 20_000);

        // Up the corridor 1,200 units and back: every square on the way back is a return.
        session.Hold(4000, WalkKeys.W);
        session.Hold(4000, WalkKeys.S);

        var summary = WalkSummary.Of("corridor", "back and forth", session);
        Assert.InRange(summary.Loops, 3, 12);
        Assert.Equal(0, summary.DeadEnds);
    }

    [Fact]
    public void TheModsBackgroundReadsRunBetweenTheWalksFrames()
    {
        using var field = VirtualField.Start(TestMaps.Tower);

        field.Press(FieldBindings.Default.ObjectiveKey);

        // The objective's marker reads, which ran on the thread pool before #1871 and could race the key, ran here.
        Assert.InRange(field.Background.Ran, 1, int.MaxValue);
        Assert.Contains("Guiding to the objective", field.SaidSince(0));
    }

    [Fact]
    public async Task AQueuedTaskWaitsForTheNextFrame()
    {
        var scheduler = new FrameScheduler();
        var task = Task.Factory.StartNew(() => 7, CancellationToken.None, TaskCreationOptions.None, scheduler);

        Assert.False(task.IsCompleted);
        scheduler.RunPending();

        Assert.True(task.IsCompletedSuccessfully);
        Assert.Equal(7, await task);
        Assert.Equal(1, scheduler.Ran);
    }

    [Fact]
    public void TheDevToolPrintsAWalksSummary()
    {
        var (code, output) = WalkCommand.Capture("tower");

        Assert.Equal(0, code);
        Assert.StartsWith("tower, follow-the-mod: reached in ", output);
    }

    [Fact]
    public void TheDevToolSaysWhenAWalkFails()
    {
        var (code, output) = WalkCommand.Capture("corridor", "--player", "route");

        Assert.Equal(1, code);
        Assert.Contains("why: the player gave up: the map has no goal", output);
    }

    [Fact]
    public void TheDevToolListsItsMapsAndRefusesAnUnknownOne()
    {
        Assert.Equal((0, "corridor\nsquare\ntower\nbend\nbend-broken\n"), Normalised(WalkCommand.Capture("list")));
        Assert.Equal(2, WalkCommand.Capture("nowhere").Code);
        Assert.Equal(2, WalkCommand.Capture("tower", "--player", "nobody").Code);
    }

    private static (int, string) Normalised((int Code, string Output) reply) =>
        (reply.Code, reply.Output.ReplaceLineEndings("\n"));
}
