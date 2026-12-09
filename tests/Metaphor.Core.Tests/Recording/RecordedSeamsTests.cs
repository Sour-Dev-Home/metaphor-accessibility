using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Metaphor.Core.Recording;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Tests.Recording;

/// <summary>The recording's seams outside the reads (#1872, ADR 0035): cues, input, the input frame's game state, the
/// settings file, and a save that fails.</summary>
[Trait("Category", "Unit")]
public sealed class RecordedSeamsTests
{
    private readonly RollingRecorder recorder = new(() => 0, window: null);

    [Fact]
    public void AHeldToneIsRecordedWhenItChangesAndASilenceOnce()
    {
        var cues = new RecordedCues(new SilentCuePlayer(), recorder);
        var tone = new HeldTone(440, 0, 50);

        cues.Play(Cue.Mark);
        cues.Hold(ToneChannel.Guidance, tone);
        cues.Hold(ToneChannel.Guidance, tone);
        cues.Hold(ToneChannel.Guidance, tone with { Hertz = 220 });
        cues.Silence(ToneChannel.Guidance);
        cues.Silence(ToneChannel.Guidance);

        Assert.Equal(["Play", "Hold", "Hold", "Silence"], recorder.Snapshot().Select(entry => entry.Name));
    }

    [Fact]
    public void EachPadAndStickReadIsRecordedBeforeAnyControlTakesIt()
    {
        var frame = new InputFrame(new Game(), new MenuScreens([]), [], null, null, null) { Recorder = recorder };

        frame.Pad(0, 0x1000, made: true);
        frame.Sticks(1, 0, new PadSticks(1, 2, 3, 4), made: true);

        var inputs = recorder.Snapshot().Where(entry => entry.Kind == RecordKind.Input).ToList();
        Assert.Equal(["Pad", "Sticks"], inputs.Select(entry => entry.Name));
        Assert.Equal("[0,4096,true]", inputs[0].Args);
        Assert.StartsWith("[1,0,{\"RightX\":1,\"RightY\":2,\"LeftX\":3,\"LeftY\":4", inputs[1].Args, StringComparison.Ordinal);
        Assert.EndsWith(",true]", inputs[1].Args, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePadThatTypesANameIsNotRecorded()
    {
        var frame = new InputFrame(new Game(), new MenuScreens([]), [], null, null, null, typing: () => true)
        {
            Recorder = recorder,
        };

        frame.Pad(0, 0x1000, made: true);

        var pad = Assert.Single(recorder.Snapshot(), entry => entry.Name == "Pad");
        Assert.Equal((RecordKind.Unrecordable, null), (pad.Kind, pad.Args));
    }

    [Fact]
    public void TheFramesGameStateIsReadThroughTheBoundary()
    {
        var state = new RecordedGameInputState(new Game { Window = 0x55 }, new RecordingBoundary(recorder));

        Assert.Equal(0x55, state.DialogueWindow());
        Assert.False(state.MenusOpen());

        Assert.Equal(
            [("Input.DialogueWindow", "85"), ("Input.MenusOpen", "false")],
            recorder.Snapshot().Select(entry => (entry.Name, entry.Value!)));
    }

    [Fact]
    public void TheSettingsFileIsToldOnLoadAndReload()
    {
        var settings = new SettingsReloader(new SilentAnnouncer(), SettingCatalogue.Empty, _ => { });
        var told = new List<(string, string?)>();
        settings.Applied = (how, text) => told.Add((how, text));

        settings.Load("{}");
        settings.Reload(null);

        Assert.Equal([("Load", "{}"), ("Reload", null)], told);
    }

    [Fact]
    public void ASaveThatFailsIsLoggedNotThrown()
    {
        var lines = new List<string>();
        var saver = new RecordingSaver(
            recorder, Path.Combine(Path.GetTempPath(), "metaphor-no-such-folder", "deeper"), LogScrubber.None(), lines.Add);

        Assert.Null(saver.Save(2, []));
        Assert.Equal("mark 2 not saved, DirectoryNotFoundException", Assert.Single(lines));
    }

    private sealed class Game : IGameInputState
    {
        public long? Window { get; init; }

        public long? DialogueWindow() => Window;

        public bool MenusOpen() => false;
    }
}
