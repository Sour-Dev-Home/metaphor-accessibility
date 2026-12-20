using Metaphor.Composition;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Recording;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;
using Metaphor.Replay;

namespace Metaphor.Settings.Tests;

/// <summary>The game's days-left counter (#192, <c>Calendar.DaysLeft</c>) is a read newer than the recordings made
/// before it: a replay of one fills it unread (#2309), and the countdown falls back to the calendar's count, which agrees
/// with the counter, so the date is said as it was. The weather (#192, <c>Calendar.Weather</c>) is newer still: a replay
/// without it says the date without the weather, as the live mod does before the game has worked it out.</summary>
[Trait("Category", "Unit")]
public sealed class DaysLeftReplayTests
{
    private const string DaysLeft = "Calendar.DaysLeft";
    private const string Weather = "Calendar.Weather";

    // The build that made the older recording; the replay's own is this build's.
    private const string Older = "09535df5fb515f89d2e0bcae7fce1d1772b46abb";

    [Fact]
    public void TheDateIsSaidWithTheCountersDaysLeft()
    {
        var options = new ReplayOptions();

        var result = Replayer.Run(DateSaid(options, Older, counter: 7), options);

        Assert.Contains(result.Recorded, line => line.EndsWith(". 7 days left", StringComparison.Ordinal));
        Assert.Equal(result.Recorded, result.Said);
    }

    [Fact]
    public void ARecordingMadeBeforeTheCounterWasReadReplaysCleanly()
    {
        var options = new ReplayOptions();
        // 06-14: the calendar counts 8 days left, as the counter does.
        var recording = DateSaid(options, Older, counter: 8);
        Assert.Contains(recording, entry => entry.Name == DaysLeft);
        var older = recording.Where(entry => entry.Name != DaysLeft).ToList();

        var result = Replayer.Run(older, options);

        Assert.Contains(result.Recorded, line => line.EndsWith("8 days left", StringComparison.Ordinal));
        Assert.Equal(result.Recorded, result.Said);
        Assert.DoesNotContain(result.Unmatched!, read => read.Read.StartsWith(DaysLeft, StringComparison.Ordinal));
        Assert.Contains($"the read {DaysLeft}, never made in the recording", result.Filled!.Select(filled => filled.Member));
    }

    [Fact]
    public void TheDateIsSaidWithTheWeather()
    {
        var options = new ReplayOptions();

        var result = Replayer.Run(DateSaid(options, Older, counter: 7, weather: 2), options);

        Assert.Contains(result.Recorded, line => line.EndsWith(", rain. 7 days left", StringComparison.Ordinal));
        Assert.Equal(result.Recorded, result.Said);
    }

    [Fact]
    public void ARecordingMadeBeforeTheWeatherWasReadReplaysCleanly()
    {
        var options = new ReplayOptions();
        var recording = DateSaid(options, Older, counter: 8, weather: 2);
        Assert.Contains(recording, entry => entry.Name == Weather);
        var older = recording.Where(entry => entry.Name != Weather).ToList();

        var result = Replayer.Run(older, options);

        Assert.Contains(result.Said, line => line.EndsWith("day 14. 8 days left", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Said, line => line.Contains("rain", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Unmatched!, read => read.Read.StartsWith(Weather, StringComparison.Ordinal));
        Assert.Contains($"the read {Weather}, never made in the recording", result.Filled!.Select(filled => filled.Member));
    }

    // The HUD date said on the first free roam of 06-14, with its countdown and weather on and a deadline running.
    private static List<RecordEntry> DateSaid(ReplayOptions options, string made, int counter, int? weather = null)
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        recorder.Note(RecordKind.Header, "mod", made);
        var stoppable = new StoppableAnnouncer(new RecordedAnnouncer(new SilentAnnouncer(), recorder), () => { });
        var modules = options.Modules();
        var settings = new SettingsReloader(stoppable, SettingCatalogue.From(modules), _ => { })
        {
            Applied = (how, text) => recorder.Note(RecordKind.Settings, how, text),
        };
        settings.Load("""{"field":{"hudDate":true,"deadlineCountdown":true,"weather":true}}""");
        var reads = FakeReads.Make(field: new Roaming()) with
        {
            Calendar = new June14(counter, weather),
            StoryFlag = flag => flag == Deadlines.NoDeadlineFlag ? false : null,
            Clock = () => 1000,
        };
        var composed = ModComposition.Compose(
            modules, reads, stoppable, new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: options.ModFolder, recorder: recorder);
        var frame = new InputFrame(
            new RecordedGameInputState(new NoWindow(), new RecordingBoundary(recorder)), composed.Screens,
            composed.Context.Controls, null, null, composed.LastDevice)
        {
            Recorder = recorder,
        };
        frame.Keys([]);
        return [.. recorder.Snapshot()];
    }

    private sealed class June14(int counter, int? weather) : IGameCalendar
    {
        public GameDate? Today() => GameDate.From(13, 3, 3);

        public int? DaysLeft() => counter;

        public int? Weather() => weather;
    }

    private sealed class Roaming : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => null;

        public int? MapId() => null;

        public FieldPose? ReadPose() => null;
    }

    private sealed class NoWindow : IGameInputState
    {
        public long? DialogueWindow() => 0;

        public bool MenusOpen() => false;
    }
}
