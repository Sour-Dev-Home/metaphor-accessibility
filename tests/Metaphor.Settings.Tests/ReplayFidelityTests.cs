using Metaphor.Composition;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Recording;
using Metaphor.Core.Settings;
using Metaphor.Features.Menus;
using Metaphor.Replay;

namespace Metaphor.Settings.Tests;

/// <summary>What made a replay of a live F8 recording differ from the live run (#1991), each over a made-up recording of
/// the same shape: the name's stand-in, reads either side of a line, a timer's reads on another thread, the save files,
/// the archive's tables and bytes the scrubber cut.</summary>
[Trait("Category", "Unit")]
public sealed class ReplayFidelityTests
{
    private const string NameFile = """
        @MES_a
        {
        <NS>Will<NE>
        You will need a lamp.
        <WAIT>
        }
        """;

    // The name's stand-in, "<name>", has a tag's shape: the mod cleaned it out of the line and the speaker.
    [Fact]
    public void ALineHoldingTheScrubbedNameIsSaidWithItsStandIn()
    {
        var scrubber = LogScrubber.None();
        scrubber.AddName("Will");
        var recording = Saved(Record([], composed =>
        {
            composed.Events.Compiled(new MessageFileCompiled("event/e100.msg", 7, NameFile));
            composed.Events.Requested(new LineRequested(0, "MES_a"));
        }), scrubber.Scrub);

        var result = Replayer.Run(recording);

        Assert.Contains(result.Recorded, line => line.Contains("You <name> need a lamp.", StringComparison.Ordinal));
        AssertPasses(result);
    }

    [Fact]
    public void ATypedNamesStandInIsTheWordTheReplayRunsOn()
    {
        var field = RecordedReads.TypedNameStandIn(new byte[TypedNameText.Size])!;
        RecordEntry[] entries = [new(0, RecordKind.Read, "Names.TypedName", "[0]", RecordJson.Of(field))];

        var plain = Assert.Single(ReplayNames.Plain(entries));

        Assert.Equal(ReplayNames.Word, TypedNameText.Decode(RecordJson.Read<byte[]>(plain.Value!)));
        Assert.Equal("<name> is here", ReplayNames.StandIn(ReplayNames.Word + " is here"));
    }

    [Fact]
    public void TheLoadedLineWithItsOptInsIsNotExpectedOfTheReplay()
    {
        var recording = Record([], _ => { }).ToList();
        recording.Add(new(0, RecordKind.Spoken, RecordedAnnouncer.Interrupting, null,
            $"\"{LoadMessage.Loaded}, dev opt-ins: text panes\""));

        Assert.Empty(Replayer.Run(recording).Recorded);
    }

    // The backend read "not speaking", the mod spoke, and the same event read "speaking": given the last value first, the
    // replay held its line.
    [Fact]
    public void AValueThatChangedAfterALineIsNotSeenBeforeIt()
    {
        var flag = false;
        var options = With(new FlagThenLine());
        var recording = Record([new FlagThenLine()], composed => composed.Events.Shown(new LineShown(0, "0123")),
            reads => reads with
            {
                StoryFlag = _ => flag,
                KeyName = _ =>
                {
                    flag = true;
                    return null;
                },
            });

        var result = Replayer.Run(recording, options);

        Assert.Equal(["before False", "after True"], result.Said);
        AssertPasses(result);
    }

    // A timer fires on its own thread: an input the game's thread raised meanwhile is written before the timer's read.
    [Fact]
    public void ATimersReadWrittenAfterAnotherThreadsInputIsStillTheTimers()
    {
        var timers = new ReplayTimers(() => 0);
        var flag = false;
        var recording = Record([new TimedFlag()], composed =>
        {
            composed.Events.Shown(new LineShown(0, "0123"));
            flag = true;
            Assert.True(timers.Fire(nameof(ReplayFidelityTests)));
        }, reads => reads with { StoryFlag = _ => flag, Timers = timers }).ToList();
        var fired = recording.FindIndex(entry => entry.Name.StartsWith(RecordedTimers.Prefix, StringComparison.Ordinal));
        recording.Insert(fired + 1, new(recording[fired].Milliseconds, RecordKind.Input, "WindowMessage", "[132]", null));

        var result = Replayer.Run(recording, With(new TimedFlag()));

        Assert.Equal(["flag True"], result.Said);
        AssertPasses(result);
    }

