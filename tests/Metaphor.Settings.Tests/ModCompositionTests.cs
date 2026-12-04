using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Logging;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Dialogue;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;
using Metaphor.Features.Updates;

namespace Metaphor.Settings.Tests;

/// <summary>The plain composition (ADR 0026, #726): the whole mod composed over fake game reads, with no game and no
/// hook layer. Made-up reads only.</summary>
[Trait("Category", "Unit")]
public sealed class ModCompositionTests
{
    [Fact]
    public void TheModuleListKeepsItsOrder() =>
        Assert.Equal(
            [typeof(MenusModule), typeof(BattleModule), typeof(DialogueModule), typeof(NameEntryModule),
                typeof(FieldModule), typeof(UpdatesModule)],
            FeatureModules.Create().Select(module => module.GetType()));

    [Fact]
    public void ComposedOverFakeReadsEveryPortTheHooksCallOnIsProvided()
    {
        var composed = Compose(new RecordingAnnouncer());
        var context = composed.Context;

        Assert.NotNull(context.Find<TravelMapDestination>());
        Assert.NotNull(context.Find<FieldMapName>());
        Assert.NotNull(context.Find<TutorialPopups>());
        Assert.NotNull(context.Find<IBattleHitObserver>());
        Assert.NotNull(context.Find<IBattleEnemyObserver>());
        Assert.NotNull(context.Find<IBattleTargetObserver>());
        Assert.NotNull(context.Find<BattleBanners>());
        Assert.NotNull(context.Find<NameEntrySpeech>());
        Assert.NotEmpty(context.Controls);
        Assert.NotEmpty(context.Keys);
        Assert.Same(context.Find<IFieldReads>(), composed.Field);
    }

    [Fact]
    public void ADialogueLineTheHooksReportIsSpokenAndKeptInTheHistory()
    {
        var announcer = new RecordingAnnouncer();
        var composed = Compose(announcer);

        composed.Events.Compiled(new MessageFileCompiled("event/e100.msg", 7, """
            @MES_a
            {
            <NS>Ada<NE>
            The gate is open.
            <WAIT>
            }
            """));
        composed.Events.Requested(new LineRequested(0, "MES_a"));

        Assert.Contains(announcer.Said, said => said.Text.Contains("The gate is open.", StringComparison.Ordinal));
    }

    [Fact]
    public void ANewConditionIsNamedFromTheGamesConditionFile()
    {
        var announcer = new RecordingAnnouncer();
        var units = new OneEnemy();
        var composed = Compose(announcer, settingsFile: """{"speech":{"battleConditions":true}}""", units: units);
        var file = string.Concat(Enumerable.Range(0, 14).Select(n => $"@BadStatus_{n}\n{{\nTest Condition {n}\n}}\n\n"));
        composed.Events.Compiled(new MessageFileCompiled($"EN/{GameTerms.ConditionFile}", 9, file));

        composed.Context.Find<IBattleEnemyObserver>()!.Enemies(0x5000, [OneEnemy.Record]);
        units.Bits = 0x1;
        composed.Context.Find<IBattleHitObserver>()!.Observe(
            new BattleHit(OneEnemy.Record, -10, 50, 1, BattleSide.Enemy, HpMax: 60));

        Assert.Contains(announcer.Said, said => said.Text.EndsWith(", Test Condition 0", StringComparison.Ordinal));
    }

    // #1326: the features speak through the speech policy, which decides by kind only while speech.policy is on.
    [Theory]
    [InlineData("""{"speech":{"policy":true}}""", false)]
    [InlineData("""{"speech":{"policy":false}}""", true)]
    public void TheFeaturesSpeakThroughTheSpeechPolicy(string settingsFile, bool interrupts)
    {
        var announcer = new RecordingAnnouncer();
        var composed = Compose(announcer, settingsFile: settingsFile);

        composed.Context.Announcer.Announce(new Announcement("Door, in reach", Interrupt: true)
        {
            Kind = SpeechKind.Callout,
        });

        Assert.Equal(interrupts, Assert.Single(announcer.Said).Interrupt);
    }

    // #192: with a date to read and the testing setting on, the field's input reads say it once free roam starts.
    [Theory]
    [InlineData("""{"field":{"hudDate":true}}""", true)]
    [InlineData("""{"field":{"hudDate":false}}""", false)]
    public void TheHudDateIsSaidOnAnInputReadWhileItsSettingIsOn(string settingsFile, bool said)
    {
        var announcer = new RecordingAnnouncer();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load(settingsFile);
        var composed = ModComposition.Compose(
            modules, FakeReads.Make(field: new RoamingField()) with { Calendar = new SecondOfJune() },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));

        foreach (var controls in composed.Context.Controls)
        {
            controls.Keys([]);
        }

