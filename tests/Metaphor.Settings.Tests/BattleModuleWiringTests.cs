using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;
using Metaphor.Features.Battle;

namespace Metaphor.Settings.Tests;

/// <summary>The battle module's wiring between its features, composed as the mod composes it (ADR 0026).</summary>
[Trait("Category", "Unit")]
public sealed class BattleModuleWiringTests
{
    // #1385: the module tells the hit lines each move or item banner, so the hits after it are a new set, which replaces
    // the earlier action's hit lines still waiting. Without the wiring both actions' hits would share one set.
    [Theory]
    [InlineData(BattleBanners.MoveKind)]
    [InlineData(ItemBanners.ItemKind)]
    public void AMoveOrItemBannerStartsANewHitSet(int kind)
    {
        var announcer = new RecordingAnnouncer();
        var composed = ModCompositionTests.Compose(
            announcer, settingsFile: """{"speech":{"battleActionLines":false}}""");
        var hits = composed.Context.Find<IBattleHitObserver>()!;
        var banners = composed.Context.Find<BattleBanners>()!;

        banners.Shown(kind, 5);
        hits.Observe(new BattleHit(0xa0, -10, 50, 1, BattleSide.Enemy, HpMax: 60));
        hits.Observe(new BattleHit(0xb0, -12, 40, 1, BattleSide.Enemy, HpMax: 60));
        banners.Shown(kind, 6);
        hits.Observe(new BattleHit(0xa0, -8, 42, 1, BattleSide.Enemy, HpMax: 60));

        var sets = announcer.Said.Where(said => said.Kind == SpeechKind.BattleEvent).Select(said => said.Set).ToList();
        Assert.Equal(3, sets.Count);
        Assert.NotNull(sets[0]);
        Assert.Same(sets[0], sets[1]);
        Assert.NotSame(sets[1], sets[2]);
    }

    // #1449: a party member's hit is named as the turn lines name them, here the protagonist by his typed name, not
    // "First ally".
    [Fact]
    public void APartyMembersHitIsSaidByTheirName()
    {
        var announcer = new RecordingAnnouncer();
        var composed = ModCompositionTests.Compose(
            announcer, names: new HeroNamed("Hero"), settingsFile: """{"speech":{"battleActionLines":false}}""");
        var hits = composed.Context.Find<IBattleHitObserver>()!;

        hits.Observe(new BattleHit(0x1000, -20, 80, 1, BattleSide.Ally, 0, 100, 1));

        Assert.Contains("Hero 20", announcer.Said.Select(said => said.Text));
    }

    // #1449: with action lines on, the banners end each action and its hits are said as one line.
    [Fact]
    public void WithActionLinesOnTheNextBannerSaysTheLastActionAsOneLine()
    {
        var announcer = new RecordingAnnouncer();
        var composed = ModCompositionTests.Compose(
            announcer, settingsFile: """{"speech":{"battleActionLines":true}}""");
        var hits = composed.Context.Find<IBattleHitObserver>()!;
        var banners = composed.Context.Find<BattleBanners>()!;

        banners.Shown(BattleBanners.MoveKind, 5);
        hits.Observe(new BattleHit(0xa0, -10, 50, 1, BattleSide.Enemy, HpMax: 60));
        hits.Observe(new BattleHit(0xb0, -12, 40, 1, BattleSide.Enemy, HpMax: 60));
        Assert.DoesNotContain(announcer.Said, said => said.Kind == SpeechKind.BattleEvent);
        banners.Shown(BattleBanners.MoveKind, 6);

        var said = Assert.Single(announcer.Said, said => said.Kind == SpeechKind.BattleEvent);
        Assert.StartsWith("10, 12 damage.", said.Text, StringComparison.Ordinal);
        Assert.True(said.Lasting);
    }

