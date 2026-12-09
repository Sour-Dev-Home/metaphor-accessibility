using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Battle.Tests;

/// <summary>One line per battle action (#1449, #855; the maintainer's decisions of 2026-12-03): the move's name, the
/// numbers in party or enemy order, the exceptions by name, a party member's low HP last, an enemy's bar in eighths.
/// The numbers and slots replay the 2026-12-03 ambush and Slam Shatter (#1449, game build 548ddc95…, Steam 18330018);
/// names and max HP are made up.</summary>
[Trait("Category", "Unit")]
public sealed class ActionLinesTests
{
    private const int Number = 1;

    // Slot 0 the protagonist, 1 Strohl, 2 Basilio, 3 Hulkenberg, as the 2026-12-03 turn lines named them.
    private static readonly Dictionary<int, string> Names = new()
    {
        [1] = "Hero",
        [2] = "Strohl",
        [8] = "Basilio",
        [4] = "Hulkenberg",
    };

    private static readonly int[] SlotUnits = [1, 2, 8, 4];

    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly HitLines lines;

    public ActionLinesTests() => lines = Lines(announcer);

    private HitLines Lines(IAnnouncer speech, bool on = true) =>
        new(speech, time, unit => Names.GetValueOrDefault(unit))
        {
            ActionsOn = () => on,
            StyleOn = () => true,
            ListOn = () => true,
        };

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private static BattleHit Ally(int slot, int change, int left, int? max = null, int style = BattleHit.PlainStyle) =>
        new(0x1000 + slot, change, left, Number, BattleSide.Ally, slot, max, SlotUnits[slot], style);

    private static BattleHit Enemy(long target, int change, int left, int? max = null,
        int style = BattleHit.PlainStyle) =>
        new(target, change, left, Number, BattleSide.Enemy, HpMax: max, Style: style);

    private void Action(string name, params BattleHit[] hits)
    {
        lines.ActionStarted();
        lines.Actions.Named(name);
        foreach (var hit in hits)
        {
            lines.Observe(hit);
        }
    }

    [Fact]
    public void APartyWideActionSaysItsNumbersInPartyOrderThenTheExceptionsByName()
    {
        // Myriad Shots, 1608561-1608958 ms: slot 3 weak, slot 2 given Anxiety, in that order.
        Action("Myriad Shots",
            Ally(3, -125, 400, style: BattleHit.WeakStyle), Ally(2, -148, 300), Ally(1, -170, 271), Ally(0, -98, 500));
        lines.Actions.Note(Ally(2, -148, 300), "Anxiety");
        lines.ActionStarted();

        Assert.Equal(["Myriad Shots", "98, 170, 148, 125. Hulkenberg weak. Basilio Anxiety."], Said());
    }

    [Fact]
    public void AnEnemyWideActionSaysItsNumbersInTheEnemiesOrderThenTheExceptions()
    {
        // Slam Shatter, 1293925-1294193 ms: only "Third enemy, 495, weak" was said. Which enemy took 516 and 522 is
        // made up; the order is the enemy list's until #1447 orders them on screen.
        lines.Enemies(0x50, [0xa0, 0xb0, 0xc0]);
        Action("Slam Shatter",
            Enemy(0xc0, -495, 800, style: BattleHit.WeakStyle), Enemy(0xa0, -516, 700), Enemy(0xb0, -522, 600));
        lines.Actions.Ended();

        Assert.Equal(["Slam Shatter", "516, 522, 495. Third enemy weak."], Said());
    }

    [Fact]
    public void AResistedHitIsAnExceptionAsAWeakOneIs()
    {
        // #1763: a resisted hit (kind 0x1000) on a member, beside a weak one; made-up numbers.
        Action("Zap",
            Ally(1, -60, 200, style: BattleHit.WeakStyle), Ally(0, -4, 79) with { Kind = BattleHit.ResistKind });
        lines.ActionStarted();

        Assert.Equal(["Zap", "4, 60. Hero resist. Strohl weak."], Said());
    }

