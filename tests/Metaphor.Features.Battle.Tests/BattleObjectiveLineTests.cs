using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The battle's own objective (#2024): picked by the mission kind and the highest set battle flag, said once
/// after the player's first turn starts and again when it changes. Made-up objectives.</summary>
[Trait("Category", "Unit")]
public sealed class BattleObjectiveLineTests
{
    private const int FourthFlag = 0x3b0f;

    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly Icons icons = new() { Now = new TurnIcons(0, 3, 0) };
    private readonly Scene scene = new() { On = true };
    private readonly HashSet<int> set = [];
    private readonly MessageLibrary library = new();
    private readonly BattleObjective objective;
    private int? kind = BattleObjective.BattleKind;
    private int? unread;
    private long? window = 0;

    public BattleObjectiveLineTests()
    {
        library.Compiled(Message(1, "Win the first") + Message(4, "Beat the leader") + Message(61, "Win the last"));
        objective = new BattleObjective(
            () => kind, flag => flag == unread ? null : set.Contains(flag), library,
            new TextCleaner(TextCleanerRules.None));
    }

    private static string Message(int number, string text) =>
        $"@MissionText_Battle_{number:00}\r\n{{\r\n{text}\r\n<WAIT>\r\n}}\r\n";

    private BattleObjectiveLine Line(Func<Announcement, bool>? held = null) =>
        new(objective, icons, scene, announcer, time) { HeldByActions = held ?? (_ => false) };

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Frames(BattleObjectiveLine line, long milliseconds)
    {
        for (var at = 0L; at < milliseconds; at += 50)
        {
            time.Advance(50);
            line.WindowRead(window);
            line.Keys([]);
            line.Pad(0, 0, made: true);
        }
    }

    [Theory]
    [InlineData(0x3b0c, "MissionText_Battle_01")]
    [InlineData(FourthFlag, "MissionText_Battle_04")]
    [InlineData(0x3b48, "MissionText_Battle_61")]
    public void AFlagNamesItsRowsLabel(int flag, string label)
    {
        set.Add(flag);

        Assert.Equal(label, objective.Label());
    }

    [Fact]
    public void TheHighestSetFlagWinsAndFlagsOutsideTheRangeDontCount()
    {
        set.UnionWith([0x3b0b, 0x3b0c, FourthFlag, 0x3b49]);

        Assert.Equal("MissionText_Battle_04", objective.Label());
    }

    [Fact]
    public void AnUnreadHigherFlagGivesNoObjective()
    {
        set.Add(FourthFlag);
        unread = 0x3b20;

        Assert.Null(objective.Label());
    }

    // The mine boss's fight, and an ordinary one: the mission kind is the battle's, but no objective flag is set (#2130).
    [Fact]
    public void ABattleWithNoObjectiveFlagSaysNothing()
    {
        Frames(Line(), 5000);

        Assert.Empty(Said());
        Assert.Null(objective.Now());
    }

    // A flag stays set after its battle until the next one loads (logged 2026-12-15 and 2026-12-17).
    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public void ABattleWithAnotherMissionKindSaysNothing(int? other)
    {
        set.Add(FourthFlag);
        kind = other;

        Frames(Line(), 5000);

        Assert.Empty(Said());
        Assert.Null(objective.Now());
    }

    // A fight with no objective flag set says nothing; matters now the setting is on by default (#2130).
    [Fact]
    public void ABattleWithNoObjectiveFlagSaysNothing()
    {
        Frames(Line(), 5000);

        Assert.Empty(Said());
        Assert.Null(objective.Now());
    }

