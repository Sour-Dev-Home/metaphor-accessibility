using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The turn line (#252): a side's turn starting is said once, from the turn icons read on input reads, as the
/// 2026-11-22 Debug log's icon values ran. Made-up sequences shaped like that log.</summary>
[Trait("Category", "Unit")]
public sealed class TurnLineTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly Icons icons = new();
    private readonly Scene scene = new() { On = true };
    private readonly TurnLine line;

    public TurnLineTests() => line = new TurnLine(icons, scene, announcer, time);

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    // Input reads, one each 50 ms frame, over the given time.
    private void Frames(long milliseconds, TurnLine? on = null)
    {
        for (var at = 0L; at < milliseconds; at += 50)
        {
            time.Advance(50);
            (on ?? line).Keys([]);
            (on ?? line).Pad(0, 0, made: true);
        }
    }

    [Fact]
    public void APlayerTurnThenAnEnemyTurnAreEachSaidOnceCuttingOffTheQueue()
    {
        icons.Now = new TurnIcons(0, 4, 0);
        Frames(300);
        icons.Now = new TurnIcons(1, 3, 0);
        Frames(300);
        icons.Now = new TurnIcons(1, 2, 0);
        Frames(300);

        Assert.Equal(["Your turn, 4 actions", "Enemy turn"], Said());
        // #252, by ear 2026-11-23: queued, a later turn's line came behind 17 hit lines.
        Assert.True(announcer.Said[1].Interrupt);
    }

    // #1449: with action lines on, a turn starting says the last action's line first and waits behind it.
    [Fact]
    public void WithActionLinesATurnStartEndsTheLastActionAndQueuesBehindIt()
    {
        var waits = new TurnLine(icons, scene, announcer, time)
        {
            TurnStarting = _ => announcer.Announce(new Announcement("Last action", Interrupt: false)),
            WaitsForActions = () => true,
        };
        icons.Now = new TurnIcons(1, 3, 0);
        Frames(300, waits);
        icons.Now = new TurnIcons(0, 4, 0);
        Frames(300, waits);

        Assert.Equal(["Last action", "Enemy turn", "Last action", "Your turn, 4 actions"], Said());
        Assert.False(announcer.Said[3].Interrupt);
        // A kind and a set of its own, so the speech policy queues it rather than passing it on ahead of them.
        Assert.Equal(SpeechKind.BattleEvent, announcer.Said[3].Kind);
        Assert.StartsWith("turn ", announcer.Said[3].Set?.Source, StringComparison.Ordinal);
        Assert.NotEqual(announcer.Said[1].Set?.Source, announcer.Said[3].Set?.Source);
        Assert.True(announcer.Said[3].Lasting);
    }

    // #1449, 2026-12-03: "Enemy turn" came just before "Ambushed"; an ambush's first turn is left to "Ambushed".
    [Fact]
    public void AnAmbushsFirstEnemyTurnIsLeftToAmbushed()
    {
        var ambush = new TurnLine(icons, scene, announcer, time) { AmbushSaysIt = () => true };
        icons.Now = new TurnIcons(1, 3, 0);
        Frames(300, ambush);
        icons.Now = new TurnIcons(0, 4, 0);
        Frames(300, ambush);
        icons.Now = new TurnIcons(1, 3, 0);
        Frames(300, ambush);

        Assert.Equal(["Your turn, 4 actions", "Enemy turn"], Said());
    }

    private TurnLine Ambush(List<(string Text, string Why)> dropped) => new(icons, scene, announcer, time)
    {
        AmbushSaysIt = () => true,
        Dropped = (said, why) => dropped.Add((said.Text, why)),
    };

    [Fact]
    public void TheAmbushTablesFirstEnemyTurnIsDroppedAsAmbushedFollowsAndTheDropIsTold()
    {
        // #1449, mark 12 (ambush-speech-2026-12-03): "Enemy turn" at 1605620 ms, then "Ambushed" at 1606481, 861 ms later.
        var dropped = new List<(string Text, string Why)>();
        var ambush = Ambush(dropped);
        icons.Now = new TurnIcons(1, 3, 0);
        Frames(50 + 861, ambush);
        ambush.Ambushed();
        Frames(TurnLine.AmbushWaitMilliseconds * 2, ambush);

        Assert.Empty(Said());
        Assert.Equal([("Enemy turn", "ambush")], dropped);
    }

    [Fact]
    public void AnAmbushHeardJustBeforeTheFirstEnemyTurnDropsItToo()
    {
        var dropped = new List<(string Text, string Why)>();
        var ambush = Ambush(dropped);
        ambush.Ambushed();
        icons.Now = new TurnIcons(1, 3, 0);
        Frames(TurnLine.AmbushWaitMilliseconds * 2, ambush);

        Assert.Empty(Said());
        Assert.Equal([("Enemy turn", "ambush")], dropped);
    }

    [Fact]
    public void AMissedAmbushWipeStillSaysTheFirstEnemyTurnOnceTheWaitIsOver()
    {
        // #1459's reviewer: with the wipe missed, an enemy-first battle said no first turn at all.
        var ambush = Ambush([]);
        icons.Now = new TurnIcons(1, 3, 0);
        Frames(TurnLine.AmbushWaitMilliseconds - 100, ambush);
        Assert.Empty(Said());
        Frames(200, ambush);

        Assert.Equal(["Enemy turn"], Said());
        Assert.False(announcer.Said[0].Interrupt);
    }

    [Fact]
    public void ABattlesFirstTurnLineQueuesBehindTheBattleStartLines()
    {
        // #772, by ear 2026-11-29: "All 3 enemies stunned" and "Opening Volley" were cut off by "Your turn, 4 actions".
        announcer.Announce(new Announcement("All 3 enemies stunned", Interrupt: false));
        announcer.Announce(new Announcement("Opening Volley", Interrupt: false));
        icons.Now = new TurnIcons(0, 4, 0);
        Frames(300);

        Assert.Equal(["All 3 enemies stunned", "Opening Volley", "Your turn, 4 actions"], Said());
        Assert.All(announcer.Said, said => Assert.False(said.Interrupt));
    }

    [Fact]
    public void ANewBattlesFirstTurnQueuesAgainAfterTheSceneLeftBattle()
    {
        icons.Now = new TurnIcons(0, 4, 0);
        Frames(300);
        icons.Now = new TurnIcons(1, 3, 0);
        Frames(300);
        scene.On = false;
        Frames(2000);
        scene.On = true;
        icons.Now = new TurnIcons(0, 4, 0);
        Frames(2000);

        Assert.Equal(["Your turn, 4 actions", "Enemy turn", "Your turn, 4 actions"], Said());
        Assert.Equal([false, true, false], announcer.Said.Select(said => said.Interrupt));
    }

    // #2145, 2026-12-17: the scene read out of battle for one question as the mine boss's intro resumed, and the first
    // turn was said again.
    [Fact]
    public void TheSceneReadOutOfBattleForOneQuestionIsTheSameBattle()
    {
        icons.Now = new TurnIcons(0, 3, 0);
        Frames(TurnLine.AskSceneEveryMilliseconds);
        scene.On = false;
        Frames(TurnLine.AskSceneEveryMilliseconds);
        scene.On = true;
        Frames(2000);

        Assert.Equal(["Your turn, 3 actions"], Said());
    }

    [Fact]
    public void ANewBattleWithTheSameIconsAsTheLastOneStillSaysItsFirstTurnQueued()
    {
        icons.Now = new TurnIcons(0, 4, 0);
        Frames(300);
        scene.On = false;
        Frames(2000);
        scene.On = true;
        Frames(2000);

        Assert.Equal(["Your turn, 4 actions", "Your turn, 4 actions"], Said());
        Assert.False(announcer.Said[1].Interrupt);
    }

    [Fact]
    public void ADebugLogGetsEachReadThatDiffersFromTheOneBefore()
    {
        // #254: by ear on 2026-11-23 a mid-turn gain was never said; the log shows what the icons read.
        var logged = new List<string>();
        var logging = new TurnLine(icons, scene, announcer, time) { Log = logged.Add };
        icons.Now = new TurnIcons(0, 3, 2);
        for (var frame = 0; frame < 6; frame++)
        {
            time.Advance(50);
            logging.Keys([]);
        }
        icons.Now = new TurnIcons(0, 2, 3);
        time.Advance(150);
        logging.Keys([]);

        Assert.Equal(["icons side=0 full=3 half=2", "icons side=0 full=2 half=3"], logged);
    }

    [Fact]
    public void AChangeInThePlayersIconsMidTurnSaysTheNewCountOnceSettled()
    {
        icons.Now = new TurnIcons(0, 3, 2);
        Frames(300);
        // One full icon spent turns half, and a skill gains two (#695, by ear 2026-11-23): read in two steps.
        icons.Now = new TurnIcons(0, 2, 3);
        Frames(100);
        icons.Now = new TurnIcons(0, 2, 5);
        Frames(TurnLine.SettleMilliseconds + 100);

        Assert.Equal(["Your turn, 3 actions, 2 half actions", "2 actions, 5 half actions"], Said());
        Assert.False(announcer.Said[^1].Interrupt);
    }

    // #695, 2026-12-01's session (game build 548ddc95…): a weak hit took 4 full icons to 3 and a half; a plain hit
    // then spent the half (2 and a half to 2).
    [Fact]
    public void WithGainsOnAWeakHitsHalfIconIsSaidBeforeTheCount()
    {
        var gains = new TurnLine(icons, scene, announcer, time) { GainsOn = () => true };
        icons.Now = new TurnIcons(0, 4, 0);
        Frames(300, gains);
        icons.Now = new TurnIcons(0, 3, 1);
        Frames(TurnLine.SettleMilliseconds + 100, gains);
        icons.Now = new TurnIcons(0, 3, 0);
        Frames(TurnLine.SettleMilliseconds + 100, gains);

        Assert.Equal(["Your turn, 4 actions", "Half turn gained, 3 actions, 1 half action", "3 actions"], Said());
    }

    [Fact]
    public void WithGainsOffAWeakHitSaysTheCountAlone()
    {
        icons.Now = new TurnIcons(0, 4, 0);
        Frames(300);
        icons.Now = new TurnIcons(0, 3, 1);
        Frames(TurnLine.SettleMilliseconds + 100);

        Assert.Equal(["Your turn, 4 actions", "3 actions, 1 half action"], Said());
    }

    // Measured against an ordinary action's cost: a half icon if there is one, else a full one
    // (docs/findings/turn-icon-count-changes-static.md, halves first; heard 2026-12-01).
    [Theory]
    [InlineData(4, 0, 3, 0, null)]
    [InlineData(2, 1, 2, 0, null)]
    [InlineData(4, 0, 3, 1, "Half turn gained")]
    [InlineData(2, 1, 2, 1, "Half turn gained")]
    [InlineData(3, 2, 2, 5, "Turn gained")]
    [InlineData(4, 0, 2, 0, "Turn lost")]
    [InlineData(4, 0, 2, 1, "Half turn lost")]
    [InlineData(4, 0, 4, 1, "1 and a half turns gained")]
    [InlineData(4, 0, 1, 0, "2 turns lost")]
    public void TheChangeIsSaidAgainstAnOrdinaryActionsCost(
        int fullBefore, int halfBefore, int fullAfter, int halfAfter, string? expected) =>
        Assert.Equal(expected,
            TurnLine.Gain(new TurnIcons(0, fullBefore, halfBefore), new TurnIcons(0, fullAfter, halfAfter)));

    [Fact]
    public void ACountThatComesBackBeforeItSettlesSaysNothing()
    {
        icons.Now = new TurnIcons(0, 3, 1);
        Frames(300);
        icons.Now = new TurnIcons(0, 3, 0);
        Frames(100);
        icons.Now = new TurnIcons(0, 3, 1);
        Frames(TurnLine.SettleMilliseconds + 100);

        Assert.Equal(["Your turn, 3 actions, 1 half action"], Said());
    }

    [Fact]
    public void TheEnemysIconsChangingSaysNothing()
    {
        icons.Now = new TurnIcons(1, 3, 0);
        Frames(300);
        icons.Now = new TurnIcons(1, 2, 1);
        Frames(TurnLine.SettleMilliseconds + 100);

        Assert.Equal(["Enemy turn"], Said());
    }

    [Theory]
    [InlineData(1, 0, "1 action")]
    [InlineData(3, 3, "3 actions, 3 half actions")]
    [InlineData(0, 2, "0 actions, 2 half actions")]
    [InlineData(0, 1, "0 actions, 1 half action")]
    [InlineData(2, 1, "2 actions, 1 half action")]
    public void TheCountSaysActionsThenHalves(int full, int half, string expected) =>
        Assert.Equal(expected, TurnLine.Count(new TurnIcons(0, full, half)));

    [Fact]
    public void ARefillOnTheSameSideIsANewTurn()
    {
        icons.Now = new TurnIcons(0, 4, 0);
        Frames(200);
        icons.Now = new TurnIcons(0, 0, 0);
        Frames(200);
        icons.Now = new TurnIcons(0, 3, 0);
        Frames(200);

        Assert.Equal(["Your turn, 4 actions", "Your turn, 3 actions"], Said());
    }

    [Fact]
    public void NothingIsReadOrSaidOutOfBattle()
    {
        scene.On = false;
        icons.Now = new TurnIcons(0, 4, 0);
        Frames(3000);

        Assert.Empty(Said());
        Assert.Equal(0, icons.Reads);
    }

    [Fact]
    public void TheIconsAreReadAtMostEveryTenthOfASecond()
    {
        icons.Now = new TurnIcons(1, 3, 0);
        Frames(1000);

        Assert.InRange(icons.Reads, 1, (int)(1000 / TurnLine.ReadEveryMilliseconds));
    }

    [Fact]
    public void AnUnreadableTurnSaysNothing()
    {
        icons.Now = null;
        Frames(500);

        Assert.Empty(Said());
    }

    [Theory]
    [InlineData(0, 4, 0, "Your turn, 4 actions")]
    [InlineData(0, 1, 0, "Your turn, 1 action")]
    [InlineData(0, 3, 1, "Your turn, 3 actions, 1 half action")]
    [InlineData(0, 0, 3, "Your turn, 0 actions, 3 half actions")]
    [InlineData(1, 3, 0, "Enemy turn")]
    public void EachTurnSaysItsSideAndActions(int side, int full, int half, string expected) =>
        Assert.Equal(expected, TurnLine.Says(new TurnIcons(side, full, half)));

    private sealed class Icons : IBattleTurnIcons
    {
        public TurnIcons? Now { get; set; }

        public int Reads { get; private set; }

        public TurnIcons? Read()
        {
            Reads++;
            return Now;
        }
    }

    private sealed class Scene : IBattleScene
    {
        public bool On { get; set; }

        public bool InBattle() => On;
    }
}