    [Fact]
    public void AnEnemysExceptionIsNamedAsTheTargetCursorNamedIt()
    {
        // #855's decision of 2026-12-03: "516, 522, 495. Spear weak." The name is the one the cursor resolved (#253).
        lines.Enemies(0x50, [0xa0, 0xb0, 0xc0]);
        lines.NameEnemyAt(2, "Spear");
        Action("Slam Shatter",
            Enemy(0xc0, -495, 800, style: BattleHit.WeakStyle), Enemy(0xa0, -516, 700), Enemy(0xb0, -522, 600));
        lines.Actions.Ended();

        Assert.Equal(["Slam Shatter", "516, 522, 495. Spear weak."], Said());
    }

    [Fact]
    public void ANameTwoEnemiesShareKeepsThePlace()
    {
        var names = new EnemyNames(() => lines.Battle);
        lines.Actions.EnemyName = hit => names.NameOf(hit.Target);
        lines.Enemies(0x50, [0xa0, 0xb0, 0xc0]);
        names.Learn(0xb0, "Spear");
        names.Learn(0xc0, "Spear");
        Action("Slam Shatter",
            Enemy(0xc0, -495, 800, style: BattleHit.WeakStyle), Enemy(0xa0, -516, 700), Enemy(0xb0, -522, 600));
        lines.Actions.Ended();

        Assert.Equal(["Slam Shatter", "516, 522, 495. Third enemy weak."], Said());
    }

    [Fact]
    public void ANameLearnedInAnEarlierBattleIsForgotten()
    {
        var battle = 1L;
        var names = new EnemyNames(() => battle);
        names.Learn(0xc0, "Spear");
        battle = 2;

        Assert.Null(names.NameOf(0xc0));
    }

    [Fact]
    public void AMoveWithOnlyTheGamesOwnLineSaysItsNameAtTheStartAndNothingAfter()
    {
        // #1709 in place of #1449's drop: "Charge" is said as the move starts, then the game's "…is powering up!".
        Action("Charge", Enemy(0xa0, 0, 3000));
        lines.Actions.BannerSaid();
        lines.Actions.Ended();

        Assert.Equal(["Charge"], Said());
    }

    [Fact]
    public void OnlyTheMovesNameIsSaidUntilTheActionEnds()
    {
        Action("Myriad Shots", Ally(3, -125, 400), Ally(2, -148, 300));

        Assert.Equal(["Myriad Shots"], Said());
    }

    [Fact]
    public void ASingleHitOnOneTargetKeepsItsOwnLine()
    {
        lines.ActionStarted();
        lines.Observe(Enemy(0xa0, -52, 300, 800));
        lines.ActionStarted();
        Action("Kandeon", Ally(1, -131, 300, 441));
        lines.Actions.Ended();

        Assert.Equal(["Enemy, 52", "Kandeon", "Strohl 131"], Said());
    }

    [Theory]
    [InlineData(110, true)] // 110 of 441 is under a quarter (110.25).
    [InlineData(111, false)]
    [InlineData(0, false)] // Knocked out says so instead.
    public void APartyMemberLeftUnderAQuarterOfMaxHpGetsTheirHpLast(int left, bool said)
    {
        Action("Raging Edge", Ally(1, -137, left, 441, BattleHit.WeakStyle), Ally(0, -116, 384, 500));
        lines.Actions.Ended();

        var outcome = left == 0 ? ", knocked out" : "";
        Assert.Equal(
            said
                ? ["Raging Edge", "116, 137. Strohl weak. Strohl 110 HP."]
                : ["Raging Edge", $"116, 137. Strohl weak{outcome}."],
            Said());
    }

