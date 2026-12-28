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

    // #2487: without its own pass-through a preview falls back to Play, and an off sound's row is silent again.
    [Fact]
    public void APreviewIsRecordedAndPassedOnAsAPreview()
    {
        var inner = new PreviewList();

        new RecordedCues(inner, recorder).Preview(Cue.EnemyNoticed, null);

        Assert.Equal(["Preview"], recorder.Snapshot().Select(entry => entry.Name));
        Assert.Equal([Cue.EnemyNoticed], inner.Previewed);
    }

    // Fails on Play: a preview must arrive as one.
    private sealed class PreviewList : ICuePlayer
    {
        public List<Cue> Previewed { get; } = [];

        public void Play(Cue cue) => Assert.Fail("played, not previewed");

        public void Play(Cue cue, double pan) => Assert.Fail("played, not previewed");

        public void Preview(Cue cue, CueSample? sample) => Previewed.Add(cue);

        public void Hold(ToneChannel channel, HeldTone tone)
        {
        }

        public void Silence(ToneChannel channel)
        {
        }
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
        var saver = new RecordingSaver(recorder, NoFolder, LogScrubber.None(), lines.Add, new SilentAnnouncer());

        Assert.Null(saver.Save(2, []));
        Assert.Equal("mark 2 not saved, DirectoryNotFoundException", Assert.Single(lines));
    }

    // #1975: the mark's cue has played by the time the write fails, so the failure is said.
    [Fact]
    public async Task AMarkWhoseRecordingCantBeSavedSaysSo()
    {
        var said = new RecordingAnnouncer();
        var saver = new RecordingSaver(recorder, NoFolder, LogScrubber.None(), _ => { }, said);

        await saver.SaveLater(4);

        Assert.Equal("Mark 4, recording not saved", Assert.Single(said.Said).Text);
    }

    [Fact]
    public async Task AMarkWhoseRecordingCantBeTakenSaysSo()
    {
        var said = new RecordingAnnouncer();
        var lines = new List<string>();
        var saver = new RecordingSaver(new BrokenRecorder(), NoFolder, LogScrubber.None(), lines.Add, said);

        await saver.SaveLater(5);

        Assert.Equal("mark 5 not saved, InvalidOperationException", Assert.Single(lines));
        Assert.Equal("Mark 5, recording not saved", Assert.Single(said.Said).Text);
    }

    [Fact]
    public async Task ASavedMarkSaysNothing()
    {
        var folder = Directory.CreateTempSubdirectory("metaphor-mark-");
        try
        {
            var said = new RecordingAnnouncer();
            var saver = new RecordingSaver(recorder, folder.FullName, LogScrubber.None(), _ => { }, said);

            await saver.SaveLater(1);

            Assert.Single(folder.GetFiles());
            Assert.Empty(said.Said);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void AWriteThatFailsMidwayKeepsTheOlderFileAndLeavesNoPartOne()
    {
        var folder = Directory.CreateTempSubdirectory("metaphor-mark-");
        try
        {
            var path = Path.Combine(folder.FullName, RecordingFile.MarkName(2));
            File.WriteAllText(path, "older");
            var saver = new RecordingSaver(
                recorder, folder.FullName, LogScrubber.None(), _ => { }, new SilentAnnouncer());

            var saved = saver.Save(2, new FailingEntries());

            Assert.Null(saved);
            Assert.Equal("older", File.ReadAllText(path));
            Assert.Single(folder.GetFiles());
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static string NoFolder => Path.Combine(Path.GetTempPath(), "metaphor-no-such-folder", "deeper");

    private sealed class FailingEntries : IReadOnlyList<RecordEntry>
    {
        public int Count => 2;

        public RecordEntry this[int index] => throw new InvalidOperationException();

        public IEnumerator<RecordEntry> GetEnumerator()
        {
            yield return new RecordEntry(1, RecordKind.Spoken, "x", null, "\"y\"");
            throw new InvalidOperationException();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class BrokenRecorder : IRecorder
    {
        public bool IsOn => true;

        public void Add(RecordKind kind, string name, string? args, string? value)
        {
        }

        public IReadOnlyList<RecordEntry> Snapshot() => throw new InvalidOperationException("made up");
    }

    private sealed class Game : IGameInputState
    {
        public long? Window { get; init; }

        public long? DialogueWindow() => Window;

        public bool MenusOpen() => false;
    }
}