    // #2019 gave the bond splash a timer, and recordings made before have none of its firings: the replay never said it.
    [Fact]
    public void ATimerTheRecordingKnowsNothingOfFiresWhenItIsDueAndIsNotProven()
    {
        var recording = Record([new TimedFlag()], composed => composed.Events.Shown(new LineShown(0, "0123")),
            reads => reads with { StoryFlag = _ => true, Timers = new ReplayTimers(() => 0) }).ToList();
        recording.Add(new(recording[^1].Milliseconds + 60_000, RecordKind.Input, "WindowMessage", "[132]", null));

        var result = Replayer.Run(recording, With(new TimedFlag()));

        Assert.Null(result.StoppedOn);
        Assert.Empty(result.Said);
        Assert.Contains("StoryFlag[5]", result.Unmatched!.Select(read => read.Read)); // What it asks for is counted too.

        recording.Insert(0, new(0, RecordKind.Read, "StoryFlag", "[5]", "true"));
        result = Replayer.Run(recording, With(new TimedFlag()));

        Assert.Equal(["flag True"], result.Said);
        Assert.Contains(result.Unmatched!, read => read.Read.StartsWith($"Timer.{nameof(ReplayFidelityTests)} (", StringComparison.Ordinal));
    }

    // The slot headers are read from the save files, which later saves overwrite: a replay must not ask the disk.
    [Fact]
    public void ASaveSlotsHeaderIsTheRecordedOneAndNeverThisMachines()
    {
        var recording = Record([new SlotReader()], composed => composed.Events.Shown(new LineShown(0, "0123")),
            reads => reads with { SaveSlots = new Slots(57) });

        var result = Replayer.Run(recording, With(new SlotReader()));
        var without = Replayer.Run([.. recording.Where(entry => entry.Name != "SaveSlots.Read")], With(new SlotReader()));

        Assert.Equal(["level 57"], result.Said);
        AssertPasses(result);
        Assert.Empty(without.Said);
        Assert.Equal("SaveSlots.Read[5]", Assert.Single(without.Unmatched!).Read);
    }

    [Fact]
    public void AReplayHasEachOptionalReadTheRecordedRunHad()
    {
        var module = new Probe(context => context.Find<IRoyalVirtues>() is not null ? "virtues" : "no virtues");
        var recording = Record([module], composed => composed.Events.Shown(new LineShown(0, "0123")),
            reads => reads with { RoyalVirtues = new NoVirtues() });

        AssertPasses(Replayer.Run(recording, With(module)));
    }

    // The hook layer loads these as the mod starts, outside the composition; a replay without them called every tutorial
    // "Tutorial" and knew no objective.
    [Fact]
    public void WithTheArchiveTheTutorialTableIsThereFromTheFirstEvent()
    {
        var bytes = new byte[0x10];
        "TUTO"u8.CopyTo(bytes);
        var module = new Probe(context => context.Tutorials.Table is null ? "no table" : "table");
        var recording = Record([module], composed => composed.Events.Shown(new LineShown(0, "0123")));

        var without = Replayer.Run(recording, With(module));
        var with = Replayer.Run(recording, With(module) with
        {
            OpenArchive = () => TestCpk.Archive(("COMMON/ui/tutorial", "TutorialIDPC.bin", bytes)),
        });

        Assert.Equal(["no table"], without.Said);
        Assert.Equal(["table"], with.Said);
    }