    [Fact]
    public void AnEnemysBarIsSaidInEighthsWhenItCrossesOne()
    {
        lines.Enemies(0x50, [0xa0, 0xb0, 0xc0]);
        // 800 to 300 of 800: eight eighths to three. 790 to 780: still eight. 100 to 0: defeated, no bar.
        Action("Slam Shatter",
            Enemy(0xa0, -500, 300, 800), Enemy(0xb0, -10, 780, 800), Enemy(0xc0, -100, 0, 800));
        lines.Actions.Ended();

        Assert.Equal(["Slam Shatter", "500, 10, 100. Third enemy defeated. First enemy about 3 eighths left."], Said());
    }

    [Theory]
    [InlineData(1, 800, 1)]
    [InlineData(100, 800, 1)]
    [InlineData(101, 800, 2)]
    [InlineData(800, 800, 8)]
    [InlineData(0, 800, 0)]
    public void ABarRoundsUpSoAUnitStandingShowsAnEighth(int hp, int max, int steps) =>
        Assert.Equal(steps, EnemyBar.Steps(hp, max));

    [Fact]
    public void AMoveThatHitsNothingSaysItsName()
    {
        lines.ActionStarted();
        lines.Actions.Named("Tarukaja");
        lines.ActionStarted();

        Assert.Equal(["Tarukaja"], Said());
    }

    [Fact]
    public void AMoveTheGameStatesInTextLeavesItsNameUnsaid()
    {
        // 2026-12-03 (#1449): "Charge", then the game's "…is powering up!". Now the name is said, nothing after it.
        Action("Charge", Ally(0, 0, 500));
        lines.Actions.BannerSaid();
        lines.ActionStarted();

        Assert.Equal(["Charge"], Said());
    }

    [Fact]
    public void ABannerLineNotSaidLeavesTheNameSaid()
    {
        Action("Charge", Ally(0, 0, 500));
        lines.Actions.BannerSaid(heard: false);
        lines.ActionStarted();

        Assert.Equal(["Charge"], Said());
    }

    [Fact]
    public void TheEndLayoutEndsTheLastAction()
    {
        Action("Slam Shatter", Enemy(0xa0, -495, 0), Enemy(0xb0, -516, 100));
        lines.Actions.Played(new LayoutAnimation(BattleEndLine.Layout, BattleEndLine.VictoryAnimation));

        // Named as the line is made: the first enemy is "First enemy" once the second is known.
        Assert.Equal(["Slam Shatter", "495, 516. First enemy defeated."], Said());
    }

    [Fact]
    public void TheBattlesEndSaysTheLastActionWhileItsEnemiesAreStillNamed()
    {
        Action("Slam Shatter", Enemy(0xa0, -495, 0), Enemy(0xb0, -516, 100));
        lines.BattleOver();

        Assert.Equal(["Slam Shatter", "495, 516. First enemy defeated."], Said());
    }

    [Fact]
    public void OffEachHitIsSaidAsItLandsAndTheNameGoesItsOwnWay()
    {
        var off = Lines(announcer, on: false);

        off.ActionStarted();
        Assert.False(off.Actions.Named("Myriad Shots"));
        off.Observe(Ally(3, -125, 400));
        off.Observe(Ally(2, -148, 300));
        Assert.False(off.Actions.Note(Ally(2, -148, 300), "Anxiety"));
        off.ActionStarted();

        Assert.Equal(["Hulkenberg 125", "Basilio 148"], Said());
    }

    [Fact]
    public void EachActionLineIsKeptWhileItWaitsHoweverLong()
    {
        var clock = new StepClock();
        var progress = new Progress { Speaking = true };
        var speech = new RecordingAnnouncer();
        using var policy = new SpeechPolicy(speech, progress, () => true, clock);
        var kept = Lines(policy);

        // #1437's rule dropped Raging Edge's waiting hits when Kandeon's banner came; each action's line is its own set.
        kept.ActionStarted();
        kept.Observe(Ally(3, -91, 400));
        kept.Observe(Ally(2, -170, 200));
        kept.ActionStarted();
        kept.Observe(Ally(1, -131, 300));
        kept.Observe(Ally(0, -40, 300));
        kept.ActionStarted();
        clock.Advance(SpeechPolicy.StaleAfter + TimeSpan.FromSeconds(1));
        for (var turn = 0; turn < 3; turn++)
        {
            progress.Speaking = false;
            clock.Advance(PacedBackend.Settle);
            policy.Flush();
            progress.Speaking = true;
        }

        Assert.Equal(["170, 91.", "40, 131."], speech.Said.Select(said => said.Text));
    }