        Assert.Equal(said, announcer.Said.Any(line => line.Text.Contains("month 6, day 2", StringComparison.Ordinal)));
    }

    private sealed class SecondOfJune : Metaphor.Core.IGameCalendar
    {
        public Metaphor.Core.GameDate? Today() => Metaphor.Core.GameDate.From(1, 1, 3);
    }

    private sealed class RoamingField : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => null;

        public int? MapId() => null;

        public FieldPose? ReadPose() => null;
    }

    // #1413: each stop reaches the mod's log with its cause, so a session's cut line can be traced.
    [Fact]
    public void EachStopIsWrittenToTheModsLog()
    {
        var modules = FeatureModules.Create();
        var announcer = new RecordingAnnouncer();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("{}");
        var stoppable = new StoppableAnnouncer(announcer, () => { });
        var console = new List<string>();
        ModComposition.Compose(
            modules, FakeReads.Make(), stoppable, new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"),
            modLog: new ModLog(console.Add, null, LogScrubber.None()));

        stoppable.StopAll();

        Assert.Contains("speech: stop: stop key", console);
    }

    // #1462: every line said and every press reach the speech timing log in the mod's folder, a typed name as the
    // log's stand-in, and the line's context from the game's reads.
    [Fact]
    public void SpeechAndPressesReachTheTimingLogWithTheTypedNameAsItsStandIn()
    {
        var folder = Directory.CreateTempSubdirectory("metaphor-speech-timing-").FullName;
        try
        {
            var modules = FeatureModules.Create();
            var announcer = new RecordingAnnouncer();
            var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
            settings.Load("{}");
            var scrubber = LogScrubber.None();
            scrubber.AddName("Leonhart");
            var composed = ModComposition.Compose(
                modules, FakeReads.Make(field: new RoamingField()), new StoppableAnnouncer(announcer, () => { }),
                new SilentCuePlayer(), settings, report: null, log: null, modFolder: folder,
                modLog: new ModLog(_ => { }, null, scrubber));

            composed.Context.Announcer.Announce(new Announcement("Leonhart, in reach", Interrupt: false) { Kind = SpeechKind.Callout });
            foreach (var controls in composed.Context.Controls)
            {
                controls.Keys([13]);
            }
            composed.SpeechTiming.Dispose();

            var log = File.ReadAllText(Path.Combine(folder, SpeechTiming.FileName));
            Assert.DoesNotContain("Leonhart", log, StringComparison.Ordinal);
            Assert.Matches(@"queued id=1 ctx=field kind=Callout .* text=""<name>, in reach""", log);
            Assert.Matches(@"started id=1 mode=queue", log);
            Assert.Matches(@"\d+ press n=1", log);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    internal static ComposedMod Compose(
        IAnnouncer announcer, ICuePlayer? cues = null, string? settingsFile = null, IBattleUnits? units = null,
        IGameNameMemory? names = null)
    {
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load(settingsFile ?? "{}");
        return ModComposition.Compose(
            modules, FakeReads.Make(names: names) with { BattleUnits = units },
            new StoppableAnnouncer(announcer, () => { }),
            cues ?? new SilentCuePlayer(),
            settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
    }

    // One enemy record whose condition word the test sets.
    private sealed class OneEnemy : IBattleUnits
    {
        public const long Record = 0xa0;

        public int Bits { get; set; }

        public int? Hp(long record) => null;

        public int? Mp(long record) => null;

        public int? Conditions(long record) => record == Record ? Bits : null;
    }
}

/// <summary>Game reads with nothing behind them: no battle, no field, no names.</summary>
internal static class FakeReads
{
    public static GameReads Make(
        IBattleScene? scene = null, IFieldReads? field = null, IBattleParty? party = null,
        IGameNameMemory? names = null) =>
        new()
        {
            Names = names ?? new NoNames(),
            BattleParty = party ?? new NoParty(),
            BattleScene = scene ?? new NoBattle(),
            Field = _ => field ?? new NoField(),
            MissionRows = new MissionRows(() => null),
            GameDevice = () => null,
            VoiceLanguage = () => VoiceLanguage.Unknown,
            StoryFlag = _ => null,
            OpenArchive = () => throw new FileNotFoundException("no archive in a test"),
        };

    private sealed class NoNames : IGameNameMemory
    {
        public byte[]? CharacterEntry(int character) => null;

        public int? FollowerCharacter(int follower) => null;

        public bool? StoryFlag(int flag) => null;

        public byte[]? TypedName(TypedName name) => null;
    }

    private sealed class NoParty : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members() => [];
    }

    private sealed class NoBattle : IBattleScene
    {
        public bool InBattle() => false;
    }

    private sealed class NoField : IFieldReads
    {
        public bool InFreeRoam() => false;

        public FieldView? Read() => null;

        public int? MapId() => null;

        public FieldPose? ReadPose() => null;
    }
}