    // A table a feature asks for during one event is there at the next, however fast the replay runs.
    [Fact]
    public async Task ABackgroundReadEndsBeforeTheNextEntry()
    {
        var loaded = false;
        var loads = new List<Task>();
        var module = new Probe(context =>
        {
            var was = loaded;
            loads.Add(BackgroundLoad.Run(context.Background, () => { Thread.Sleep(50); loaded = true; }));
            return was ? "loaded" : "asked";
        });
        var recording = Record([module], composed =>
        {
            composed.Events.Shown(new LineShown(0, "0123"));
            composed.Events.Shown(new LineShown(0, "0123"));
        });
        // The recording's own loads end first, or a late one sets the flag after it is cleared.
        await Task.WhenAll(loads);
        loaded = false;

        Assert.Equal(["asked", "loaded"], Replayer.Run(recording, With(module)).Said);
    }

    public static TheoryData<string> Sources =>
        ["enemies", "skills", "archetypes", "equipment", "levels", "memorandum", "quests", "items", "barks"];

    [Theory]
    [MemberData(nameof(Sources))]
    public void EachTableIsReadOnTheSchedulerItIsGiven(string source)
    {
        var scheduler = new FrameScheduler();
        var opened = 0;
        Stream Open()
        {
            opened++;
            return TestCpk.Archive();
        }
        Action<string> log = _ => { };
        Action start = source switch
        {
            "enemies" => () => new EnemyTableSource(Open, log, scheduler).Start(),
            "skills" => () => new SkillCostSource(Open, log, scheduler).Start(),
            "archetypes" => () => new ArchetypeTableSource(Open, log, scheduler).Start(),
            "equipment" => () => new EquipmentTableSource(Open, log, scheduler).Start(),
            "levels" => () => new LevelExpSource(Open, log, scheduler).Start(),
            "memorandum" => () => new MemorandumBookIdSource(Open, log, scheduler).Start(),
            "quests" => () => new QuestRewardSource(Open, log, scheduler).Start(),
            "items" => () => new ItemTableSource(Open, log, scheduler).Start(),
            _ => () => new PartVoiceLengthSource(Open, log, scheduler).Clip(VoiceLanguage.English, "<PVOICE \"a\">"),
        };

        start();

        Assert.Equal(0, opened);
        scheduler.RunPending();
        Assert.Equal(1, scheduler.Ran);
        Assert.Equal(1, opened);
    }

    // A zero-filled record is a long run of As in base64, which are hex digits: the scrubber took it for a memory dump.
    [Fact]
    public void BytesComeThroughTheScrubberWhole()
    {
        var record = new byte[3000];
        record[100] = 7;
        RecordEntry[] entries = [new(0, RecordKind.Read, "UnitArchetypes.Read", "[1]", RecordJson.Of(record))];

        var read = Assert.Single(Saved(entries, LogScrubber.None().Scrub));

        Assert.Equal(record, RecordJson.Read<byte[]>(read.Value!));
        Assert.Equal(record, RecordJson.Read<byte[]>($"\"{Convert.ToBase64String(record)}\"")); // An older recording's.
    }

    [Fact]
    public void AValueThatCannotBeReadBackIsNamedAsUnmatched()
    {
        var boundary = new ReplayBoundary();
        boundary.Set(new(0, RecordKind.Read, "UnitArchetypes.Read", "[1]", "\"AAAA<memory dump, 27 bytes>\""));

        Assert.Throws<UnrecordedReadException>(() => boundary.Read<byte[]?>("UnitArchetypes.Read", "[1]", () => null));

        Assert.Equal(["UnitArchetypes.Read[1] (can't be read back)"], boundary.TakeMissing());
    }

