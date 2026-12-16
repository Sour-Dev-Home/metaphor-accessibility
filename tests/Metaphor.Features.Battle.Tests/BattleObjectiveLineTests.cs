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

    // A flag stays set after its battle (logged 2026-12-15), so a later battle must not say it.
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
        Frames(line, 4000);
        scene.On = false;
        Frames(line, 1000);
        scene.On = true;
        Frames(line, 4000);

        Assert.Equal(["Objective: Beat the leader", "Objective: Beat the leader"], Said());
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
        for (var at = 0; at < 2000; at += 50)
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
