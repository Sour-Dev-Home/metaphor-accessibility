using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Messages;
using Metaphor.Core.Recording;
using Metaphor.Core.Settings;
using Metaphor.Replay;

namespace Metaphor.Settings.Tests;

/// <summary>The replayer and the determinism check (#1872, ADR 0035), over synthetic recordings made the way the game
/// makes them: the composed mod with dev mode's seams in, driven by the hook events a test raises.</summary>
[Trait("Category", "Unit")]
public sealed class ReplayTests
{
    private const string GateFile = """
        @MES_a
        {
        <NS>Ada<NE>
        The gate is open.
        <WAIT>
        }
        @MES_b
        {
        <NS>Ada<NE>
        Mind the step.
        <WAIT>
        }
        """;

    [Fact]
    public void AReplaySaysWhatTheRecordingSaysWasSaid()
    {
        var recording = Record(composed =>
        {
            composed.Events.Requested(new LineRequested(0, "MES_a"));
            composed.Events.Requested(new LineRequested(0, "MES_b"));
        });

        var result = Replayer.Run(SavedAndRead(recording));

        Assert.Null(result.StoppedOn);
        Assert.Contains(result.Said, line => line.Contains("Mind the step.", StringComparison.Ordinal));
        var report = DeterminismReport.Of(result);
        Assert.True(report.Passed, report.Summary);
        Assert.Equal($"determinism: pass, {result.Said.Count} lines", report.Summary);
    }

    // The screen-against-speech diff of a replay (#1916) places each line at the entry it was said on: an event.
    [Fact]
    public void EachLineAReplaySaysIsTiedToTheEntryItWasSaidOn()
    {
        var entries = SavedAndRead(Record(composed =>
        {
            composed.Events.Requested(new LineRequested(0, "MES_a"));
            composed.Events.Requested(new LineRequested(0, "MES_b"));
        }));

        var result = Replayer.Run(entries);

        Assert.NotNull(result.SaidAfter);
        Assert.Equal(result.Said.Count, result.SaidAfter.Count);
        Assert.All(result.SaidAfter, at => Assert.Equal(RecordKind.Event, entries[at].Kind));
        Assert.Equal([.. result.SaidAfter.Order()], result.SaidAfter);
    }

    // #1983: an F8 file holds the last three minutes, and a replay can ask for a read the live run never made. It is
    // counted and named, the replay goes on past it, and the check fails: a replay that hides it would look clean.
    [Fact]
    public void AReadTheRecordingLacksIsCountedNamedAndGonePastNeverInvented()
    {
        // A module that reads story flag 5 as each line is shown, in the recorded run and the replay alike.
        var recording = Record(composed =>
        {
            composed.Events.Shown(new LineShown(0, "0123"));
            composed.Events.Shown(new LineShown(0, "0124"));
        }, withFlagReader: true);
        Assert.Contains(recording, entry => entry is { Kind: RecordKind.Read, Name: "StoryFlag", Args: "[5]" });

        var withIt = Replayer.Run(recording, FlagReading);
        var result = Replayer.Run(
            [.. recording.Where(entry => entry is not { Kind: RecordKind.Read, Name: "StoryFlag" })], FlagReading);

        Assert.Null(withIt.StoppedOn);
        Assert.Equal(0, withIt.UnmatchedCount);
        Assert.Null(result.StoppedOn);
        Assert.Equal(2, result.Said.Count(line => line == "Looking"));
        var read = Assert.Single(result.Unmatched!);
        Assert.Equal(("StoryFlag[5]", 2), (read.Read, read.Count));
        var report = DeterminismReport.Of(result);
        Assert.False(report.Passed);
        Assert.Contains("2 unmatched reads (1 different), first at entry", report.Summary, StringComparison.Ordinal);
        var printed = ReplayPrinting.Lines(result, report, new Core.Logging.LogScrubber([]), said: false);
        Assert.Contains($"unmatched read: StoryFlag[5] x2, first at entry {read.FirstAt}", printed);
    }