    // #1486: the command panel coming back after the player's own skill says its line, before their menu.
    [Fact]
    public void WithActionLinesOnThePanelComingBackSaysThePlayersAction()
    {
        var announcer = new RecordingAnnouncer();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("""{"speech":{"battleActionLines":true}}""");
        var composed = ModComposition.Compose(
            modules, FakeReads.Make() with { BattleUnits = new NoUnits(), TurnIcons = new NoIcons() },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        var hits = composed.Context.Find<IBattleHitObserver>()!;
        var panel = composed.Context.Find<IBattleCommandPanelObserver>()!;

        panel.Frame(22, 0x1000);
        panel.Frame(MemberTurnLine.ClosedState, 0x1000);
        composed.Context.Find<BattleBanners>()!.Shown(BattleBanners.MoveKind, 5);
        hits.Observe(new BattleHit(0xa0, -511, 395, 1, BattleSide.Enemy, HpMax: 1440));
        hits.Observe(new BattleHit(0xb0, -506, 392, 1, BattleSide.Enemy, HpMax: 1320));
        Assert.DoesNotContain(announcer.Said, said => said.Kind == SpeechKind.BattleEvent);
        panel.Frame(27, 0x1000);

        var said = Assert.Single(announcer.Said, said => said.Kind == SpeechKind.BattleEvent);
        Assert.StartsWith("511, 506 damage.", said.Text, StringComparison.Ordinal);
    }

    // #164, #1273: the hit observer hands the hit row's given and taken-off conditions to the conditions lines, which
    // say them even when the unit's word can't be read.
    [Fact]
    public void AHitsGivenAndEndedConditionsAreSaidWithConditionsOn()
    {
        var announcer = new RecordingAnnouncer();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("""{"speech":{"battleActionLines":false,"battleConditions":true}}""");
        var composed = ModComposition.Compose(
            modules, FakeReads.Make() with { BattleUnits = new NoUnits(), TurnIcons = new NoIcons() },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        var hits = composed.Context.Find<IBattleHitObserver>()!;

        hits.Observe(new BattleHit(0xa0, 0, 300, 1, BattleSide.Enemy, HpMax: 1200) { Inflicted = 0x1 });
        hits.Observe(new BattleHit(0xb0, -20, 280, 1, BattleSide.Enemy, HpMax: 1200) { Removed = 0x8000 });

        var said = announcer.Said.Select(said => said.Text).ToList();
        Assert.Contains(said, text => text.EndsWith(", new condition 0", StringComparison.Ordinal));
        Assert.Contains(said, text => text.StartsWith("condition 15 ends, on ", StringComparison.Ordinal));
    }

    // #164: with the unit's word read, a given condition that writes over the unit's own says that one ends on the hit.
    [Fact]
    public void AGivenConditionSaysTheOneItReplacesEndsWithConditionsOn()
    {
        var announcer = new RecordingAnnouncer();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("""{"speech":{"battleActionLines":false,"battleConditions":true}}""");
        var composed = ModComposition.Compose(
            modules, FakeReads.Make() with { BattleUnits = new MaladyUnits(), TurnIcons = new NoIcons() },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        var hits = composed.Context.Find<IBattleHitObserver>()!;

        hits.Observe(new BattleHit(0xa0, 0, 300, 1, BattleSide.Enemy, HpMax: 1200) { Inflicted = 0x1 });

        var said = announcer.Said.Select(said => said.Text).ToList();
        Assert.Contains(said, text => text.EndsWith(", new condition 0", StringComparison.Ordinal));
        Assert.Contains(said, text => text.StartsWith("condition 1 ends, on ", StringComparison.Ordinal));
    }

    // #1734: the module hands battlePartyBuffs to the party member keys, so slot 4's key (which speaks at once) says the
    // member's buffs only with the testing setting on.
    [Theory]
    [InlineData(true, "Fourth ally, Attack up, 2 turns")]
    [InlineData(false, "Fourth ally, no ailments")]
    public void ThePartyKeysSayBuffsWithTheSettingOn(bool on, string expected)
    {
        var announcer = new RecordingAnnouncer();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("{\"speech\":{\"battlePartyDetail\":\"ailments\",\"battlePartyBuffs\":" +
            (on ? "true" : "false") + "}}");
        var party = new OneMember(new PartyMember(3, 9, 100, 100, 10, Conditions: 0,
            Buffs: UnitBuffs.From([1, 0, 0, 0, 2, 0, 0, 0])));
        var composed = ModComposition.Compose(
            modules, FakeReads.Make(scene: new BattleOn(), party: party),
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));

        foreach (var controls in composed.Context.Controls)
        {
            controls.Keys([0x34]);
            controls.Keys([]);
        }

        Assert.Contains(expected, announcer.Said.Select(said => said.Text));
    }

    private sealed class OneMember(PartyMember member) : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members() => [member];
    }

    private sealed class BattleOn : IBattleScene
    {
        public bool InBattle() => true;
    }

    // #257, #262: the module provides the round observer the package hook reports to, and it reaches both lines, each
    // behind its own setting. Without the wiring the hook has no observer and nothing is said.
    [Fact]
    public void TheRoundReachesTheAutoBattleAndRetryLinesBehindTheirSettings()
    {
        var announcer = new RecordingAnnouncer();
        var composed = ModCompositionTests.Compose(
            announcer, settingsFile: """{"speech":{"battleAutoBattle":true,"battleRetry":true}}""");
        var rounds = composed.Context.Find<IBattleRoundObserver>()!;
        Assert.True(rounds.Wanted);

        rounds.Round(0x5000, new BattleRound(0, 2, false));
        rounds.Round(0x5000, new BattleRound(0, 2, true));
        rounds.Round(0x5000, new BattleRound(BattleRound.RetryBit, 2, false));
        rounds.Round(0x6000, new BattleRound(0, 1, false));

        Assert.Equal(
            [AutoBattleLine.OnText, AutoBattleLine.OffText, RetryLine.Says(1)],
            announcer.Said.Where(said => said.Kind == SpeechKind.BattleEvent).Select(said => said.Text));
    }

    // #257: the module names the party's tactic on Auto Battle's start, by the System_Message serial 1536 + n.
    [Fact]
    public void AutoBattlesStartNamesThePartysTactic()
    {
        var announcer = new RecordingAnnouncer();
        var composed = ModCompositionTests.Compose(announcer, party: new Tactician(1),
            settingsFile: """{"speech":{"battleAutoBattle":true}}""");
        // System_Message.msg starts at serial 1142 on this build, so tactic 1's serial, 1537, is its entry 395.
        var entries = Enumerable.Range(0, 790).Select(at => at == 395
            ? "@System_Battle_Tactics_02\n{\nLet them decide\n}"
            : $"@System_Test_{at}\n{{\nTest {at}\n}}");
        composed.Events.Compiled(new MessageFileCompiled(
            "EN/message/system/System_Message.msg", 790, string.Join("\n\n", entries)));
        var rounds = composed.Context.Find<IBattleRoundObserver>()!;

        rounds.Round(0x5000, new BattleRound(0, 2, false));
        rounds.Round(0x5000, new BattleRound(0, 2, true));

        Assert.Contains("Auto battle on, Let them decide", announcer.Said.Select(said => said.Text));
    }

    private sealed class Tactician(int tactic) : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members() => [];

        public int? Tactic() => tactic;
    }

