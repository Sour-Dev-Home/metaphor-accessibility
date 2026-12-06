using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Battle.Tests;

/// <summary>Replays the 2026-12-05 run 2 message log (game build 548ddc95…, Steam 18330018) through the hit lines, the
/// turn line and the end line together, each event at its logged millisecond, to check where the settled action line
/// (#1679) lands among the other lines. Before the settle, the weak defeating hit's line was queued at the next member's
/// panel, 1.4 s after the hit, behind "Half turn gained" and the target cursor's line, and heard 7.7 s after the hit.
/// Records, kinds, styles and numbers are the log's (method and build in
/// docs/findings/battle-action-hit-spacing-logged.md, which counts this session); move names are placeholders.</summary>
[Trait("Category", "Unit")]
public sealed class ActionLineSettleReplayTests
{
    // The log's enemy records: the first defeated at 628893 ms, the second at 641312, the third at 924642.
    private const long First = 0x41a17ab7b0, Second = 0x41a17ae5d0, Third = 0x41a17acec0, Package = 0x417c887350;

    private readonly ManualTime time = new();
    private readonly TimedAnnouncer announcer;
    private readonly HitLines lines;
    private readonly Icons icons = new();
    private readonly TurnLine turns;
    private readonly BattleEndLine end;
    private long now;

    public ActionLineSettleReplayTests()
    {
        announcer = new TimedAnnouncer(() => now);
        lines = new HitLines(announcer, time, _ => null) { ActionsOn = () => true, StyleOn = () => true, ListOn = () => true };
        // As BattleModule wires them: a turn's start ends the action, and its line waits behind a held one.
        turns = new TurnLine(icons, new Scene(), announcer, time)
        {
            GainsOn = () => true,
            TurnStarting = lines.Actions.TurnStarted,
            WaitsForActions = lines.ActionsOn,
            HeldByActions = lines.Actions.HoldBehind,
        };
        end = new BattleEndLine(announcer);
        lines.Enemies(Package, [First, Second, Third]);
    }

    // Moves the clock to the logged millisecond, reading the turn icons each 50 ms frame as the input hook does.
    private void At(long logged)
    {
        while (now < logged)
        {
            var step = Math.Min(50, logged - now);
            now += step;
            time.Advance(step);
            turns.Keys([]);
        }
    }

    private void Start(long logged, string move)
    {
        At(logged);
        lines.ActionStarted();
        lines.Actions.Named(move);
    }

    private static BattleHit Enemy(long record, int change, int left, int max, int style) =>
        new(record, change, left, 1, BattleSide.Enemy, HpMax: max, Style: style);

    private static BattleHit Ally(long record, int change, int left, int max, int slot, int unit) =>
        new(record, change, left, 1, BattleSide.Ally, Slot: slot, HpMax: max, Unit: unit, Style: BattleHit.PlainStyle);

    private (long At, string Text) Line(string start) =>
        Assert.Single(announcer.Said, said => said.Text.StartsWith(start, StringComparison.Ordinal));

    [Fact]
    public void TheWeakDefeatWithAnEnemyStandingIsSaidBeforeTheHalfTurnGain()
    {
        icons.Now = new TurnIcons(TurnIcons.PlayerSide, 3, 0);
        Start(628000, "Move A");
        At(628893);
        lines.Observe(Enemy(First, -369, 0, 1200, BattleHit.PlainStyle));
        // The member's command panel (639543), then the skill's banner (BattleMessageShow id 54, 639596).
        At(639543);
        lines.Actions.Ended();
        Start(639596, "Move B");

        At(641312);
        lines.Observe(Enemy(Second, -665, 0, 1320, BattleHit.WeakStyle));
        At(642010);
        // The caster's own record: mode 4, no HP change, 10 MP spent.
        lines.Observe(Ally(0x142caad10, 0, 527, 527, slot: 3, unit: 3));
        At(642075);
        icons.Now = new TurnIcons(TurnIcons.PlayerSide, 2, 1);
        // The next member's panel (BattleMemberTurn state 27), which ended the action before #1679.
        At(642751);
        lines.Actions.Ended();
        At(650000);

        Assert.Equal(639596, Line("Move B").At); // The name is said at the banner, ahead of the result.
        var line = Line("Second enemy, 665");
        Assert.Equal("Second enemy, 665, weak, defeated", line.Text);
        Assert.Equal(641312 + ActionLines.SettleMilliseconds, line.At);
        Assert.True(line.At < Line("Half turn gained").At);
        // The caster's record says nothing and starts no line of its own.
        Assert.DoesNotContain(
            announcer.Said, said => said.At > line.At && said.Text.Contains("ally", StringComparison.Ordinal));
    }

    [Fact]
    public void TheKillingBlowIsSaidAtOnceAndTheHealAtItsOwnSettleBeforeVictory()
    {
        At(628893);
        lines.Observe(Enemy(First, -369, 0, 1200, BattleHit.PlainStyle));
        At(641312);
        lines.Observe(Enemy(Second, -665, 0, 1320, BattleHit.WeakStyle));
        // The enemy package (BtlPackageUpdate, 909602 ms) lists the third enemy alone.
        At(909602);
        lines.Enemies(Package, [Third]);
        announcer.Said.Clear();
        // The banner (BattleMessageShow id 177, 923100), the winning hit, then an ally's 20 HP at 925325.
        Start(923100, "Move C");
        At(924642);
        lines.Observe(Enemy(Third, -534, 0, 1440, BattleHit.WeakStyle));
        At(925325);
        lines.Observe(Ally(0x142cb1e58, 20, 457, 546, slot: 2, unit: 8));
        // The victory layout (TurnInfoLayout anim 2572), where the heal was said before #1679.
        At(928357);
        var victory = new LayoutAnimation(BattleEndLine.Layout, BattleEndLine.VictoryAnimation);
        lines.Actions.Played(victory);
        end.Played(victory);

        Assert.Equal(
            [
                (923100L, "Move C"),
                (924642L, "Third enemy, 534, weak, defeated"),
                (925325L + ActionLines.SettleMilliseconds, "Third ally, 20 healed"),
                (928357L, "Victory"),
            ],
            announcer.Said);
    }

    private sealed class TimedAnnouncer(Func<long> now) : IAnnouncer
    {
        public List<(long At, string Text)> Said { get; } = [];

        public void Announce(Announcement announcement) => Said.Add((now(), announcement.Text));
    }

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