    [Fact]
    public void SeveralHitsOnOneTargetKeepItsName()
    {
        Action("Twin Slash", Enemy(0xa0, -50, 300), Enemy(0xa0, -60, 240));
        lines.Actions.Ended();

        Assert.Equal(["Twin Slash", "Enemy 50, 60."], Said());
    }

    [Fact]
    public void YourTurnWaitsBehindTheLastActionThroughTheSpeechPolicy()
    {
        // #1449: "Second ally, 131" was cut 100 ms later by "Your turn, 4 actions".
        var clock = new StepClock();
        var progress = new Progress { Speaking = true };
        var speech = new RecordingAnnouncer();
        using var policy = new SpeechPolicy(speech, progress, () => true, clock);
        var kept = Lines(policy);
        var icons = new Icons { Now = new TurnIcons(TurnIcons.EnemySide, 3, 0) };
        var turns = new TurnLine(icons, new Scene(), policy, time)
        {
            TurnStarting = _ => kept.Actions.Ended(),
            WaitsForActions = () => true,
        };
        void Frames()
        {
            for (var at = 0; at < 10; at++)
            {
                time.Advance(50);
                turns.Keys([]);
            }
        }

        Frames();
        kept.ActionStarted();
        kept.Actions.Named("Kandeon");
        kept.Observe(Ally(1, -131, 3, 441));
        icons.Now = new TurnIcons(TurnIcons.PlayerSide, 4, 0);
        Frames();
        for (var turn = 0; turn < 4; turn++)
        {
            progress.Speaking = false;
            clock.Advance(PacedBackend.Settle);
            policy.Flush();
            progress.Speaking = true;
        }

        Assert.Equal(
            ["Kandeon", "Strohl 131. Strohl 3 HP.", "Your turn, 4 actions"],
            speech.Said.Select(said => said.Text).Where(text => text != "Enemy turn"));
    }

    [Fact]
    public void TheAmbushReplaysInOrderWithEveryAction()
    {
        // #1449, mark 12: "Enemy turn" just before "Ambushed" (1606481), four enemy actions, then "Your turn".
        var icons = new Icons();
        var turns = new TurnLine(icons, new Scene(), announcer, time)
        {
            TurnStarting = _ => lines.Actions.Ended(),
            WaitsForActions = () => true,
            AmbushSaysIt = () => true,
        };
        var start = new BattleStartLine(announcer) { AmbushPlayed = turns.Ambushed };
        void Frames()
        {
            for (var at = 0; at < 10; at++)
            {
                time.Advance(50);
                turns.Keys([]);
            }
        }

        icons.Now = new TurnIcons(TurnIcons.EnemySide, 3, 0);
        Frames();
        start.Played(new LayoutAnimation(BattleStartLine.Layout, BattleStartLine.AmbushAnimation));
        Action("Myriad Shots",
            Ally(3, -125, 400, 525, BattleHit.WeakStyle), Ally(2, -148, 300, 450), Ally(1, -170, 271, 441),
            Ally(0, -98, 500, 598));
        lines.Actions.Note(Ally(2, -148, 300), "Anxiety");
        Action("Charge", Enemy(0xa0, 0, 3000));
        announcer.Announce(new Announcement("Spear Scourge Malmorta is powering up!", Interrupt: false));
        lines.Actions.BannerSaid();
        Action("Raging Edge",
            Ally(3, -91, 309, 525), Ally(2, -170, 130, 450), Ally(1, -137, 134, 441), Ally(0, -116, 384, 598));
        Action("Kandeon", Ally(1, -131, 3, 441));
        // The enemy turn lasted 14 s (1605620 to 1620005 ms): longer than the first enemy turn waits for the wipe.
        for (var waited = 0; waited < TurnLine.AmbushWaitMilliseconds * 2; waited += 500)
        {
            Frames();
        }
        icons.Now = new TurnIcons(TurnIcons.PlayerSide, 4, 0);
        Frames();

        Assert.Equal(
        [
            "Ambushed",
            "Myriad Shots",
            "98, 170, 148, 125. Hulkenberg weak. Basilio Anxiety.",
            "Charge",
            "Spear Scourge Malmorta is powering up!",
            "Raging Edge",
            "116, 137, 170, 91.",
            "Kandeon",
            "Strohl 131. Strohl 3 HP.",
            "Your turn, 4 actions",
        ], Said());
        Assert.False(announcer.Said[^1].Interrupt);
    }