    [Fact]
    public void ItIsSaidOnceAfterTheFirstPlayerTurnStartsQueuedAndLasting()
    {
        set.Add(FourthFlag);
        var line = Line();
        icons.Now = new TurnIcons(1, 3, 0);
        Frames(line, 5000);
        Assert.Empty(Said());

        icons.Now = new TurnIcons(0, 3, 0);
        Frames(line, BattleObjectiveLine.AfterTurnMilliseconds);
        Assert.Empty(Said());
        Frames(line, 20000);

        var said = Assert.Single(announcer.Said);
        Assert.Equal("Objective: Beat the leader", said.Text);
        Assert.False(said.Interrupt);
        Assert.Equal(SpeechKind.BattleEvent, said.Kind);
        Assert.True(said.Lasting);
        // Without a set of its own, the next battle event would take its place while it waits (SpeechPolicy).
        Assert.Equal("battle objective", said.Set?.Source);
    }

    // Whatever the two controls' polls were doing when the battle began, the turn line goes first.
    [Theory]
    [InlineData(0)]
    [InlineData(250)]
    [InlineData(500)]
    [InlineData(950)]
    public void TheTurnLineGoesFirst(long phase)
    {
        set.Add(FourthFlag);
        scene.On = false;
        var turn = new TurnLine(icons, scene, announcer, time);
        var line = Line();
        turn.Keys([]);
        time.Advance(phase);
        line.Keys([]);
        scene.On = true;
        for (var at = 0; at < 4000; at += 50)
        {
            time.Advance(50);
            line.Keys([]);
            turn.Keys([]);
        }

        Assert.Equal(["Your turn, 3 actions", "Objective: Beat the leader"], Said());
    }

    // The logged boss battle: its flag was set 1.9 s after "Your turn", and it changed nothing else.
    [Fact]
    public void AnObjectiveGivenMidTurnIsSaidThenANewOneIsToo()
    {
        var line = Line();
        Frames(line, 4000);
        Assert.Empty(Said());

        set.Add(FourthFlag);
        Frames(line, 4000);
        unread = 0x3b48;
        Frames(line, 1000);
        unread = null;
        Frames(line, 1000);
        set.Add(0x3b48);
        Frames(line, 1000);

        Assert.Equal(["Objective: Beat the leader", "Objective: Win the last"], Said());
    }

    [Fact]
    public void TheNextBattleSaysItsObjectiveAgain()
    {
        set.Add(FourthFlag);
        var line = Line();
        Frames(line, 5000);
        scene.On = false;
        Frames(line, BattleObjectiveLine.NewFightAfterMilliseconds + 500);
        scene.On = true;
        Frames(line, 5000);

        Assert.Equal(["Objective: Beat the leader", "Objective: Beat the leader"], Said());
    }

    // #2130: the logged boss fight read "not in battle" for about 200 ms before each of its player turns, and each one
    // said the objective again. Longer here, so a look surely sees it.
    [Fact]
    public void ItIsNotSaidAgainOnLaterTurnsOfTheSameFight()
    {
        set.Add(FourthFlag);
        var line = Line();
        Frames(line, 5000);
        for (var turn = 0; turn < 3; turn++)
        {
            icons.Now = new TurnIcons(1, 3, 0);
            scene.On = false;
            Frames(line, BattleObjectiveLine.LookEveryMilliseconds + 100);
            scene.On = true;
            Frames(line, 5000);
            icons.Now = new TurnIcons(0, 3, 0);
            Frames(line, 10000);
        }

        Assert.Equal(["Objective: Beat the leader"], Said());
    }

    // #2130: the logged boss fight's scripted line (MES_BE_*) opened the dialogue window 2.6 s after "Your turn" and
    // held it a minute; the objective waits for it to close.
    [Fact]
    public void AScriptedLineInTheFirstTurnGoesFirst()
    {
        set.Add(FourthFlag);
        var line = Line();
        Frames(line, 2600);
        window = 0x1234;
        Frames(line, 60000);
        Assert.Empty(Said());

        window = 0;
        Frames(line, BattleObjectiveLine.QuietAfterLineMilliseconds - 100);
        Assert.Empty(Said());
        Frames(line, 600);
        Assert.Equal(["Objective: Beat the leader"], Said());
        Frames(line, 20000);

        Assert.Single(Said());
    }