    // Recordings made before #2008 hold a level-up's points without their values: the replay stopped at the first one, so
    // it never reached the Archetype Tree opened later.
    [Fact]
    public void AnEventThatCannotBeReadBackIsNamedAndGonePast()
    {
        var recording = Record([], composed => composed.Events.Shown(new LineShown(0, "0123"))).ToList();
        recording.Add(new(1, RecordKind.Event, RecordedEvents.Cursor, null, """
            {"Manager":5,"ClassRva":6,"Command":1,"Result":1,"Top":0,"Row":0,"Flags":71,
             "LevelUp":{"ValuesShown":true,"PointsField":0,"Member":1,"Distributing":false,"PointsLeft":null}}
            """));
        recording.Add(recording[^1] with { Milliseconds = 2 });

        var result = Replayer.Run(recording);

        Assert.Null(result.StoppedOn);
        Assert.Equal(recording.Count, result.StoppedAt);
        Assert.Contains(new UnmatchedRead("Cursor event (can't be read back: $.LevelUp)", recording.Count - 2, 2), result.Unmatched!);
        Assert.Empty(result.Faults!);
        Assert.False(DeterminismReport.Of(result).Passed);
    }

    // The Archetype Tree after a level-up, as in the F8 recordings of 2026-12-15 (#2008).
    [Fact]
    public void ATreeOpenedAfterALevelUpSaysItsLinesInTheReplay()
    {
        var result = Replayer.Run(TreeAfterALevelUp());

        Assert.Contains("Conjurer, rank 12", result.Said);
        AssertPasses(result);
    }

    // A recording made before #1995 lacks one or both of the reads every frame of the tree now makes: the character's
    // always, whether it takes input until the list's first step.
    [Theory]
    [InlineData("ArchetypeTreeView.TakesInput")]
    [InlineData("ArchetypeTreeView.Character")]
    public void ATreeWhoseReadsWereNotRecordedNamesThem(string read)
    {
        var result = Replayer.Run([.. TreeAfterALevelUp().Where(entry => entry.Name != read)]);

        Assert.Null(result.StoppedOn);
        Assert.DoesNotContain("Conjurer, rank 12", result.Said);
        Assert.Contains(
            ReplayPrinting.Lines(result, DeterminismReport.Of(result), LogScrubber.None(), said: false),
            line => line.StartsWith($"unmatched read: {read} x1,", StringComparison.Ordinal));
    }

    [Fact]
    public void AReadPastTheFirstOnesPrintedIsStillNamed()
    {
        UnmatchedRead[] unmatched =
            [.. Enumerable.Range(0, 12).Select(at => new UnmatchedRead($"Field.ReadOptIn[{at}]", at, 1)), new("UnitArchetypes.Read[1] (can't be read back)", 12, 1),
                new("ArchetypeTreeView.Character", 13, 5)];
        var result = new ReplayResult([], [], null, 14, Unmatched: unmatched);

        var printed = ReplayPrinting.Lines(result, DeterminismReport.Of(result), LogScrubber.None(), said: false);

        Assert.Equal("unmatched reads, the rest by name: Field.ReadOptIn, UnitArchetypes.Read (can't be read back), ArchetypeTreeView.Character", printed[^1]);
    }

    // Whatever the reading back throws is named, since the faults leave it out.
    [Fact]
    public void AnyExceptionFromReadingAValueBackIsNamedAsUnmatched()
    {
        var boundary = new ReplayBoundary();

        Assert.Throws<UnrecordedReadException>(() => boundary.ReadBack<Unbindable>("{}", "Made.Read"));

        Assert.Equal(["Made.Read (can't be read back)"], boundary.TakeMissing());
    }

    // A constructor parameter no member matches: the serializer throws InvalidOperationException.
    private sealed class Unbindable(int given)
    {
        public int Other => given;
    }

    private static IReadOnlyList<RecordEntry> TreeAfterALevelUp() => Record(
        [],
        composed =>
        {
            ArchetypeDetailsWiringTests.Compiled(composed, MessageSerials.ClassNames, 60,
                (ArchetypeDetailsWiringTests.Archetype - 1082, "ClassName_02_01", "Conjurer"));
            var points = new byte[LevelUpPoints.Length];
            (points[0], points[0x50], points[0x78]) = (1, LevelUpPoints.Stats, LevelUpPoints.Stats);
            composed.Cursors.Handled(new CursorInput(
                5, 6, 1, 1, 0, 0, 0x47, LevelUpPoints.ScreenClass, 5, LevelUp: LevelUpPoints.Of(points)!));
            composed.Ports.ArchetypeTreeList!.Frame(new ArchetypeDetailsWiringTests.TreeView());
            composed.Events.Resolved(new SerialResolved(ArchetypeDetailsWiringTests.Archetype, ArchetypeTreeFocus.NodeFlags));
        },
        reads => reads with { UnitArchetypes = new ArchetypeDetailsWiringTests.SecondUnitHasTheArchetype() }, testing: true);