    // #1486, the 2026-12-04 log: the Opening Volley's banner (1720885 ms), the player's turn icons (1721442), its three
    // hits (1722555 to 1722628), then the command panel coming back (1723333). It was said as "Opening Volley", then
    // "Your turn", then "475, 422, 372. Sword Scourge Malmorta about 6 eighths left. …" 17 s later.
    [Fact]
    public void TheOpeningVolleyIsSaidWithItsNameBeforeYourTurn()
    {
        var icons = new Icons();
        var turns = new TurnLine(icons, new Scene(), announcer, time)
        {
            TurnStarting = lines.Actions.TurnStarted,
            WaitsForActions = () => true,
            HeldByActions = lines.Actions.HoldBehind,
        };
        lines.Enemies(0x50, [0xa0, 0xb0, 0xc0]);

        lines.ActionStarted();
        lines.Actions.Named("Opening Volley");
        icons.Now = new TurnIcons(TurnIcons.PlayerSide, 4, 0);
        for (var at = 0; at < 10; at++)
        {
            time.Advance(50);
            turns.Keys([]);
        }
        Assert.Equal(["Opening Volley"], Said());
        lines.Observe(Enemy(0xc0, -372, 828, 1200));
        lines.Observe(Enemy(0xb0, -422, 898, 1320));
        lines.Observe(Enemy(0xa0, -475, 906, 1440));
        lines.Actions.Ended();

        Assert.Equal(["Opening Volley", "475, 422, 372. All about 6 eighths left.", "Your turn, 4 actions"], Said());
    }

    // #1486's leftover: only the battle's first turn keeps a hitless action open (every such case in the logs was the
    // Opening Volley, id 225, at the battle's first turn). A buff before a later turn is said at once, then "Your turn",
    // not ~2 s later when the command panel comes back.
    [Fact]
    public void AHitlessActionBeforeALaterTurnDoesNotHoldYourTurn()
    {
        var icons = new Icons { Now = new TurnIcons(TurnIcons.EnemySide, 3, 0) };
        var turns = new TurnLine(icons, new Scene(), announcer, time)
        {
            TurnStarting = lines.Actions.TurnStarted,
            WaitsForActions = () => true,
            HeldByActions = lines.Actions.HoldBehind,
        };
        void Frames()
        {
            for (var at = 0; at < 10; at++)
            {
                time.Advance(50);
                turns.Keys([]);
            }
        }

        Frames();
        lines.ActionStarted();
        lines.Actions.Named("Rakukaja");
        icons.Now = new TurnIcons(TurnIcons.PlayerSide, 4, 0);
        Frames();

        Assert.Equal(["Enemy turn", "Rakukaja", "Your turn, 4 actions"], Said());
    }