    // An unknown window can't hold the objective back, or a failed read would silence it.
    [Fact]
    public void AnUnknownWindowDoesNotHoldItBack()
    {
        set.Add(FourthFlag);
        window = null;

        Frames(Line(), 5000);

        Assert.Equal(["Objective: Beat the leader"], Said());
    }

    // A scripted line later than the wait still cuts the objective (logged 0.6 s after it); it comes back once, after
    // the line, and a line cutting that one too doesn't bring it back again.
    [Fact]
    public void AScriptedLineThatCutsItBringsItBackOnce()
    {
        set.Add(FourthFlag);
        var line = Line();
        UntilSaid(line, 1);
        Frames(line, 600);
        window = 0x1234;
        Frames(line, 3000);
        window = 0;
        UntilSaid(line, 2);
        Assert.Equal(["Objective: Beat the leader", "Objective: Beat the leader"], Said());

        Frames(line, 600);
        window = 0x1234;
        Frames(line, 3000);
        window = 0;
        Frames(line, 20000);

        Assert.Equal(2, Said().Count);
    }

    private void UntilSaid(BattleObjectiveLine line, int count)
    {
        for (var at = 0; at < 30000 && Said().Count < count; at += 50)
        {
            Frames(line, 50);
        }
    }

    // A line that opens once the objective was heard in full doesn't bring it back.
    [Fact]
    public void ALineAfterTheObjectiveWasHeardDoesNotBringItBack()
    {
        set.Add(FourthFlag);
        var line = Line();
        UntilSaid(line, 1);

        // About as long as "Objective: Beat the leader" takes to say.
        Frames(line, 2000);
        window = 0x1234;
        Frames(line, 3000);
        window = 0;
        Frames(line, 5000);

        Assert.Single(Said());
    }

    // #1486: the Opening Volley keeps "Your turn" until its hits are in; the objective stays behind both.
    [Fact]
    public void ATurnLineHeldBehindAnActionKeepsTheObjectiveBehindIt()
    {
        set.Add(FourthFlag);
        var hits = new HitLines(announcer, time, _ => null) { ActionsOn = () => true };
        var turn = new TurnLine(icons, scene, announcer, time)
        {
            TurnStarting = hits.Actions.TurnStarted,
            WaitsForActions = () => true,
            HeldByActions = hits.Actions.HoldBehind,
        };
        var line = Line(hits.Actions.HoldBehind);
        hits.ActionStarted();
        hits.Actions.Named("Opening Volley");
        for (var at = 0; at < BattleObjectiveLine.AfterTurnMilliseconds + 500; at += 50)
        {
            time.Advance(50);
            turn.Keys([]);
            line.Keys([]);
        }
        Assert.Equal(["Opening Volley"], Said());

        hits.Actions.Ended();

        Assert.Equal(["Opening Volley", "Your turn, 3 actions", "Objective: Beat the leader"], Said());
    }

    [Fact]
    public void AnObjectiveWithNoKnownTextSaysNothing()
    {
        set.Add(0x3b0d);

        Frames(Line(), 4000);

        Assert.Empty(Said());
    }

    [Theory]
    [InlineData(true, "Rowan 89 of 120. Objective: Beat the leader")]
    [InlineData(false, "Rowan 89 of 120")]
    public void TheStatusKeyEndsWithTheObjective(bool battleKind, string expected)
    {
        set.Add(FourthFlag);
        kind = battleKind ? BattleObjective.BattleKind : 5;
        var hits = new HitLines(new SilentAnnouncer(), time, _ => "Rowan");
        var status = new BattleStatus(
            new OneMember(), hits, scene, announcer, () => BattleBindings.Default, time)
        {
            Objective = objective.Now,
        };

        Assert.Equal(expected, status.Status());
    }

    private sealed class OneMember : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members() => [new PartyMember(0, 3, 89, 120)];
    }

    private sealed class Icons : IBattleTurnIcons
    {
        public TurnIcons? Now { get; set; }

        public TurnIcons? Read() => Now;
    }

    private sealed class Scene : IBattleScene
    {
        public bool On { get; set; }

        public bool InBattle() => On;
    }
}