    // A fault of its own after a missing read was taken for the read's, and the replay went on as if nothing threw.
    [Fact]
    public void AnExceptionThatIsNotTheMissingReadsStopsTheReplay()
    {
        var timers = new ReplayTimers(() => 0);
        var recording = Record([new FlagThenFault(faults: false)], composed =>
        {
            composed.Events.Shown(new LineShown(0, "0123"));
            Assert.True(timers.Fire(nameof(ReplayFidelityTests)));
        }, reads => reads with { Timers = timers }).Where(entry => entry.Name != "StoryFlag").ToList();

        var result = Replayer.Run(recording, With(new FlagThenFault(faults: true)));

        Assert.Equal($"Event {RecordedTimers.Prefix}{nameof(ReplayFidelityTests)} threw InvalidTimeZoneException", result.StoppedOn);
        Assert.Equal(1, result.UnmatchedCount);
    }

    // The same call after a gap the mod's clock measured is a screen shown again, not a repeat (CursorEvents).
    [Fact]
    public void TheCursorsGapIsMeasuredByTheModsClock()
    {
        var now = 1000L;
        var heard = 0;
        var module = new Probe(context =>
        {
            context.Cursors.Observe(new Counter(() => heard++));
            return "ready";
        });
        Record([module], composed =>
        {
            composed.Events.Shown(new LineShown(0, "0123"));
            var input = new CursorInput(1, 2, 1, 1, 0, 0, 0);
            composed.Cursors.Handled(input);
            composed.Cursors.Handled(input);
            now += CursorEvents.QuietMilliseconds;
            composed.Cursors.Handled(input);
        }, reads => reads with { Clock = () => now });

        Assert.Equal(2, heard);
    }

    // A press's stop waits 100 ms for the line it brings up, which then interrupts. A replay is there at once by the
    // real clock, so a line the game came to half a second later interrupted too.
    [Theory]
    [InlineData(50, RecordedAnnouncer.Interrupting)]
    [InlineData(500, RecordedAnnouncer.Queued)]
    public void ALineAfterAPressInterruptsByTheRecordingsTime(long later, string how)
    {
        var lines = 0;
        var module = new Probe(context =>
        {
            if (lines++ % 2 == 0)
            {
                context.Stoppable.StopBeforeNextLine();
                return null;
            }
            return "next";
        });
        var recording = Record([module], composed =>
        {
            composed.Events.Shown(new LineShown(0, "0123"));
            composed.Events.Shown(new LineShown(0, "0123"));
        }).ToList();
        var second = recording.FindLastIndex(entry => entry.Name == RecordedEvents.Shown);
        for (var at = second; at < recording.Count; at++)
        {
            var entry = recording[at] with { Milliseconds = later };
            recording[at] = entry.Kind == RecordKind.Spoken ? entry with { Name = how } : entry;
        }

        AssertPasses(Replayer.Run(recording, With(module)));
    }