    [Fact]
    public void ATurnStartEndsAnActionWithHitsOrAMoveTheGameSaid()
    {
        Action("Kandeon", Ally(1, -131, 3, 441));
        lines.Actions.TurnStarted(battlesFirst: true);
        Assert.False(lines.Actions.HoldBehind(new Announcement("Your turn", Interrupt: false)));

        lines.ActionStarted();
        lines.Actions.Named("Charge");
        lines.Actions.BannerSaid();
        lines.Actions.TurnStarted(battlesFirst: true);
        Assert.False(lines.Actions.HoldBehind(new Announcement("Enemy turn", Interrupt: false)));

        Assert.Equal(["Kandeon", "Strohl 131. Strohl 3 HP.", "Charge"], Said());
    }

    [Fact]
    public void OffNoTurnLineIsHeld()
    {
        var off = Lines(announcer, on: false);
        off.ActionStarted();
        off.Actions.Named("Opening Volley");
        off.Actions.TurnStarted(battlesFirst: true);

        Assert.False(off.Actions.HoldBehind(new Announcement("Your turn", Interrupt: false)));
    }

    // #855: the group's level once only when every enemy hit shows it; a defeat or a different level says each.
    [Fact]
    public void BarsAreSaidOnceForTheGroupOnlyWhenEveryEnemyHitSharesTheLevel()
    {
        lines.Enemies(0x50, [0xa0, 0xb0, 0xc0]);
        Action("Slam Shatter", Enemy(0xa0, -500, 300, 800), Enemy(0xb0, -500, 300, 800), Enemy(0xc0, -800, 0, 800));
        Action("Slam Shatter", Enemy(0xa0, -200, 100, 800), Enemy(0xb0, -100, 200, 800));
        lines.Actions.Ended();

        Assert.Equal(
        [
            "Slam Shatter",
            "500, 500, 800. Third enemy defeated. First 3, second 3 eighths.",
            "Slam Shatter",
            "200, 100. First 1, second 2 eighths.",
        ], Said());
    }

    // #1555, the 2026-12-04 second session (1485564 ms): "Opening Volley: 448, 475, 384. Spear Scourge Malmorta about 5
    // eighths left. Second enemy about 6 eighths left. Third enemy about 6 eighths left." (24 words). Max HP made up.
    [Fact]
    public void SeveralBarsAreOneSummaryByPositionWithNoNames()
    {
        lines.Enemies(0x50, [0xa0, 0xb0, 0xc0]);
        lines.NameEnemyAt(0, "Spear Scourge Malmorta");
        Action("Opening Volley", Enemy(0xa0, -448, 500, 800), Enemy(0xb0, -475, 600, 800), Enemy(0xc0, -384, 600, 800));
        lines.Actions.Ended();

        Assert.Equal(["Opening Volley", "448, 475, 384. First 5, second 6, third 6 eighths."], Said());
        Assert.True(Words(Said()[1]) <= 15);
    }

    // #1555, the same session (1533495 ms): "Slam Shatter: 537, 526, 516, 26 healed. Spear Scourge Malmorta weak. Sword
    // Scourge Malmorta weak. Bow Scourge Malmorta weak. Spear Scourge Malmorta about 2 eighths left. …" (40 words). The
    // 26 was an ally healed by an accessory; which ally is made up.
    [Fact]
    public void AStatusEveryEnemyHitSharesIsSaidOnceAndAnAllysHealIsItsOwnLine()
    {
        lines.Enemies(0x50, [0xa0, 0xb0, 0xc0]);
        lines.NameEnemyAt(0, "Spear Scourge Malmorta");
        lines.NameEnemyAt(1, "Sword Scourge Malmorta");
        lines.NameEnemyAt(2, "Bow Scourge Malmorta");
        Action("Slam Shatter",
            Enemy(0xa0, -537, 200, 800, BattleHit.WeakStyle), Enemy(0xb0, -526, 300, 800, BattleHit.WeakStyle),
            Enemy(0xc0, -516, 200, 800, BattleHit.WeakStyle), Ally(2, 26, 300, 500));
        lines.Actions.Ended();

        Assert.Equal(
            ["Slam Shatter", "537, 526, 516. All weak. First 2, second 3, third 2 eighths.", "Basilio healed 26"],
            Said());
        Assert.True(Words(Said()[1]) <= 15);
    }