    // Both lines are testing, so off in a normal install: the same rounds say nothing.
    [Fact]
    public void TheRoundSaysNothingWithTheTestingSettingsOff()
    {
        var announcer = new RecordingAnnouncer();
        var composed = ModCompositionTests.Compose(announcer, settingsFile: "{}");
        var rounds = composed.Context.Find<IBattleRoundObserver>()!;

        // The package's frames read nothing for the round then.
        Assert.False(rounds.Wanted);
        rounds.Round(0x5000, new BattleRound(0, 2, false));
        rounds.Round(0x5000, new BattleRound(BattleRound.RetryBit, 2, true));
        rounds.Round(0x6000, new BattleRound(0, 1, false));

        Assert.DoesNotContain(announcer.Said, said => said.Kind == SpeechKind.BattleEvent);
    }

    // #2024: the mission kind and the battle's flag reach the objective line and the status key, with the testing setting
    // on; off, nothing is said and the mission kind isn't read.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheBattleObjectiveIsSaidAndRepeatedOnlyWithItsSettingOn(bool on)
    {
        var announcer = new RecordingAnnouncer();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        // The command wheel off, as its first-battle tip would write the settings through a store this test has none of.
        settings.Load("{\"speech\":{\"policy\":false,\"battleCommandWheel\":false,\"battleObjective\":" +
            (on ? "true" : "false") + "}}");
        var now = 0L;
        var kinds = 0;
        var composed = ModComposition.Compose(
            modules,
            FakeReads.Make(scene: new BattleOn()) with
            {
                Clock = () => now,
                TurnIcons = new PlayersTurn(),
                StoryFlag = flag => flag == 0x3b0f,
                MissionKind = () =>
                {
                    kinds++;
                    return 3;
                },
            },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        composed.Context.Library.Compiled("@MissionText_Battle_04\n{\nBeat the leader\n<WAIT>\n}\n");
        void Read(params int[] keys)
        {
            now += 100;
            foreach (var controls in composed.Context.Controls)
            {
                controls.Keys(keys);
            }
        }

        for (var i = 0; i < 40; i++)
        {
            Read();
        }
        var unasked = announcer.Said.Count(said => said.Text == "Objective: Beat the leader");
        Read(BattleStatus.KeyB);

        Assert.Equal(on ? 1 : 0, unasked);
        Assert.Equal(on, announcer.Said[^1].Text.EndsWith("Objective: Beat the leader", StringComparison.Ordinal));
        Assert.Equal(on, kinds > 0);
    }

    private sealed class PlayersTurn : IBattleTurnIcons
    {
        public TurnIcons? Read() => new(TurnIcons.PlayerSide, 3, 0);
    }

    // #164: the module hands battleEnemyConditions and the unit reads to the enemy keys, so K says a hit enemy's buffs
    // and ailments after its HP only with the testing setting on.
    [Theory]
    [InlineData(true, "Enemy, about 7 eighths left, Defence down, 2 turns, condition 0")]
    [InlineData(false, "Enemy, about 7 eighths left")]
    public void TheEnemyKeysSayConditionsWithTheSettingOn(bool on, string expected)
    {
        var announcer = new RecordingAnnouncer();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("{\"speech\":{\"battleActionLines\":false,\"battleEnemyKeys\":true,\"battleEnemyList\":false," +
            "\"battleEnemyConditions\":" + (on ? "true" : "false") + "}}");
        var composed = ModComposition.Compose(
            modules, FakeReads.Make(scene: new BattleOn()) with { BattleUnits = new PoisonedEnemy() },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        composed.Context.Find<IBattleHitObserver>()!.Observe(
            new BattleHit(PoisonedEnemy.Record, -10, 50, 1, BattleSide.Enemy, HpMax: 60));

        foreach (var controls in composed.Context.Controls)
        {
            controls.Keys([0x4B]);
            controls.Keys([]);
        }

        Assert.Contains(expected, announcer.Said.Select(said => said.Text));
    }

    // #1037: the module wires F3, the "tell me more" key, to the enemy's look, as I.
    [Fact]
    public void FThreeInABattleSaysTheEnemysLookAsIDoes()
    {
        var announcer = new RecordingAnnouncer();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("{\"speech\":{\"battleActionLines\":false}}");
        var composed = ModComposition.Compose(
            modules, FakeReads.Make(scene: new BattleOn()) with { BattleUnits = new PoisonedEnemy() },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        composed.Context.Find<IBattleHitObserver>()!.Observe(
            new BattleHit(PoisonedEnemy.Record, -10, 50, 1, BattleSide.Enemy, HpMax: 60));

        List<string> Press(int key)
        {
            var before = announcer.Said.Count;
            foreach (var controls in composed.Context.Controls)
            {
                controls.Keys([key]);
                controls.Keys([]);
            }
            return [.. announcer.Said.Skip(before).Select(said => said.Text)];
        }

        // The first press may bring the battle's first-time tip after the look; the look comes first.
        var look = Press(BattleBindings.KeyI)[0];
        Assert.Equal("Enemy, name not known yet", look);
        Assert.Equal(look, Press(BattleBindings.KeyF3)[0]);
    }

    // #164: the module hands the banners' wear-off lines to WearOffLines, so with battleWearOffs on the game's nameless
    // "Attack returned to normal!" is left to the burst's line, and with it off the banner says it as before.
    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "Test returned to normal!")]
    public void AWearOffBannerIsTakenWithTheSettingOn(bool on, string? expected)
    {
        var announcer = new RecordingAnnouncer();
        var composed = ModCompositionTests.Compose(
            announcer, units: new NoUnits(),
            settingsFile: "{\"speech\":{\"battleWearOffs\":" + (on ? "true" : "false") + "}}");
        // The build's shape is 259 messages; position 63 is the attack's end (WearOffLines.BuffLabels).
        var entries = Enumerable.Range(0, 259).Select(at => at == 63
            ? "@jyokyo_helpText_RESET_ATK\n{\nTest returned to normal!\n<WAIT>\n}"
            : $"@jyokyo_helpText_T{at}\n{{\nTest {at}\n<WAIT>\n}}");
        composed.Events.Compiled(new MessageFileCompiled(
            "EN/" + BattleBanners.SituationFile, 259, string.Join("\n\n", entries)));

        Assert.Equal(expected, composed.Context.Find<BattleBanners>()!.Shown(BattleBanners.SituationKind, 63));
    }

    // #1971: the module hands the stat banners to StatChangeLines, so with battleStatChanges on the nameless banner
    // waits for who it landed on, and is said from the input reads when no unit says; off, the banner says it at once.
    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "Test rose!")]
    public void AStatBannerIsTakenWithTheSettingOn(bool on, string? expected)
    {
        var announcer = new RecordingAnnouncer();
        var composed = ModCompositionTests.Compose(
            announcer, units: new NoUnits(),
            settingsFile: "{\"speech\":{\"battleStatChanges\":" + (on ? "true" : "false") + "}}");
        // Position 38 is the defence's rise (StatChangeLines).
        var entries = Enumerable.Range(0, 259).Select(at => at == 38
            ? "@jyokyo_helpText_DEFUP\n{\nTest rose!\n<WAIT>\n}"
            : $"@jyokyo_helpText_T{at}\n{{\nTest {at}\n<WAIT>\n}}");
        composed.Events.Compiled(new MessageFileCompiled(
            "EN/" + BattleBanners.SituationFile, 259, string.Join("\n\n", entries)));
        var banners = composed.Context.Find<BattleBanners>()!;

        Assert.Equal(expected, banners.Shown(BattleBanners.SituationKind, 38));

        // The next action's banner says what still waits.
        banners.Shown(BattleBanners.MoveKind, 5);
        Assert.Single(announcer.Said, said => said.Text == "Test rose!");
    }

    // #1971: who the boost landed on, as the mod composes it: the input reads say it, and a hit still landing holds it.
    [Fact]
    public void AStatBannerIsSaidWithWhoOnceTheHitsTheModuleHearsSettle()
    {
        var now = 1_000_000L;
        var announcer = new RecordingAnnouncer();
        var units = new OneBoosted();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        // The wheel's first-time tip saves itself, which reloads the settings from no file here.
        settings.Load("""{"speech":{"battleStatChanges":true,"battleCommandWheel":false,"battleActionLines":false}}""");
        var composed = ModComposition.Compose(
            modules, FakeReads.Make(scene: new BattleOn()) with { Clock = () => now, BattleUnits = units },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        composed.Events.Compiled(new MessageFileCompiled("EN/" + BattleBanners.SituationFile, 259, string.Join("\n\n",
            Enumerable.Range(0, 259).Select(at => at == 38
                ? "@jyokyo_helpText_DEFUP\n{\nTest rose!\n<WAIT>\n}"
                : $"@jyokyo_helpText_T{at}\n{{\nTest {at}\n<WAIT>\n}}"))));
        void Wait(int milliseconds)
        {
            for (var waited = 0; waited < milliseconds; waited += 50)
            {
                now += 50;
                foreach (var controls in composed.Context.Controls)
                {
                    controls.Keys([]);
                }
            }
        }
        void Hit() => composed.Context.Find<IBattleHitObserver>()!.Observe(
            new BattleHit(0xa0, -10, 50, 1, BattleSide.Enemy, HpMax: 60));
        List<string> Said() => [.. announcer.Said.Select(said => said.Text)
            .Where(text => text.Contains("defence", StringComparison.Ordinal) || text.Contains("rose", StringComparison.Ordinal))];

        Hit();
        Wait(1_500);
        composed.Context.Find<BattleBanners>()!.Shown(BattleBanners.SituationKind, 38);
        units.Stage = 1;
        Wait(500);
        Hit();
        Wait(500);
        Assert.Empty(Said());
        Wait(500);

        Assert.Equal(["Enemy, defence up"], Said());
    }

    private sealed class OneBoosted : IBattleUnits
    {
        public byte Stage { get; set; }

        public int? Hp(long record) => null;

        public int? Mp(long record) => null;

        public int? Conditions(long record) => 0;

        public UnitBuffs? Buffs(long record) => UnitBuffs.From([0, Stage, 0, 0, 0, (byte)(Stage * 3), 0, 0]);
    }

    // One enemy record with condition bit 0 and its defence down a stage for 2 turns.
    private sealed class PoisonedEnemy : IBattleUnits
    {
        public const long Record = 0xa0;

        public int? Hp(long record) => null;

        public int? Mp(long record) => null;

        public int? Conditions(long record) => record == Record ? 0x1 : null;

        public UnitBuffs? Buffs(long record) =>
            record == Record ? UnitBuffs.From([0, unchecked((byte)-1), 0, 0, 0, 2, 0, 0]) : null;
    }

    private sealed class NoUnits : IBattleUnits
    {
        public int? Hp(long record) => null;

        public int? Mp(long record) => null;

        public int? Conditions(long record) => null;
    }

    // Every unit has condition bit 0x2.
    private sealed class MaladyUnits : IBattleUnits
    {
        public int? Hp(long record) => null;

        public int? Mp(long record) => null;

        public int? Conditions(long record) => 0x2;
    }

    private sealed class NoIcons : IBattleTurnIcons
    {
        public TurnIcons? Read() => null;
    }

    private sealed class HeroNamed(string name) : IGameNameMemory
    {
        public byte[]? CharacterEntry(int character) => null;

        public int? FollowerCharacter(int follower) => null;

        public bool? StoryFlag(int flag) => null;

        public byte[]? TypedName(TypedName typed)
        {
            if (typed != Metaphor.Core.Messages.TypedName.Hero)
            {
                return null;
            }
            var field = new byte[TypedNameText.Size];
            for (var at = 0; at < name.Length; at++)
            {
                BitConverter.TryWriteBytes(field.AsSpan(at * 4), (uint)name[at]);
            }
            return field;
        }
    }
}