    // A shown screen's handler runs every frame, but only a changed input is told and written: the answer itself is
    // recorded, so a menu held open for a second stays open in the replay.
    [Theory]
    [InlineData(true, "open open open")]
    [InlineData(false, "closed closed closed")]
    public void AScreenHeldOpenOrClosedIsTheSameInTheReplay(bool held, string answer)
    {
        var now = 1000L;
        var module = new Probe(context => string.Join(' ', new[]
        {
            context.Cursors.CalledRecently("BTL_Made@up"), context.Cursors.ManagerCalledRecently(1),
            context.Cursors.AnyCalledRecently("BTL_"),
        }.Select(open => open ? "open" : "closed")));
        var recording = Record([module], composed =>
        {
            var input = new CursorInput(1, 2, 1, 1, 0, 0, 0, "BTL_Made@up");
            composed.Cursors.Handled(input);
            for (var frame = 0; frame < 60; frame++)
            {
                now += 16;
                composed.Cursors.Handled(new CursorInput(9, 2, 1, 1, 0, frame, 0, "Other@up"));
                if (held)
                {
                    composed.Cursors.Handled(input);
                }
            }
            composed.Events.Shown(new LineShown(0, "0123"));
        }, reads => reads with { Clock = () => now });

        var result = Replayer.Run(recording, With(module));

        Assert.Equal([answer], result.Said);
        AssertPasses(result);
    }

    [Fact]
    public void AnOlderRecordingsMissingCursorAnswersAreWorkedOutButNotProven()
    {
        var module = new Probe(context => context.Cursors.CalledRecently("BTL_Made@up") ? "open" : "closed");
        var recording = Record([module], composed => composed.Events.Shown(new LineShown(0, "0123")))
            .Where(entry => entry.Name != RecordedReads.CursorCalledRead).ToList();

        var result = Replayer.Run(recording, With(module));

        Assert.Equal(["closed"], result.Said);
        Assert.Equal(1, result.UnmatchedCount);
        Assert.False(DeterminismReport.Of(result).Passed);
    }

    // A read asked before its line is answered early; the others after the line must not come with it.
    [Fact]
    public void AReadTakenEarlyLeavesTheOthersInTheirPlace()
    {
        var boundary = new ReplayBoundary();
        boundary.Arrange([[], [Read("A", 5), Read("F", 1)], [Read("F", 2)]]);

        Assert.Equal(5, Ask("A"));
        boundary.Spoke();
        Assert.Equal(1, Ask("F"));
        boundary.Spoke();
        Assert.Equal(2, Ask("F"));

        int Ask(string name) => boundary.Read(name, null, () => 0);
        static RecordEntry Read(string name, int value) => new(0, RecordKind.Read, name, null, RecordJson.Of(value));
    }

