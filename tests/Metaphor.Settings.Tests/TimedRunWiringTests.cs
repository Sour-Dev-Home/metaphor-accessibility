using Metaphor.Composition;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;

namespace Metaphor.Settings.Tests;

/// <summary>The timed run on map 146 (#2042), composed as the mod composes it: its line is said at each try with the
/// player's own control, and the sonar keeps quiet until the run ends by the finish, a fall or leaving the map.
/// </summary>
[Trait("Category", "Unit")]
public sealed class TimedRunWiringTests
{
    private readonly RunField field = new();
    private readonly SonarCues cues = new();
    private readonly RecordingAnnouncer announcer = new();
    private readonly HashSet<int> flags = [];
    private readonly Store store = new();
    private readonly SettingsReloader settings;
    private readonly ComposedMod composed;
    private long now = 10_000;

    public TimedRunWiringTests()
    {
        settings = new SettingsReloader(announcer, SettingCatalogue.From(FeatureModules.Create()), _ => { });
        settings.Load(store.Read());
        composed = Compose(log: null);
    }

    private ComposedMod Compose(MessageLog? log) => ModComposition.Compose(
        FeatureModules.Create(),
        FakeReads.Make(field: field) with
        {
            Clock = () => now,
            StoryFlag = flag => flags.Contains(flag),
            ActionBindings = () => new Dictionary<int, ActionBinding>
            {
                [2] = new(-2, 0, 0x4C),
                [3] = new(-2, 0, 0x4A),
            },
        },
        new StoppableAnnouncer(announcer, () => { }), cues, settings, report: null, log: log,
        modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"),
        store: store);

    private IEnumerable<string> Lines =>
        announcer.Said.Select(line => line.Text).Where(text => text.StartsWith("Timed run", StringComparison.Ordinal));

    [Fact]
    public void TheLineIsSaidOnceATryAndAgainOnTheRetry()
    {
        Run(1500);
        Assert.Empty(Lines);

        Start();
        Run(17_000);
        Assert.Single(Lines);

        Fall();
        Run(3000);
        Start();
        Run(1500);

        Assert.Equal(2, Lines.Count());
    }

    [Theory]
    [InlineData(true, "Steering with the left stick only moves you sideways.")]
    [InlineData(false, "Steering with J and L only moves you sideways.")]
    public void TheLineNamesThePlayersOwnControl(bool controller, string steering)
    {
        composed.Context.LastDevice.Keys([0x4A]);
        if (controller)
        {
            composed.Context.LastDevice.Pad(0x1000);
        }

        Start();
        Run(500);

        Assert.EndsWith(steering, Assert.Single(Lines), StringComparison.Ordinal);
    }

    [Fact]
    public void TheSonarKeepsQuietThroughTheRunAndComesBackAtTheFinish()
    {
        Run(1500);
        Assert.Equal(1, cues.Sounding);

        Start();
        Run(3000);
        Assert.Equal(0, cues.Sounding);

        flags.Add(TimedRunLog.FinishedFlag);
        flags.Remove(TimedRun.UnfinishedFlag);
        Run(1500);

        Assert.Equal(1, cues.Sounding);
    }

    [Fact]
    public void TheSonarComesBackAfterAFall()
    {
        Start();
        Run(3000);
        Assert.Equal(0, cues.Sounding);
        Fall();
        Run(1500);

        Assert.Equal(1, cues.Sounding);
    }

    // As after loading another save from the middle of the run.
    [Fact]
    public void TheSonarComesBackOnAnotherMapWhateverTheFlagsSay()
    {
        Start();
        Run(3000);
        Assert.Equal(0, cues.Sounding);
        field.Map = 145;
        Run(1500);

        Assert.Equal(1, cues.Sounding);
    }

    [Fact]
    public void TheGamesOwnCornerLinesAreStillSaidDuringTheRun()
    {
        composed.Context.Library.Compiled("@MES_made_up\n{\nA made-up corner line.\n}\n");
        Start();
        Run(500);

        composed.Context.Find<CornerAdvice>()!.Opened("MES_made_up", null);

        Assert.Contains(announcer.Said, line => line.Text == "A made-up corner line.");
    }

    // So a press of the reader's chord never sends the game a bare LB or RB.
    [Fact]
    public void TheShoulderButtonsAreStillHeldBackDuringTheRun()
    {
        int Held() => composed.Context.ShoulderHolds.Aggregate(0, (held, hold) => held | hold());
        var before = Held();
        Assert.NotEqual(0, before);

        Start();

        Assert.Equal(before, Held());
    }

    [Fact]
    public void OnlyDevModeLogsTheTry()
    {
        var text = new StringWriter();
        var logged = Compose(new MessageLog(text, () => 0));
        Start();

        foreach (var controls in logged.Context.Controls)
        {
            controls.Keys([]);
        }

        Assert.Contains("timed run: started", text.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(composed.Context.Controls, control => control is TimedRunLog);
    }

    [Fact]
    public void WithTheSettingOffNothingIsSaidAndTheSonarPlaysOn()
    {
        store.Write("""{"field":{"sonar":true,"timedRun":false}}""");
        settings.Load(store.Read());
        Start();
        Run(3000);

        Assert.Empty(Lines);
        Assert.Equal(1, cues.Sounding);
    }

    private void Start()
    {
        flags.Add(TimedRun.TriesFlag);
        flags.Add(TimedRun.UnfinishedFlag);
    }

    private void Fall() => flags.Remove(TimedRun.TriesFlag);

    private void Run(long milliseconds)
    {
        for (var end = now + milliseconds; now < end;)
        {
            now += 50;
            foreach (var controls in composed.Context.Controls)
            {
                controls.Keys([]);
            }
        }
    }

    // The settings file, which a heard tip writes to and reads back.
    private sealed class Store : ISettingsStore
    {
        private string text = """{"field":{"sonar":true,"timedRun":true}}""";

        public string? Read() => text;

        public void Write(string text) => this.text = text;
    }

    private sealed class SonarCues : ICuePlayer
    {
        private readonly HashSet<ToneChannel> held = [];

        public int Sounding => held.Count(channel => Sonar.Channels.Contains(channel));

        public void Play(Cue cue)
        {
        }

        public void Play(Cue cue, double pan)
        {
        }

        public void Hold(ToneChannel channel, HeldTone tone) => held.Add(channel);

        public void Silence(ToneChannel channel) => held.Remove(channel);
    }

    private sealed class RunField : IFieldReads
    {
        public int Map { get; set; } = TimedRun.Map;

        public bool InFreeRoam() => true;

        public FieldView? Read() =>
            new(0, 0, 0, 0, [new FieldUnit(FieldKind.Person, 0, 0, 500, Id: "npc-0-88")], MapId: Map);

        public int? MapId() => Map;

        public FieldPose? ReadPose() => new FieldPose(0, 0, 0, 0);
    }
}
