using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The enemy HP keys in a battle (#767, the maintainer's decision of 2026-11-23): K and J step to the next and
/// previous enemy and say its name and HP, L says them all, and the pad's LB held with D-pad Down, Up and Left does the
/// same. Each is hidden from the game in a battle only; F is left to the game. Made-up numbers only.</summary>
[Trait("Category", "Unit")]
public sealed class BattleEnemyHpTests
{
    private const int Number = 1;
    private const int KeyF = 0x46;
    private const int KeyJ = 0x4A;
    private const int KeyK = 0x4B;
    private const int KeyL = 0x4C;
    private const int A = 0x4000;
    private const int LB = 0x0400;
    private const int RS = 0x0004;
    private const int DpadUp = 0x0010;
    private const int DpadDown = 0x0040;
    private const int DpadLeft = 0x0080;
    private const int DpadRight = 0x0020;

    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly Scene scene = new() { On = true };
    private readonly List<string> logged = [];
    private readonly HitLines hits;
    private readonly BattleEnemyHp enemies;

    public BattleEnemyHpTests()
    {
        hits = new HitLines(new SilentAnnouncer(), time, _ => null);
        enemies = new BattleEnemyHp(() => BattleBindings.Default, hits, scene, announcer, logged.Add);
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    // Each press is a key going down: let go between presses.
    private void Press(int key)
    {
        enemies.Keyboard.Keys([key]);
        enemies.Keyboard.Keys([]);
    }

    private void Chord(int button)
    {
        enemies.Pad.Pad(0, LB | button, made: true);
        enemies.Pad.Pad(0, LB, made: true);
    }

    private void TwoEnemiesHit()
    {
        hits.Observe(new BattleHit(0xa0, -360, 840, Number, BattleSide.Enemy, HpMax: 1200));
        hits.Observe(new BattleHit(0xb0, -10, 50, Number, BattleSide.Enemy));
    }

    [Fact]
    public void TheDefaultsAreKJAndLAndLbWithTheDpadClearOfTheGamesAndTheModsBattleKeys()
    {
        var keys = BattleBindings.Default;

        Assert.Equal((KeyK, KeyJ, KeyL), (keys.EnemyNextKey, keys.EnemyPreviousKey, keys.EnemyHpKey));
        // D-pad Up with LB is the command wheel's (#252, the maintainer's decision of 2026-11-24); the enemy before is
        // on Left and every enemy's HP on Right (#1007, the maintainer's decision of 2026-11-24).
        Assert.Equal(
            (LB, DpadDown, DpadLeft, DpadRight),
            (keys.EnemyHoldButtons, keys.EnemyNextButton, keys.EnemyPreviousButton, keys.EnemyHpButton));
        // The game's battle keys read aloud on 2026-11-22 (Q, H, F, E, Tab, N, T, 1 to 5), the status key B, the
        // menus' details key F, the reader key T and the repeat key R.
        int[] taken = [0x51, 0x48, KeyF, 0x45, 0x09, 0x4E, 0x54, 0x31, 0x32, 0x33, 0x34, 0x35, 0x52, 0x42];
        Assert.DoesNotContain(keys.EnemyNextKey, taken);
        Assert.DoesNotContain(keys.EnemyPreviousKey, taken);
        Assert.DoesNotContain(keys.EnemyHpKey, taken);
    }

    // Both passed by ear (the pad chords on 2026-11-24, build 2fdf9f63, #811), so both ship on.
    [Fact]
    public void TheKeysAndThePadChordsAreOn()
    {
        Assert.False(SettingKey.Of(BattleFeature.BattleEnemyKeys).Testing);
        Assert.False(SettingKey.Of(BattleFeature.BattleEnemyPad).Testing);
        Assert.True(ModSettings.Defaults.IsOn(BattleFeature.BattleEnemyKeys));
        Assert.True(ModSettings.Defaults.IsOn(BattleFeature.BattleEnemyPad));
    }

    [Fact]
    public void TheFileNamesEveryEnemyBinding()
    {
        var settings = ModSettings.Parse(
            """
            { "keys": { "battle": { "enemyNextKey": "F2", "enemyPreviousKey": "F3", "enemyHpKey": "none",
              "enemyHoldButtons": "RB", "enemyNextButton": "Y", "enemyPreviousButton": "none",
              "enemyHpButton": "DpadRight" } } }
            """, SettingCatalogue.Empty, _ => { });

        Assert.Equal(
            BattleBindings.Default with
            {
                EnemyNextKey = 0x71,
                EnemyPreviousKey = 0x72,
                EnemyHpKey = 0,
                EnemyHoldButtons = 0x0800,
                EnemyNextButton = 0x1000,
                EnemyPreviousButton = 0,
                EnemyHpButton = 0x0020,
            },
            BattleBindings.From(settings));
        Assert.Equal(BattleBindings.Default, BattleBindings.From(ModSettings.Defaults));
    }

    // The maintainer's decision of 2026-12-04: the game never shows sighted players an enemy's HP number, so the keys
    // say its bar in eighths, in the action lines' wording; 2026-12-04c said "Enemy, 39 of 80, 1 of 1".
    [Theory]
    [InlineData(39, 80, "Enemy, about 4 eighths left")]
    [InlineData(1, 80, "Enemy, about 1 eighth left")]
    [InlineData(79, 80, "Enemy, nearly full")]
    [InlineData(80, 80, "Enemy, full")]
    [InlineData(0, 80, "Enemy, defeated")]
    public void AnEnemysHpIsSaidInEighthsNeverAsANumber(int left, int max, string said)
    {
        hits.Observe(new BattleHit(0xa0, left - max, left, Number, BattleSide.Enemy, HpMax: max));
        Press(KeyK);

        Assert.Equal([said], Said());
    }

    [Fact]
    public void AnEnemyWhoseMaxIsNotKnownSaysNoNumber()
    {
        TwoEnemiesHit();
        Press(KeyL);

        Assert.Equal(["First enemy, about 6 eighths left. Second enemy, HP not known"], Said());
    }

    // 2026-12-04c: the cursor said "Feral Hundo, 1 of 1" at the start, then the HP key "Enemy, 39 of 80".
    [Fact]
    public void AnEnemyTheCursorNamedIsSaidByName()
    {
        hits.Observe(new BattleHit(0xa0, -41, 39, Number, BattleSide.Enemy, HpMax: 80));
        hits.NameEnemyAt(0, "Feral Hundo");
        Press(KeyK);

        Assert.Equal(["Feral Hundo, about 4 eighths left"], Said());
    }

    [Fact]
    public void KStepsToEachEnemyInTurnSayingItsHpAndIsHidden()
    {
        TwoEnemiesHit();

        Assert.Empty(enemies.Keyboard.Keys([KeyK]));
        enemies.Keyboard.Keys([]);
        Press(KeyK);
        Press(KeyK);

        Assert.Equal(["First enemy, about 6 eighths left", "Second enemy, HP not known", "First enemy, about 6 eighths left"], Said());
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }

    [Fact]
    public void JStepsBackFromTheLastEnemy()
    {
        TwoEnemiesHit();

        Press(KeyJ);
        Press(KeyJ);
        Press(KeyK);

        Assert.Equal(["Second enemy, HP not known", "First enemy, about 6 eighths left", "Second enemy, HP not known"], Said());
    }

    [Fact]
    public void LSaysEveryEnemyInOneLine()
    {
        TwoEnemiesHit();

        Assert.Empty(enemies.Keyboard.Keys([KeyL]));

        Assert.Equal(["First enemy, about 6 eighths left. Second enemy, HP not known"], Said());
    }

    [Fact]
    public void AStepKeepsToTheSameEnemyWhenAnotherIsHit()
    {
        hits.Observe(new BattleHit(0xa0, -5, 55, Number, BattleSide.Enemy));
        Press(KeyK);
        hits.Observe(new BattleHit(0xb0, -10, 50, Number, BattleSide.Enemy));

        Press(KeyK);

        Assert.Equal(["Enemy, HP not known", "Second enemy, HP not known"], Said());
    }

    [Fact]
    public void ANewBattleStartsTheStepsAgainAtTheFirstEnemy()
    {
        TwoEnemiesHit();
        Press(KeyK);
        hits.BattleOver();
        time.Advance(HitLines.RepeatMilliseconds + 1);
        TwoEnemiesHit();

        Press(KeyK);

        Assert.Equal("First enemy, about 6 eighths left", Said().Last());
    }

    [Fact]
    public void WithNoEnemyHitEachKeySaysSo()
    {
        hits.Observe(new BattleHit(0x1000, -5, 55, Number, BattleSide.Ally, 0, Unit: 3));

        Press(KeyK);
        Press(KeyJ);
        Press(KeyL);

        Assert.Equal(["No enemy hit yet", "No enemy hit yet", "No enemy hit yet"], Said());
    }

    [Fact]
    public void FAndRsReachTheGameInABattle()
    {
        TwoEnemiesHit();

        Assert.Equal([KeyF], enemies.Keyboard.Keys([KeyF]));
        Assert.Equal(RS, enemies.Pad.Pad(0, RS, made: true));
        Assert.Empty(Said());
    }

    [Fact]
    public void LbWithTheDpadStepsAndSumsUpHidingOnlyTheDpad()
    {
        TwoEnemiesHit();

        Assert.Equal(LB, enemies.Pad.Pad(0, LB, made: true));
        Assert.Equal(LB, enemies.Pad.Pad(0, LB | DpadDown, made: true));
        Assert.Equal(LB, enemies.Pad.Pad(0, LB, made: true));
        Chord(DpadDown);
        // The enemy before on Left and every enemy's HP on Right (#1007).
        Chord(DpadLeft);
        Chord(DpadRight);
        // Up is the command wheel's by default (#252), not the enemy keys'.
        Assert.Equal(LB | DpadUp, enemies.Pad.Pad(0, LB | DpadUp, made: true));

        Assert.Equal(
            [
                "First enemy, about 6 eighths left", "Second enemy, HP not known", "First enemy, about 6 eighths left",
                "First enemy, about 6 eighths left. Second enemy, HP not known",
            ],
            Said());
    }

    [Fact]
    public void TheDpadWithoutLbReachesTheGame()
    {
        TwoEnemiesHit();

        Assert.Equal(DpadDown, enemies.Pad.Pad(0, DpadDown, made: true));
        Assert.Empty(Said());
    }

    [Fact]
    public void TheKeyboardKeysAndThePadChordsAreSeparateControls()
    {
        TwoEnemiesHit();

        Assert.Equal([KeyK], enemies.Pad.Keys([KeyK]));
        Assert.Equal(LB | DpadDown, enemies.Keyboard.Pad(0, LB | DpadDown, made: true));
        Assert.Empty(Said());
    }

    [Fact]
    public void OutsideABattleTheKeysReachTheGameAndSayNothing()
    {
        scene.On = false;

        Assert.Equal([KeyK], enemies.Keyboard.Keys([KeyK]));
        Assert.Equal([KeyL], enemies.Keyboard.Keys([KeyL]));
        Assert.Equal(LB | DpadDown, enemies.Pad.Pad(0, LB | DpadDown, made: true));

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void AChordWithAKeyReachesTheGameAndSaysNothing()
    {
        Assert.Equal([KeyK, 0x41], enemies.Keyboard.Keys([KeyK, 0x41]));
        Assert.Equal(LB | DpadDown | A, enemies.Pad.Pad(0, LB | DpadDown | A, made: true));

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void AHeldKeyOrASecondPadMirroringItSpeaksOnce()
    {
        TwoEnemiesHit();

        enemies.Pad.Pad(0, LB | DpadDown, made: true);
        enemies.Pad.Pad(0, LB | DpadDown, made: true);
        enemies.Pad.Pad(1, LB | DpadDown, made: true);
        Assert.Single(announcer.Said);

        enemies.Keyboard.Keys([KeyK]);
        enemies.Keyboard.Keys([KeyK]);
        Assert.Equal(2, announcer.Said.Count);
    }

    [Fact]
    public void AKeyReboundInTheFileAppliesAtTheNextRead()
    {
        var bindings = BattleBindings.Default;
        var rebound = new BattleEnemyHp(() => bindings, hits, scene, announcer);
        TwoEnemiesHit();
        bindings = bindings with { EnemyNextKey = 0x71 };

        Assert.Equal([KeyK], rebound.Keyboard.Keys([KeyK]));
        Assert.Empty(rebound.Keyboard.Keys([0x71]));
        Assert.Equal(["First enemy, about 6 eighths left"], Said());
    }

    // For the next session's target read: each summary logs every known enemy's record, to match against the target.
    [Fact]
    public void EachSummaryLogsTheKnownEnemiesRecords()
    {
        hits.Observe(new BattleHit(0xa0, -360, 840, Number, BattleSide.Enemy, HpMax: 1200));

        Press(KeyL);

        Assert.Equal(["enemies=1 Enemy record=0xa0 hp=840 max=1200"], logged);
    }

    // #811: LB opens Tactics as it goes down, so in a battle the pad chords hold LB back until it's let go; held with the
    // D-pad it's the chord and the game never sees it, tapped alone it reaches the game on release.
    private int ChordThroughTaps(ShoulderTaps taps, int buttons) =>
        taps.Pad(0, buttons, enemies.Pad.Pad(0, buttons, made: true), made: true);

    [Fact]
    public void InABattleLbWithTheDpadIsTheChordAndNeverReachesTheGame()
    {
        var taps = new ShoulderTaps([enemies.HeldShoulders], () => 0);
        TwoEnemiesHit();

        var handed = new[]
        {
            ChordThroughTaps(taps, LB), ChordThroughTaps(taps, LB | DpadDown), ChordThroughTaps(taps, LB),
            ChordThroughTaps(taps, 0), ChordThroughTaps(taps, 0), ChordThroughTaps(taps, 0),
        };

        Assert.Equal([0, 0, 0, 0, 0, 0], handed);
        Assert.Equal(["First enemy, about 6 eighths left"], Said());
    }

    [Fact]
    public void InABattleALoneLbTapReachesTheGameOnRelease()
    {
        var taps = new ShoulderTaps([enemies.HeldShoulders], () => 0);

        Assert.Equal(0, ChordThroughTaps(taps, LB));
        Assert.Equal(0, ChordThroughTaps(taps, LB));
        Assert.Equal(LB, ChordThroughTaps(taps, 0));
        Assert.Empty(Said());
    }

    // #835, the maintainer's decision of 2026-11-23: LB held alone is never handed to the game, however long, so it
    // can stay down while the D-pad steps the enemies; let go with no chord, it is a tap.
    [Fact]
    public void InABattleLbHeldAloneForAnyTimeIsATapOnRelease()
    {
        long now = 0;
        var taps = new ShoulderTaps([enemies.HeldShoulders], () => now);

        Assert.Equal(0, ChordThroughTaps(taps, LB));
        now = 5000;
        Assert.Equal(0, ChordThroughTaps(taps, LB));
        now = 5016;
        Assert.Equal(LB, ChordThroughTaps(taps, 0));
        Assert.Empty(Said());
    }

    [Fact]
    public void OutsideABattleOrWithTheChordsUnboundLbIsNotHeld()
    {
        var unbound = new BattleEnemyHp(
            () => BattleBindings.Default with { EnemyHpButton = 0, EnemyNextButton = 0, EnemyPreviousButton = 0 },
            hits, scene, announcer);

        Assert.Equal(LB, enemies.HeldShoulders() & LB);
        Assert.Equal(0, unbound.HeldShoulders());
        scene.On = false;
        Assert.Equal(0, enemies.HeldShoulders());
    }

    // #1787: the look chord holds LB back on its own, with the enemy chords unbound; not outside a battle or unbound.
    [Fact]
    public void TheLookChordHoldsLbOnItsOwn()
    {
        var lookOnly = new BattleEnemyHp(
            () => BattleBindings.Default with { EnemyHpButton = 0, EnemyNextButton = 0, EnemyPreviousButton = 0 },
            hits, scene, announcer);
        var unbound = new BattleEnemyHp(
            () => BattleBindings.Default with { EnemyLookButton = 0 }, hits, scene, announcer);

        Assert.Equal(LB, lookOnly.HeldLookShoulders());
        Assert.Equal(0, unbound.HeldLookShoulders());
        scene.On = false;
        Assert.Equal(0, lookOnly.HeldLookShoulders());
    }

    [Fact]
    public void ILooksAtTheEnemyTheStepsAreOnWithoutMovingThem()
    {
        var looking = new BattleEnemyHp(() => BattleBindings.Default, hits, scene, announcer)
        {
            Looks = enemy => $"look at {enemy.Label}",
        };
        TwoEnemiesHit();

        Look(looking);
        looking.Keyboard.Keys([KeyK]);
        looking.Keyboard.Keys([]);
        looking.Keyboard.Keys([KeyK]);
        looking.Keyboard.Keys([]);
        Look(looking);
        looking.Keyboard.Keys([KeyK]);

        Assert.Equal(
            ["look at First enemy", "First enemy, about 6 eighths left", "Second enemy, HP not known", "look at Second enemy",
                "First enemy, about 6 eighths left"],
            Said());
    }

    [Fact]
    public void ILooksAtNothingBeforeAHitAndIsLeftToTheGameOutsideABattle()
    {
        var looking = new BattleEnemyHp(() => BattleBindings.Default, hits, scene, announcer)
        {
            Looks = enemy => $"look at {enemy.Label}",
        };

        Look(looking);
        scene.On = false;
        var passed = looking.Look.Keys([BattleBindings.KeyI]);

        Assert.Equal(["No enemy hit yet"], Said());
        Assert.Equal([BattleBindings.KeyI], passed);
    }

    // #1787: LB with Y looks as I does, Y hidden while held; Y alone is the game's.
    [Fact]
    public void LbWithYLooksAsIDoes()
    {
        const int lb = 0x0400;
        const int y = 0x1000;
        var looking = new BattleEnemyHp(() => BattleBindings.Default, hits, scene, announcer)
        {
            Looks = enemy => $"look at {enemy.Label}",
        };
        TwoEnemiesHit();

        Assert.Equal(y, looking.Look.Pad(0, y, made: true));
        looking.Look.Pad(0, 0, made: true);
        Assert.Equal(lb, looking.Look.Pad(0, lb | y, made: true));

        Assert.Equal(["look at First enemy"], Said());
    }

    // The look key pressed and let go: hidden from the game in a battle.
    private static void Look(BattleEnemyHp on)
    {
        Assert.Empty(on.Look.Keys([BattleBindings.KeyI]));
        on.Look.Keys([]);
    }

    private sealed class Scene : IBattleScene
    {
        public bool On { get; set; }

        public bool InBattle() => On;
    }
}
