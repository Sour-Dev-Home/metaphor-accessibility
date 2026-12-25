using Metaphor.Composition;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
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

    // #2240: the quest list hands its highlighted quest to the field's follow key, and the field follows it.
    [Fact]
    public void TheQuestListsFocusReachesTheFieldsFollowKey()
    {
        var context = Compose(new RecordingAnnouncer()).Context;

        Assert.IsType<QuestFocus>(context.Find<IQuestListFocus>());
        Assert.NotNull(context.Find<FollowedQuest>());
    }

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
    public void TheFollowerRanksTheHooksReadAreProvided()
    {
        var ranks = new NoRanks();
        var composed = Compose(new RecordingAnnouncer(), ranks: ranks);

        Assert.Same(ranks, composed.Context.Find<IFollowerRanks>());
    }

    // #1598: the probes' reads the hook layer hands over are what the field module finds; none, none found.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ThePlaythroughProbeReadsAreProvidedOnlyWhenTheHooksGaveThem(bool given)
    {
        var probes = given ? new NoProbeReads() : null;
        var modules = FeatureModules.Create();
        var announcer = new RecordingAnnouncer();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("{}");

        var composed = ModComposition.Compose(
            modules, FakeReads.Make() with { PlaythroughProbes = probes }, new StoppableAnnouncer(announcer, () => { }),
            new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));

        Assert.Same(probes, composed.Context.Find<Core.Logging.IPlaythroughProbeReads>());
    }

    [Fact]
    public void ThePickupTakenReadReachesTheFeatures()
    {
        var modules = FeatureModules.Create();
        var announcer = new RecordingAnnouncer();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("{}");

        var composed = ModComposition.Compose(
            modules, FakeReads.Make() with { PickupTaken = bit => bit == 295 },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));

        Assert.True(composed.Context.PickupTaken(295));
        Assert.False(composed.Context.PickupTaken(294));
    }

    [Fact]
    public void TheQuestStateReadReachesTheFeatures()
    {
        // #2421: the side dungeons' guide asks whether their quest is accepted.
        var modules = FeatureModules.Create();
        var announcer = new RecordingAnnouncer();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("{}");

        var composed = ModComposition.Compose(
            modules, FakeReads.Make() with { QuestState = id => id == 5 ? 2 : null },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));

        Assert.Equal(2, composed.Context.QuestState(5));
        Assert.Null(composed.Context.QuestState(6));
    }

    [Fact]
    public void TheDisplayModeReadReachesTheFeatures()
    {
        // #2464: the Display page's Resolution says the mode its index picks.
        var modules = FeatureModules.Create();
        var announcer = new RecordingAnnouncer();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("{}");

        var composed = ModComposition.Compose(
            modules, FakeReads.Make() with { DisplayMode = index => index == 3 ? new DisplayMode(1234, 567) : null },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));

        Assert.Equal(new DisplayMode(1234, 567), composed.Context.DisplayMode(3));
        Assert.Null(composed.Context.DisplayMode(4));
    }

    // #1178: the movie subtitles compare the voice with the text language the hooks read.
    [Fact]
    public void TheTextLanguageReadReachesTheFeatures()
    {
        var modules = FeatureModules.Create();
        var announcer = new RecordingAnnouncer();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("{}");

        var composed = ModComposition.Compose(
            modules, FakeReads.Make() with { TextLanguage = () => TextLanguage.Japanese },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));

        Assert.Equal(TextLanguage.Japanese, composed.Context.TextLanguage());
    }

    private sealed class NoProbeReads : Core.Logging.IPlaythroughProbeReads
    {
        public byte[]? StoryFlags() => null;

        public byte[]? QuestRecords() => null;

        public Core.Logging.BgmState? Bgm() => null;
    }

    // The menus hand the provided ranks to the Followers list: a row fetched as Gallica (follower 1, CharaName serial 21
    // on build 548ddc95) says her rank. Made-up text; the labels are the game's.
    [Fact]
    public void TheFollowersListSaysTheRankTheHooksRead()
    {
        var announcer = new RecordingAnnouncer();
        var composed = Compose(announcer, ranks: new OneRank(Follower: 1, Rank: 8));
        // The files hold as many messages as the build's serial ranges: 122 names, 18 archetypes.
        var names = Enumerable.Range(0, 122).Select(at => at == 21 ? Entry("CharaName_PC11_Gallica", "Ann")
            : Entry($"CharaName_X{at:000}", "x"));
        var archetypes = Enumerable.Range(0, 18).Select(at => Entry($"ATCategoryName_{at:00}", at == 1 ? "Mage" : "y"));
        composed.Events.Compiled(new MessageFileCompiled("EN/message/CharaName.msg", 1, string.Join("\n\n", names)));
        composed.Events.Compiled(new MessageFileCompiled("EN/message/ATCategoryName.msg", 2,
            string.Join("\n\n", archetypes)));
        composed.Events.Resolved(new SerialResolved(21, FollowerFocus.NameFlags));
        composed.Events.Resolved(new SerialResolved(9442, FollowerFocus.ArchetypeFlags));
        composed.Screens.MenusRead(open: true);
        var input = new CursorInput(0xa0, ClassRva: 0x100, 0x1, Result: 1, Top: 0, Row: 0, Flags: 0x66,
            FollowerFocus.List.ScreenClass, Count: 1);
        composed.Cursors.Handled(input);

        Assert.Contains("Ann, Mage, rank 8, 1 of 1", announcer.Said.Select(said => said.Text));
    }

    // The dialogue hands the provided rows to the message log (#685): its focused row says its speaker and words.
    [Fact]
    public void TheMessageLogSaysTheRowTheHooksRead()
    {
        var announcer = new RecordingAnnouncer();
        var composed = Compose(
            announcer, settingsFile: """{"speech":{"messageLog":true}}""", logRows: new OneLogRow(28, "Ada", "Off we go."));
        composed.Cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, 0x1, Result: 1, Top: 28, Row: 0, Flags: 0x47,
            MessageLogFocus.ScreenClass, Count: 29));

        Assert.Contains("Message log, Ada: Off we go. 29 of 29", announcer.Said.Select(said => said.Text));
    }

    // #1454: the story titles' file is kept by position, so the Story list says the title at the row's.
    [Fact]
    public void TheStoryListSaysTheTitleTheGameCompiled()
    {
        var announcer = new RecordingAnnouncer();
        // The menu-keys tip is heard already: saying it writes the settings file, which this test has none of.
        var composed = Compose(announcer, settingsFile: """{"speech":{"storyList":true},"tipsHeard":["menu-keys"]}""");
        var titles = string.Join("\n\n", Enumerable.Range(0, 46).Select(n => Entry($"Made_Title_{n}", $"Made title {n}")));
        composed.Events.Compiled(new MessageFileCompiled("EN/message/system/System_Story_1.msg", 111, titles));
        composed.Screens.MenusRead(open: true);

        composed.Cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, 0x1, Result: 1, Top: 7, Row: 34, Flags: 0x46,
            StoryListFocus.Screen.ScreenClass, Count: 42));

        Assert.Contains("Story, Made title 41, 42 of 42", announcer.Said.Select(said => said.Text));
    }

    private sealed record OneLogRow(int Index, string Speaker, string Text) : IMessageLogRows
    {
        public MessageLogRow? RowAt(long manager, int index) => index == Index ? new(Speaker, Text) : null;
    }

    private static string Entry(string label, string text) => $"//--------\n@{label}\n{{\n{text}\n<WAIT>\n}}";

    private sealed class NoRanks : IFollowerRanks
    {
        public int? RankOf(int follower) => null;
    }

    private sealed record OneRank(int Follower, int Rank) : IFollowerRanks
    {
        public int? RankOf(int follower) => follower == Follower ? Rank : null;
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

    // #1952: a choice the scripts ask for by number is looked up in the file compiled under its id, and spoken as the
    // choices asked for by label are.
    [Fact]
    public void AChoiceTheHooksReportByNumberSpeaksItsPrompt()
    {
        var announcer = new RecordingAnnouncer();
        var composed = Compose(announcer);

        composed.Events.Compiled(new MessageFileCompiled("message/field/a.msg", 57, """
            @MES_a_000
            {
            <NS>Ada<NE>
            Which one will it be?
            <WAIT>
            }

            @MES_a_001 SEL 0
            {
            Left
            Right
            <WAIT>
            }
            """));
        composed.Events.ChoiceOpenedById(new ChoiceRequestedById(0, 57, 0, 1));

        Assert.Contains(announcer.Said, said => said.Text.Contains("Which one will it be?", StringComparison.Ordinal));
    }

    [Fact]
    public void ANewConditionIsNamedFromTheGamesConditionFile()
    {
        var announcer = new RecordingAnnouncer();
        var units = new OneEnemy();
        var composed = Compose(announcer, settingsFile: """{"speech":{"battleConditions":true,"battleActionLines":false}}""", units: units);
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

    // #1917: with the Royal Virtues screen up and its testing setting on, an input read says it.
    [Theory]
    [InlineData("""{"speech":{"royalVirtues":true}}""", true)]
    [InlineData("""{"speech":{"royalVirtues":false}}""", false)]
    public void TheRoyalVirtuesScreenIsSaidOnAnInputReadWhileItsSettingIsOn(string settingsFile, bool said)
    {
        var announcer = new RecordingAnnouncer();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load(settingsFile);
        var composed = ModComposition.Compose(
            modules, FakeReads.Make() with { RoyalVirtues = new OpenVirtues() },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));

        foreach (var controls in composed.Context.Controls)
        {
            controls.Keys([]);
        }

        Assert.Equal(said, announcer.Said.Any(line => line.Text.StartsWith("Royal Virtues. virtue 1 2", StringComparison.Ordinal)));
    }

    // #2025: through the composed mod, the area map's line has the name the game fetched and Cancel's live key.
    [Theory]
    [InlineData("""{"speech":{"areaMap":true}}""", true)]
    [InlineData("""{"speech":{"areaMap":false}}""", false)]
    public void TheAreaMapsWholeLineIsSaidWhileItsSettingIsOn(string settingsFile, bool said)
    {
        var announcer = new RecordingAnnouncer();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load(settingsFile);
        var bindings = new Dictionary<int, ActionBinding> { [4] = new(0x2000, 0, 0x20), [5] = new(0x1000, 0, 0x51) };
        var composed = ModComposition.Compose(
            modules, FakeReads.Make() with
            {
                AreaMap = new OpenMap(),
                ActionBindings = () => bindings,
                GameDevice = () => 2,
            },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));

        composed.Events.Compiled(new MessageFileCompiled("EN/message/MapName.msg", 4, string.Join(
            "\n\n", Enumerable.Range(0, 539).Select(n => $"@MapName_{n}\n{{\nPlace {n}\n<WAIT>\n}}"))));
        foreach (var controls in composed.Context.Controls)
        {
            controls.Keys([]);
        }
        composed.Events.Resolved(new SerialResolved(545, 6));

        Assert.Equal(said, announcer.Said.Any(line => line.Text == "Map. Place 2. Press Q to close."));
    }

    private sealed class OpenMap : Metaphor.Core.Menus.IAreaMap
    {
        public bool Open() => true;
    }

    private sealed class OpenVirtues : Metaphor.Core.Menus.IRoyalVirtues
    {
        public bool ScreenOpen() => true;

        public int? Points(int virtue) => 12;

        public int? Threshold(int virtue, int stage) => 10 * (stage + 1);
    }

    private sealed class SecondOfJune : Metaphor.Core.IGameCalendar
    {
        public Metaphor.Core.GameDate? Today() => Metaphor.Core.GameDate.From(1, 1, 3);

        public int? DaysLeft() => null;

        public int? Weather() => null;
    }

    private sealed class RoamingField : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => null;

        public int? MapId() => null;

        public FieldPose? ReadPose() => null;
    }

    // #1091: with the voice hold on, a voice the key reads saw start holds a status line until a stop drops it; with it
    // off, or no line up to read, the line is said at once.
    [Theory]
    [InlineData(true, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    public void AStatusLineWaitsForAVoiceTheKeyReadsSaw(bool holdOn, bool lineUp, bool said)
    {
        var modules = FeatureModules.Create();
        var announcer = new RecordingAnnouncer();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load(holdOn
            ? """{"speech":{"policy":true,"voiceHold":true}}"""
            : """{"speech":{"policy":true,"voiceHold":false}}""");
        var stoppable = new StoppableAnnouncer(announcer, () => { });
        var sample = new VoiceSample(false, 0f);
        var composed = ModComposition.Compose(
            modules, FakeReads.Make() with { Voice = () => lineUp ? sample : null }, stoppable, new SilentCuePlayer(),
            settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        foreach (var controls in composed.Context.Controls)
        {
            controls.Keys([]);
        }
        sample = new VoiceSample(true, 30f); // A voice starts: the next keys read sees it.
        foreach (var controls in composed.Context.Controls)
        {
            controls.Keys([]);
        }

        composed.Context.Announcer.Announce(new Announcement("Grand Trad", Interrupt: false) { Kind = SpeechKind.Status });

        Assert.Equal(said, announcer.Said.Any(line => line.Text == "Grand Trad"));
        stoppable.StopAll();
        sample = new VoiceSample(false, 0f);
        composed.Context.Announcer.Announce(new Announcement("Dialogue", Interrupt: true) { Kind = SpeechKind.Dialogue });
        Assert.Equal(said ? 1 : 0, announcer.Said.Count(line => line.Text == "Grand Trad"));
    }

    // #1091: the shown line's VOICE tag bounds the voice hold: a voice start on a line without a clip holds nothing, and
    // one on a voiced line (here an event clip, whose length word stands) holds.
    [Theory]
    [InlineData("""<VOICE "v_e00_002_001_01">Wake up.""", false)]
    [InlineData("Wake up.", true)]
    public void TheShownLinesClipDecidesTheHold(string text, bool said)
    {
        var modules = FeatureModules.Create();
        var announcer = new RecordingAnnouncer();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("""{"speech":{"policy":true,"voiceHold":true}}""");
        var stoppable = new StoppableAnnouncer(announcer, () => { });
        var sample = new VoiceSample(false, 0f);
        var composed = ModComposition.Compose(
            modules, FakeReads.Make() with { Voice = () => sample }, stoppable, new SilentCuePlayer(),
            settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        composed.Events.Compiled(new MessageFileCompiled("EN/message/event/e00.msg", 1, $"@MES_w\n{{\n{text}\n<WAIT>\n}}"));
        foreach (var controls in composed.Context.Controls)
        {
            controls.Keys([]);
        }
        composed.Events.Shown(new LineShown(0, MessageLibrary.LabelHash("MES_w")));
        sample = new VoiceSample(true, 5f);
        foreach (var controls in composed.Context.Controls)
        {
            controls.Keys([]);
        }

        // A notice, not a status line: the shown line starts a scene, which holds status lines too (#1705).
        composed.Context.Announcer.Announce(new Announcement("Grand Trad", Interrupt: false) { Kind = SpeechKind.Notice });

        Assert.Equal(said, announcer.Said.Any(line => line.Text == "Grand Trad"));
        stoppable.StopAll();
    }

    // #1705: behind the policy, a status line after a dialogue line waits for the scene to end; a stop drops it.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AStatusLineWaitsForTheSceneAndAStopDropsIt(bool holdOn, bool said)
    {
        var modules = FeatureModules.Create();
        var announcer = new RecordingAnnouncer();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load(holdOn
            ? """{"speech":{"policy":true,"voiceHold":true}}"""
            : """{"speech":{"policy":true,"voiceHold":false}}""");
        var stoppable = new StoppableAnnouncer(announcer, () => { });
        var composed = ModComposition.Compose(
            modules, FakeReads.Make(), stoppable, new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        var told = 0;
        composed.Context.Announcer.Announce(new Announcement("Line one", Interrupt: true) { Kind = SpeechKind.Dialogue });

        composed.Context.Announcer.Announce(
            StatusLine.Of("Grand Trad", StatusLine.Area, lasting: true) with { OnDropped = () => told++ });

        Assert.Equal(said, announcer.Said.Any(line => line.Text == "Grand Trad"));
        stoppable.StopAll();
        Assert.Equal(said ? 0 : 1, told);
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

    // #2502: lines the screen reader takes but doesn't speak play their own cue, outside any feature's setting and with
    // the log's folder missing; only NVDA, the reader the rule was set from, counts.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnspokenLinesPlayTheirWarningAndOnlyOnNvda(bool nvda)
    {
        var modules = FeatureModules.Create();
        var announcer = new RecordingAnnouncer();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("{}");
        var cues = new OneShotCues();
        var composed = ModComposition.Compose(
            modules, FakeReads.Make(), new StoppableAnnouncer(announcer, () => { }, new ReaderProgress(nvda)), cues,
            settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));

        composed.SpeechTiming.Unspoken();

        Assert.Equal([Cue.LinesNotSpoken], cues.Played);
        Assert.Equal(nvda, composed.SpeechTiming.UnspokenApplies());
    }

    private sealed class ReaderProgress(bool nvda) : ISpeechProgress
    {
        public long Cuts => 0;

        public bool EstimatesEnd => nvda;

        public bool? IsSpeaking() => false;
    }

    private sealed class OneShotCues : ICuePlayer
    {
        public List<Cue> Played { get; } = [];

        public void Play(Cue cue) => Played.Add(cue);

        public void Play(Cue cue, double pan) => Played.Add(cue);

        public void Hold(ToneChannel channel, HeldTone tone)
        {
        }

        public void Silence(ToneChannel channel)
        {
        }
    }

    [Fact]
    public void TheBoundKeysReadTheGamesLiveBindings()
    {
        // #1504, #1506: Confirm (input action 4) rebound to Enter in the game's map.
        var live = new Dictionary<int, ActionBinding> { [4] = new(0x4000, 1, 0x0D) };
        var composed = ComposeOver(
            FakeReads.Make() with { ActionBindings = () => live, KeyName = code => code == 0x0D ? "Enter" : null },
            "{}");

        Assert.Equal("Enter", composed.Context.BoundKeys.Name(GameActions.Confirm));
    }

    [Fact]
    public void BeforeAnyPressAButtonIconNamesNoDevice()
    {
        // #1508: no pad button named before the first press; the pad's press names it after.
        var composed = ComposeOver(FakeReads.Make(), """{"speech":{"termNames":true,"buttonNames":true}}""");

        Assert.Contains("button", composed.Context.Cleaner.Clean("Press <PAD_ICON 1> now."), StringComparison.Ordinal);

        composed.LastDevice.Pad(0x4000);
        Assert.Contains("R3", composed.Context.Cleaner.Clean("Press <PAD_ICON 1> now."), StringComparison.Ordinal);
    }

    [Fact]
    public void TheComposedCleanerSaysAPadButtonWithoutItsMarks()
    {
        // #2134: the marks around a button's name are the composed rules' to remove.
        var composed = ComposeOver(FakeReads.Make(), """{"speech":{"termNames":true,"buttonNames":true}}""");
        composed.LastDevice.Pad(0x4000);

        Assert.Equal("Press R3 now.", composed.Context.Cleaner.Clean("Press <PAD_ICON 1> now."));
        Assert.Equal("the Main Menu", composed.Context.Cleaner.Clean("the <PAD_ICON 15> Main Menu"));
    }

    [Fact]
    public void AnAttributeTagSaysTheAttributeInTheMessageVariableTheHooksRead()
    {
        // #108: <ATTRIBUTE 65534 2> is message variable slot 1's position in the attribute file.
        var composed = ComposeOver(
            FakeReads.Make() with { MessageNumber = slot => slot == 1 ? 3 : null },
            """{"speech":{"termNames":true,"moreTermNames":true}}""");
        var file = string.Concat(Enumerable.Range(0, 22).Select(n => $"@AttributeName_{n}\n{{\nTest Attribute {n}\n}}\n\n"));
        composed.Events.Compiled(new MessageFileCompiled($"EN/{GameTerms.AttributeFile}", 9, file));

        Assert.Equal("Now weak to Test Attribute 3!", composed.Context.Cleaner.Clean("Now weak to <ATTRIBUTE 65534 2>!"));
    }

    [Fact]
    public void APromptAndALineSayTheMessageVariablesHeldAsTheyAreAskedFor()
    {
        // #1974: the labels and slots of the 2026-12-15 session: a question with an archetype's number and a price, then
        // a system line with the archetype's serial. The question is spoken once, with the values it opened with.
        int?[] numbers = [2, 500];
        int? serial = null;
        var announcer = new RecordingAnnouncer();
        var composed = ComposeOver(
            FakeReads.Make() with
            {
                MessageNumber = slot => slot < numbers.Length ? numbers[slot] : null,
                MessageSerial = slot => slot == 0 ? serial : null,
            },
            "{}", announcer);
        var classes = string.Concat(Enumerable.Range(0, 60).Select(n => $"@ClassName_{n}\n{{\nArch{n}\n}}\n\n"));
        composed.Events.Compiled(new MessageFileCompiled($"EN/{MessageSerials.ClassNames}", 5, classes));
        composed.Events.Compiled(new MessageFileCompiled(
            "EN/message/field/test.msg", 144,
            "@Q\n{\n<V 1> MAG for the <CLASS 65535 0>?\n}\n\n@C SEL 0\n{\nPay <V 1>\nNo\n}\n\n" +
            "@Got\n{\nThe <CLASS 65535 0> Archetype woke!\n}\n"));

        composed.Events.ChoiceOpened(new ChoiceRequested(0, "Q", "C"));
        numbers = [null, 70];
        composed.Events.Shown(new LineShown(0, MessageLibrary.LabelHash("Q")));
        composed.Cursors.Handled(new CursorInput(0xc0, ClassRva: 0x100, 0x1, Result: 1, Top: 0, Row: 0, Flags: 0x46));
        serial = 1082 + 3;
        composed.Events.Shown(new LineShown(1, MessageLibrary.LabelHash("Got")));

        Assert.Equal(["500 MAG for the Arch1?", "The Arch3 Archetype woke!"], composed.Context.History.Lines());
        Assert.Contains("Pay 500, 1 of 2", announcer.Said.Select(said => said.Text));
    }

    private static ComposedMod ComposeOver(GameReads reads, string settingsFile, RecordingAnnouncer? said = null)
    {
        var announcer = said ?? new RecordingAnnouncer();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load(settingsFile);
        return ModComposition.Compose(
            modules, reads, new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null,
            log: null, modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
    }

    internal static ComposedMod Compose(
        IAnnouncer announcer, ICuePlayer? cues = null, string? settingsFile = null, IBattleUnits? units = null,
        IGameNameMemory? names = null, IFollowerRanks? ranks = null, IMessageLogRows? logRows = null,
        IBattleParty? party = null, IUnitArchetypes? archetypes = null, TimeProvider? timers = null)
    {
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load(settingsFile ?? "{}");
        return ModComposition.Compose(
            modules,
            FakeReads.Make(names: names, party: party) with { BattleUnits = units, FollowerRanks = ranks, MessageLogRows = logRows, UnitArchetypes = archetypes, Timers = timers ?? TimeProvider.System },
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