    // The mod's events keep a feature's fault from the others and a replay has no log: nothing else would show it.
    [Fact]
    public void AFaultTheModsEventsGuardIsReportedAndDoesNotPass()
    {
        var recording = Record([], composed => composed.Events.Shown(new LineShown(0, "0123")));

        var report = DeterminismReport.Of(Replayer.Run(
            recording, With(new Probe(_ => throw new InvalidTimeZoneException("a fault of the feature's own")))));

        Assert.False(report.Passed);
        Assert.Contains("1 exceptions in features (1 different)", report.Summary, StringComparison.Ordinal);
        Assert.Contains(nameof(InvalidTimeZoneException), report.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void ARecordingWithNothingToReplayDoesNotPass() =>
        Assert.False(DeterminismReport.Of(Replayer.Run(Record([], _ => { }))).Passed);

    // A short name cut out of base64 leaves letters that decode to other bytes, once its stand-in is base64 too.
    [Fact]
    public void BytesANameWasCutFromAreNeverReadAsOthers()
    {
        RecordEntry[] entries = [new(0, RecordKind.Read, "UnitArchetypes.Read", "[1]", "\"AB+<name>/BCDEFGH\"")];
        var boundary = new ReplayBoundary();
        boundary.Set(Assert.Single(ReplayNames.Plain(entries)));

        Assert.Throws<UnrecordedReadException>(() => boundary.Read<byte[]?>("UnitArchetypes.Read", "[1]", () => null));
    }

    internal static ReplayOptions With(params IFeatureModule[] modules) =>
        new() { Modules = () => [.. modules, .. FeatureModules.Create()] };

    private static void AssertPasses(ReplayResult result)
    {
        var report = DeterminismReport.Of(result);
        Assert.True(report.Passed, report.Summary);
        Assert.NotEmpty(result.Said);
    }

    private static IReadOnlyList<RecordEntry> Saved(IReadOnlyList<RecordEntry> entries, Func<string, string> scrub)
    {
        using var stream = new MemoryStream();
        RecordingFile.Write(stream, entries, scrub);
        stream.Position = 0;
        return RecordingFile.Read(stream);
    }

    internal static IReadOnlyList<RecordEntry> Record(
        IReadOnlyList<IFeatureModule> extra, Action<ComposedMod> play, Func<GameReads, GameReads>? change = null,
        string? modFolder = null, bool testing = false)
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        var stoppable = new StoppableAnnouncer(new RecordedAnnouncer(new SilentAnnouncer(), recorder), () => { });
        IReadOnlyList<IFeatureModule> modules = [.. extra, .. FeatureModules.Create()];
        var settings = new SettingsReloader(stoppable, SettingCatalogue.From(modules), _ => { }, testing)
        {
            Applied = (how, text) => recorder.Note(RecordKind.Settings, how, text),
        };
        settings.Load("{}");
        var reads = FakeReads.Make() with { Clock = () => 1000 };
        var composed = ModComposition.Compose(
            modules, change is null ? reads : change(reads), stoppable, new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: modFolder ?? Path.Combine(Path.GetTempPath(), "metaphor-replay-test-no-such-folder"), recorder: recorder);
        play(composed);
        return recorder.Snapshot();
    }

    // Says what it is asked as each line is shown.
    private abstract class OnLine : IFeatureModule, ILineShownObserver
    {
        protected FeatureContext Context { get; private set; } = null!;

        public IEnumerable<Enum> Settings => [];

        public void Register(FeatureContext context)
        {
            Context = context;
            context.Events.ObserveShownLines(this);
        }

        public abstract void Observe(LineShown line);

        protected void Say(string text) => Context.Announcer.Announce(new Announcement(text, false));
    }

    private sealed class Probe(Func<FeatureContext, string?> ask) : OnLine
    {
        public override void Observe(LineShown line)
        {
            if (ask(Context) is { } text)
            {
                Say(text);
            }
        }
    }

    // The key name's read turns the flag on in the recorded run, as the line does the backend's "speaking".
    private sealed class FlagThenLine : OnLine
    {
        public override void Observe(LineShown line)
        {
            Say($"before {Context.StoryFlag(5)}");
            _ = Context.KeyName(1);
            Say($"after {Context.StoryFlag(5)}");
        }
    }

    private sealed class TimedFlag : OnLine
    {
        private ITimer? timer;

        public override void Observe(LineShown line) => timer = Context.Time.CreateTimer(
            _ => Say($"flag {Context.StoryFlag(5)}"), null, TimeSpan.Zero, Timeout.InfiniteTimeSpan);
    }

    private sealed class SlotReader : OnLine
    {
        public override void Observe(LineShown line) =>
            Say($"level {Context.Find<ISaveSlotHeaders>()!.Read(5)?.Level}");
    }

    private sealed class FlagThenFault(bool faults) : OnLine
    {
        private ITimer? timer;

        // On a timer: the mod's events guard each observer, so its fault wouldn't reach the replay.
        public override void Observe(LineShown line) =>
            timer = Context.Time.CreateTimer(_ => Ask(), null, TimeSpan.Zero, Timeout.InfiniteTimeSpan);

        private void Ask()
        {
            try
            {
                _ = Context.StoryFlag(5);
            }
            catch (UnrecordedReadException)
            {
            }
            if (faults)
            {
                throw new InvalidTimeZoneException("a fault of the feature's own");
            }
        }
    }

    private sealed class Slots(int level) : ISaveSlotHeaders
    {
        public SaveSlotHeader? Read(int slot) => new(5, 0, 3, 60) { Level = level };
    }

    private sealed class NoVirtues : IRoyalVirtues
    {
        public bool ScreenOpen() => false;

        public int? Points(int virtue) => null;

        public int? Threshold(int virtue, int stage) => null;
    }

    private sealed class Counter(Action heard) : ICursorObserver
    {
        public void Observe(CursorInput input) => heard();
    }
}