    // A feature that catches the missing read and says nothing about it leaves every line matching: still not a pass.
    [Fact]
    public void AReplayThatSaidEveryLineButWentPastAMissingReadIsNotProven()
    {
        var options = new ReplayOptions { Modules = () => [new FlagPeeker(), .. FeatureModules.Create()] };
        var recording = Record((composed, _) => composed.Events.Shown(new LineShown(0, "0123")), options: options);
        var peeked = Replayer.Run(recording, options);
        Assert.Equal(0, peeked.UnmatchedCount);

        var result = Replayer.Run(
            [.. recording.Where(entry => entry is not { Kind: RecordKind.Read, Name: "StoryFlag" })], options);

        Assert.Equal(1, result.UnmatchedCount);
        Assert.Equal(result.Recorded, result.Said);
        var report = DeterminismReport.Of(result);
        Assert.False(report.Passed);
        Assert.StartsWith("determinism: not proven, ", report.Summary, StringComparison.Ordinal);
        Assert.Contains("StoryFlag[5]", report.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEventTheRecordingMissedIsReportedAsARecorderBug()
    {
        var recording = Record(composed =>
        {
            composed.Events.Requested(new LineRequested(0, "MES_a"));
            composed.Events.Requested(new LineRequested(0, "MES_b"));
        });
        var second = recording.ToList().FindLastIndex(entry => entry.Name == RecordedEvents.Requested);

        var report = DeterminismReport.Of(Replayer.Run([.. recording.Where((_, i) => i != second)]));

        Assert.False(report.Passed);
        Assert.Contains("recorder bug at line", report.Summary, StringComparison.Ordinal);
        Assert.Contains("replay said nothing", report.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void ASpokenLineThatDiffersByAWordIsAMismatch()
    {
        var recording = Record(composed => composed.Events.Requested(new LineRequested(0, "MES_a")));
        var tampered = recording.Select(entry => entry.Kind == RecordKind.Spoken && entry.Value!.Contains("gate", StringComparison.Ordinal)
            ? entry with { Value = entry.Value.Replace("open", "shut", StringComparison.Ordinal) }
            : entry).ToList();

        var report = DeterminismReport.Of(Replayer.Run(tampered));

        Assert.False(report.Passed);
        Assert.Contains("shut", report.Summary, StringComparison.Ordinal);
    }

    // --said prints the replay's own speech, and the summary quotes it: both pass the report log's scrubber, so a
    // folder, a typed name or a memory dump the replay said never reaches the console.
    [Fact]
    public void WhatTheReplayPrintsIsScrubbed()
    {
        var scrubber = new Core.Logging.LogScrubber([@"C:\Players\Someone"]);
        scrubber.AddName("Leonhart");
        var result = new ReplayResult(
            ["Leonhart opened C:\\Players\\Someone\\save.dat", "00 11 22 33 44 55 66 77 88"], ["Leonhart opened it"],
            null, 3);

        var printed = string.Join('\n', ReplayPrinting.Lines(result, DeterminismReport.Of(result), scrubber, said: true));

        Assert.DoesNotContain("Leonhart", printed, StringComparison.Ordinal);
        Assert.DoesNotContain("Someone", printed, StringComparison.Ordinal);
        Assert.DoesNotContain("44 55 66", printed, StringComparison.Ordinal);
        Assert.Contains(Core.Logging.LogScrubber.Name, printed, StringComparison.Ordinal);
        Assert.StartsWith("determinism: recorder bug", printed.Split('\n')[^1], StringComparison.Ordinal);
    }

    // The tool's own Program.cs builds the scrubber from the user's name and folders: run it as the player's machine
    // would, on a recording whose line carries the user name, and read what reaches the console.
    [Fact]
    public async Task TheReplayToolPrintsATypedNameScrubbedWithSaid()
    {
        var name = Environment.UserName;
        var recording = Record(composed =>
        {
            composed.Events.Compiled(new MessageFileCompiled(
                "event/e200.msg", 8, $"@MES_n\n{{\n<NS>Ada<NE>\nWelcome, {name}.\n<WAIT>\n}}"));
            composed.Events.Requested(new LineRequested(0, "MES_n"));
        });
        Assert.Contains(recording, entry => entry.Value?.Contains(name, StringComparison.Ordinal) == true);
        var folder = Directory.CreateTempSubdirectory("replay-tool-");
        try
        {
            var file = Path.Combine(folder.FullName, "recording-mark-1.mrec");
            using (var stream = File.Create(file))
            {
                RecordingFile.Write(stream, recording, text => text);
            }

            var tool = typeof(Replayer).Assembly.Location;
            var start = new System.Diagnostics.ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
            start.ArgumentList.Add(tool);
            start.ArgumentList.Add(file);
            start.ArgumentList.Add("--said");
            using var process = System.Diagnostics.Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            await process.WaitForExitAsync(limit.Token);
            var printed = await output;

            Assert.Contains("Welcome", printed, StringComparison.Ordinal);
            Assert.DoesNotContain(name, printed, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("determinism:", printed, StringComparison.Ordinal);
            Assert.Equal(string.Empty, await error);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void WithoutSaidOnlyTheSummaryIsPrinted()
    {
        var result = new ReplayResult(["A line."], ["A line."], null, 1);

        var printed = ReplayPrinting.Lines(result, DeterminismReport.Of(result), Core.Logging.LogScrubber.None(), said: false);

        Assert.Equal(["determinism: pass, 1 lines"], printed);
    }

    [Fact]
    public void PadKeyStickAndWindowReadsReachTheInputFrameWithTheGameStateRecorded()
    {
        // An input frame over the recorded composition, as InputHooks.Frame makes it in dev mode.
        var recording = Record((composed, recorder) =>
        {
            var frame = new InputFrame(
                new RecordedGameInputState(new NoWindow(), new RecordingBoundary(recorder)), composed.Screens,
                composed.Context.Controls, null, null, composed.LastDevice)
            {
                Recorder = recorder,
            };
            frame.Pad(0, 0x1000, made: true);
            frame.Keys([0x41, 0x42]);
            frame.Sticks(0, 0, PadSticks.Rest, made: true);
            frame.PassesWindowMessage(0x102);
        }).ToList();

        Assert.Equal(
            ["Pad", "Keys", "Sticks", "WindowMessage"],
            recording.Where(entry => entry.Kind == RecordKind.Input).Select(entry => entry.Name));
        Assert.Null(Replayer.Run(recording).StoppedOn);
        // Without the game state the frame read, the replay goes on and names the read it lacked (#1983).
        var without = Replayer.Run([.. recording.Where(entry => entry.Name != "Input.DialogueWindow")]);
        Assert.Null(without.StoppedOn);
        Assert.Equal("Input.DialogueWindow", Assert.Single(without.Unmatched!).Read);
    }

    [Fact]
    public void KeysNotRecordedWhileANameWasTypedStopTheReplay()
    {
        var recording = Record(_ => { }).Append(new(1, RecordKind.Unrecordable, "Keys", null, null)).ToList();

        Assert.Equal("Keys (not recorded)", Replayer.Run(recording).StoppedOn);
    }

    // Needs a raw recording, which never enters the repository (ADR 0035): set METAPHOR_RECORDING to a saved
    // recording-mark-N.mrec to run it; it skips otherwise.
    [RawRecordingFact]
    public void ARealRecordingReplaysToTheEnd()
    {
        using var stream = File.OpenRead(RawRecordingFactAttribute.Recording!);

        var report = DeterminismReport.Of(Replayer.Run(RecordingFile.Read(stream)));

        Assert.True(report.Passed, report.Summary);
    }

    // A read made after the handler spoke is recorded after that line; the replay still takes it for the same event.
    [Fact]
    public void AReadMadeAfterAnEventsSpeechIsTheOneTheReplayGets()
    {
        var recording = Record(
            composed =>
            {
                composed.Events.Shown(new LineShown(0, "0123"));
                composed.Events.Shown(new LineShown(0, "0123"));
                composed.Events.Shown(new LineShown(0, "0123"));
            },
            withFlagReader: true);

        var result = Replayer.Run(recording, FlagReading);

        Assert.Equal(["Looking", "Flag False", "Looking", "Flag True", "Looking", "Flag False"], result.Said);
        Assert.True(DeterminismReport.Of(result).Passed, DeterminismReport.Of(result).Summary);
    }

    [Fact]
    public void AnEventThatCouldNotBeWrittenStopsTheReplay()
    {
        var recording = Record(_ => { }).Append(new(1, RecordKind.Unrecordable, RecordedEvents.Shown, null, null)).ToList();

        Assert.Equal("Shown (not recorded)", Replayer.Run(recording).StoppedOn);
    }

    [Fact]
    public void ARecordingWithoutTheReadsHeaderStopsBeforeRaisingAnything()
    {
        var recording = Record(_ => { }).Where(entry => entry.Name != RecordedReads.PresentHeader).ToList();

        Assert.Equal("reads header (not recorded)", Replayer.Run(recording).StoppedOn);
    }

    // The composed mod as the game's dev mode makes it, recording; the message file is compiled first, then the test
    // drives it.
    private static readonly ReplayOptions FlagReading = new()
    {
        Modules = () => [new FlagReader(), .. FeatureModules.Create()],
    };

    internal static IReadOnlyList<RecordEntry> Record(
        Action<ComposedMod> play, bool withFlagReader = false, Func<long>? clock = null) =>
        Record((composed, _) => play(composed), withFlagReader, clock: clock);

    private static IReadOnlyList<RecordEntry> Record(
        Action<ComposedMod, IRecorder> play, bool withFlagReader = false, ReplayOptions? options = null,
        Func<long>? clock = null)
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        var stoppable = new StoppableAnnouncer(new RecordedAnnouncer(new SilentAnnouncer(), recorder), () => { });
        var modules = options?.Modules() ?? (withFlagReader ? FlagReading.Modules() : FeatureModules.Create());
        var settings = new SettingsReloader(stoppable, SettingCatalogue.From(modules), _ => { })
        {
            Applied = (how, text) => recorder.Note(RecordKind.Settings, how, text),
        };
        settings.Load("{}");
        // The flag flips on each read, so each read is recorded.
        var reads = 0;
        var composed = ModComposition.Compose(
            modules, FakeReads.Make() with { StoryFlag = _ => ++reads % 2 == 0, Clock = clock ?? (() => 1000) }, stoppable, new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-replay-test-no-such-folder"), recorder: recorder);
        composed.Events.Compiled(new MessageFileCompiled("event/e100.msg", 7, GateFile));
        play(composed, recorder);
        return recorder.Snapshot();
    }

    private sealed class NoWindow : IGameInputState
    {
        public long? DialogueWindow() => 0;

        public bool MenusOpen() => false;
    }

    // On each line shown: says "Looking", reads story flag 5, and says what it read. A failed read is caught and
    // thrown on as another exception, as a feature might.
    // The mod's clock in a replay is the recording's: its value at the clock header plus the entry's time since.
    // The game's clock steps every 16 ms or so, on its own: a check due every so many milliseconds runs on the frames
    // the clock says, which the recording's times can't find, so the clock is recorded as a read (#1872; a field check
    // ran a frame early in a replay and asked for a read the game never made).
    [Fact]
    public void TheModsClockIsTheClockTheRecordedRunRead()
    {
        var options = new ReplayOptions { Modules = () => [new ClockReader(), .. FeatureModules.Create()] };
        var now = 7777L;
        var recording = Record(
            (composed, _) =>
            {
                composed.Events.Shown(new LineShown(0, "0123"));
                now = 7793;
                composed.Events.Shown(new LineShown(0, "0123"));
            },
            options: options, clock: () => now);
        Assert.Contains(recording, entry => entry is { Kind: RecordKind.Read, Name: RecordedReads.ClockRead, Value: "7793" });

        var result = Replayer.Run(recording, options);

        Assert.Equal(["Clock 7777", "Clock 7793"], result.Said.Where(line => line.StartsWith("Clock", StringComparison.Ordinal)));
        Assert.True(DeterminismReport.Of(result).Passed, DeterminismReport.Of(result).Summary);
    }

    // The line the start-up says as the mod loads isn't the composed mod's: a replay isn't expected to say it.
    [Fact]
    public void TheLoadedLineTheStartUpSaysIsNotExpectedOfTheReplay()
    {
        var recording = Record(composed => composed.Events.Requested(new LineRequested(0, "MES_a"))).ToList();
        recording.Insert(1, new(0, RecordKind.Spoken, RecordedAnnouncer.Interrupting, null, "\"" + LoadMessage.Loaded + "\""));

        var result = Replayer.Run(recording);

        Assert.DoesNotContain(LoadMessage.Loaded, result.Recorded);
        Assert.True(DeterminismReport.Of(result).Passed, DeterminismReport.Of(result).Summary);
    }

    // A recording made before the clock was read: the mod's clock follows the recording's times from the header.
    [Fact]
    public void TheModsClockFollowsTheRecordingsTime()
    {
        var recording = Record(composed => composed.Events.Shown(new LineShown(0, "0123")))
            .Where(entry => entry.Name != RecordedReads.ClockRead)
            .Select(entry => entry switch
            {
                { Kind: RecordKind.Header, Name: RecordedReads.ClockHeader } => entry with { Milliseconds = 0, Value = "5000" },
                { Name: RecordedEvents.Shown } => entry with { Milliseconds = 250 },
                _ => entry,
            }).ToList();

        var said = Replayer.Run(recording, new() { Modules = () => [new ClockReader(), .. FeatureModules.Create()] }).Said;

        Assert.Contains("Clock 5250", said);
    }

    [Fact]
    public void WithoutTheClockHeaderAClockReadStopsTheReplay()
    {
        var recording = Record(composed => composed.Events.Shown(new LineShown(0, "0123")))
            .Where(entry => entry.Name is not (RecordedReads.ClockHeader or RecordedReads.ClockRead)).ToList();

        var result = Replayer.Run(recording, new() { Modules = () => [new ClockReader(), .. FeatureModules.Create()] });

        Assert.Null(result.StoppedOn);
        Assert.Equal("clock header (not recorded)", Assert.Single(result.Unmatched!).Read);
    }

    // #1872's cause 2: the speech policy holds a queued line while the backend says it is speaking, flushes it on its
    // poll's timer, and an interrupt drops what still waits. In mark 1 the game said 1 of 4 help lines and the replay,
    // with no backend, said all 4. The backend's state is read as a game read and each timer firing is an event, so
    // the replay holds, flushes and drops where the game did.
    [Fact]
    public void QueuedLinesHeldWhileTheBackendSpokeAreFlushedAndDroppedInTheReplayAsInTheGame()
    {
        var options = new ReplayOptions { Modules = () => [new HelpThenMove(), .. FeatureModules.Create()] };
        var recorder = new RollingRecorder(() => 0, window: null);
        var speaking = new Speaking();
        var stoppable = new StoppableAnnouncer(new RecordedAnnouncer(new SilentAnnouncer(), recorder), () => { }, speaking);
        var modules = options.Modules();
        var settings = new SettingsReloader(stoppable, SettingCatalogue.From(modules), _ => { })
        {
            Applied = (how, text) => recorder.Note(RecordKind.Settings, how, text),
        };
        settings.Load("{}");
        var now = 1000L;
        var gameTimers = new ReplayTimers(() => now);
        var composed = ModComposition.Compose(
            modules, FakeReads.Make() with { Clock = () => now, Timers = gameTimers }, stoppable, new SilentCuePlayer(),
            settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-replay-test-no-such-folder"), recorder: recorder);

        composed.Events.Shown(new LineShown(0, "0123")); // Four lines: the first said, three wait behind it.
        now += 400; // Past the settle after a line said: only the backend's "speaking" holds them now.
        speaking.Now = true;
        Assert.True(gameTimers.Fire(nameof(SpeechPolicy))); // Still speaking: the poll says nothing.
        speaking.Now = false;
        now += 50;
        Assert.True(gameTimers.Fire(nameof(SpeechPolicy))); // Done: the next line, then the settle holds the rest.
        speaking.Now = true;
        composed.Events.Shown(new LineShown(0, "0123")); // The player's move drops the waiting help line.
        var recording = recorder.Snapshot();
        Assert.Equal(["Help 1", "Notice", "Move"], Spoken(recording));

        var result = Replayer.Run(SavedAndRead(recording), options);

        Assert.Null(result.StoppedOn);
        Assert.Equal(["Help 1", "Notice", "Move"], result.Said);
        Assert.True(DeterminismReport.Of(result).Passed, DeterminismReport.Of(result).Summary);
    }

    private static List<string> Spoken(IReadOnlyList<RecordEntry> recording) =>
        [.. recording.Where(entry => entry.Kind == RecordKind.Spoken)
            .Select(entry => RecordJson.Read<string>(entry.Value!)!)];

    private sealed class Speaking : ISpeechProgress
    {
        public bool Now { get; set; }

        public long Cuts => 0;

        public bool? IsSpeaking() => Now;
    }

    // On the first line shown, four lines that wait their turn; on the next, the player's own move, interrupting.
    private sealed class HelpThenMove : Core.Features.IFeatureModule, ILineShownObserver
    {
        private IAnnouncer say = new SilentAnnouncer();
        private int shown;

        public IEnumerable<Enum> Settings => [];

        public void Register(Core.Features.FeatureContext context)
        {
            say = context.Announcer;
            context.Events.ObserveShownLines(this);
        }

        public void Observe(LineShown line)
        {
            if (shown++ == 0)
            {
                say.Announce(new Announcement("Help 1", false) { Kind = SpeechKind.Help });
                say.Announce(new Announcement("Notice", false) { Kind = SpeechKind.Notice });
                say.Announce(new Announcement("Callout", false) { Kind = SpeechKind.Callout });
                say.Announce(new Announcement("Help 2", false) { Kind = SpeechKind.Help });
                return;
            }
            say.Announce(new Announcement("Move", true) { Kind = SpeechKind.Navigation });
        }
    }

    // Says the mod's clock as it hears a line shown.
    private sealed class ClockReader : Core.Features.IFeatureModule, ILineShownObserver
    {
        private Func<long> clock = () => 0;
        private IAnnouncer say = new SilentAnnouncer();

        public IEnumerable<Enum> Settings => [];

        public void Register(Core.Features.FeatureContext context)
        {
            clock = context.Clock;
            say = context.Announcer;
            context.Events.ObserveShownLines(this);
        }

        public void Observe(LineShown line) => say.Announce(new Announcement($"Clock {clock()}", false));
    }

    // Reads story flag 5 as each line is shown and ignores a failed read, and says nothing of it.
    private sealed class FlagPeeker : Core.Features.IFeatureModule, ILineShownObserver
    {
        private Func<int, bool?> flag = _ => null;

        public IEnumerable<Enum> Settings => [];

        public void Register(Core.Features.FeatureContext context)
        {
            flag = context.StoryFlag;
            context.Events.ObserveShownLines(this);
        }

        public void Observe(LineShown line)
        {
            try
            {
                _ = flag(5);
            }
            catch (UnrecordedReadException)
            {
            }
        }
    }

    private sealed class FlagReader : Core.Features.IFeatureModule, ILineShownObserver
    {
        private Func<int, bool?> flag = _ => null;
        private IAnnouncer say = new SilentAnnouncer();

        public IEnumerable<Enum> Settings => [];

        public void Register(Core.Features.FeatureContext context)
        {
            flag = context.StoryFlag;
            say = context.Announcer;
            context.Events.ObserveShownLines(this);
        }

        public void Observe(LineShown line)
        {
            say.Announce(new Announcement("Looking", false));
            bool? read;
            try
            {
                read = flag(5);
            }
            catch (Exception failed)
            {
                throw new InvalidOperationException("the flag failed", failed);
            }
            say.Announce(new Announcement($"Flag {read}", false));
        }
    }

    private static IReadOnlyList<RecordEntry> SavedAndRead(IReadOnlyList<RecordEntry> entries)
    {
        using var stream = new MemoryStream();
        RecordingFile.Write(stream, entries, text => text);
        stream.Position = 0;
        return RecordingFile.Read(stream);
    }
}

/// <summary>A test that needs a raw recording: skipped unless <c>METAPHOR_RECORDING</c> names one that exists.</summary>
public sealed class RawRecordingFactAttribute : FactAttribute
{
    public RawRecordingFactAttribute()
    {
        if (Recording is null)
        {
            Skip = "no raw recording: set METAPHOR_RECORDING to a recording-mark-N.mrec to run it";
        }
    }

    /// <summary>The raw recording, or null when none is set or it isn't there.</summary>
    public static string? Recording =>
        Environment.GetEnvironmentVariable("METAPHOR_RECORDING") is { Length: > 0 } path && File.Exists(path) ? path : null;
}