    [Fact]
    public void APartOnlySomeEnemiesShareIsSaidPerEnemyAndOneBarByPlace()
    {
        lines.Enemies(0x50, [0xa0, 0xb0]);
        lines.NameEnemyAt(1, "Sword Scourge Malmorta");
        Action("Slam Shatter",
            Enemy(0xa0, -537, 0, 800, BattleHit.WeakStyle), Enemy(0xb0, -526, 700, 800, BattleHit.WeakStyle));
        lines.Actions.Ended();

        Assert.Equal(
            ["Slam Shatter", "537, 526. All weak. First enemy defeated. Second enemy about 7 eighths left."], Said());
    }

    // 2026-12-04c: the cursor said "Feral Hundo, 1 of 1" at the start, then the action line "Mage Fire: Enemy, 69,
    // defeated". The name the cursor gave is the hit's label; a bar stays by place (#1555).
    [Fact]
    public void AHitOnAnEnemyTheCursorNamedSaysItsName()
    {
        lines.Enemies(0x50, [0xa0]);
        lines.NameEnemyAt(0, "Feral Hundo");
        Action("Mage Fire", Enemy(0xa0, -69, 0, 80));
        lines.Actions.Ended();

        Assert.Equal(["Mage Fire", "Feral Hundo, 69, defeated"], Said());
    }

    [Fact]
    public void SeveralHitsOnANamedEnemyKeepItsNameAndItsBarItsPlace()
    {
        lines.Enemies(0x50, [0xa0, 0xb0]);
        lines.NameEnemyAt(0, "Feral Hundo");
        Action("Myriad Shots", Enemy(0xa0, -10, 70, 80), Enemy(0xa0, -20, 50, 80));
        lines.Actions.Ended();

        Assert.Equal(["Myriad Shots", "Feral Hundo 10, 20. First enemy about 5 eighths left."], Said());
    }

    [Fact]
    public void EveryEnemyDefeatedIsSaidOnce()
    {
        Action("Slam Shatter", Enemy(0xa0, -495, 0), Enemy(0xb0, -516, 0));
        lines.Actions.Ended();

        Assert.Equal(["Slam Shatter", "495, 516. All defeated."], Said());
    }

    [Fact]
    public void AHealOnlyActionKeepsItsNumbers()
    {
        Action("Media", Ally(1, 120, 400, 500), Ally(2, 130, 400, 500));
        lines.Actions.Ended();

        Assert.Equal(["Media", "120 healed, 130 healed."], Said());
    }

    [Fact]
    public void HealsOnOneAllyAreSummedAndARevivedAllyKeepsItsNumber()
    {
        Action("Slam Shatter",
            Enemy(0xa0, -537, 300), Ally(2, 10, 290, 500), Ally(2, 16, 306, 500), Ally(1, 200, 200, 500));
        lines.Actions.Ended();

        Assert.Equal(["Slam Shatter", "537, 200 healed. Strohl revived.", "Basilio healed 26"], Said());
    }

    [Fact]
    public void AnEnemyHealedToNearlyFullSaysSoInTheSummary()
    {
        lines.Enemies(0x50, [0xa0, 0xb0]);
        Action("Drain", Enemy(0xa0, 500, 790, 800), Enemy(0xb0, -500, 300, 800));
        lines.Actions.Ended();

        Assert.Equal(["Drain", "500 healed, 500. First nearly full, second 3 eighths."], Said());
    }

    private static int Words(string line) => line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

    private sealed class Icons : IBattleTurnIcons
    {
        public TurnIcons? Now { get; set; }

        public TurnIcons? Read() => Now;
    }

    private sealed class Scene : IBattleScene
    {
        public bool InBattle() => true;
    }
}
