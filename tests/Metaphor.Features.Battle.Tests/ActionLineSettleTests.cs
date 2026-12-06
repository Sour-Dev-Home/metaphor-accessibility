using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>An action line is said <see cref="ActionLines.SettleMilliseconds"/> after its latest hit (#1679), not at
/// the next turn's signals, and a hit with no number says what it was. Replays the maintainer's 2026-12-05 session
/// (game build 548ddc95…, Steam 18330018): a weak, defeating hit (665 of 1320) with another enemy standing, said 7.7 s
/// late; an ally's 20 HP heal 683 ms after the battle-winning hit, said 5.9 s late; a nulled hit (kind
/// <c>0x100</c>) said as the skill's name alone. Move names and the other numbers are made up.</summary>
[Trait("Category", "Unit")]
public sealed class ActionLineSettleTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly List<string> sounds = [];
    private readonly HitLines lines;

    public ActionLineSettleTests() => lines = new HitLines(announcer, time, _ => null)
    {
        ActionsOn = () => true,
        StyleOn = () => true,
        ListOn = () => true,
        SlotCue = (side, _, _) => sounds.Add($"{side} sound before line {announcer.Said.Count}"),
    };

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private static BattleHit Enemy(long target, int change, int left, int kind = 1, int style = BattleHit.PlainStyle) =>
        new(target, change, left, kind, BattleSide.Enemy, HpMax: 1320, Style: style);

    private static BattleHit Ally(int slot, int change, int left, int kind = 1) =>
        new(0x1000 + slot, change, left, kind, BattleSide.Ally, slot, 546, slot + 1);

    private void Start(string move)
    {
        lines.ActionStarted();
        lines.Actions.Named(move);
    }

    [Fact]
    public void ADefeatWithAnEnemyStandingIsSaidOnceTheHitsSettle()
    {
        lines.Enemies(0x50, [0xa0, 0xb0]);
        Start("Zap");

        lines.Observe(Enemy(0xa0, -665, 0, style: BattleHit.WeakStyle));
        time.Advance(ActionLines.SettleMilliseconds - 1);

        Assert.Equal(["Zap"], Said());

        time.Advance(1);

        Assert.Equal(["Zap", "First enemy, 665, weak, defeated"], Said());
    }

    [Fact]
    public void HitsOfOneActionStillMakeOneLine()
    {
        // The widest spacing logged within one action: 269 ms (2026-12-04c, 997120 to 997657 ms).
        lines.Enemies(0x50, [0xa0, 0xb0, 0xc0]);
        Start("Sweep");

        lines.Observe(Enemy(0xa0, -677, 600));
        time.Advance(269);
        lines.Observe(Enemy(0xb0, -698, 600));
        time.Advance(269);
        lines.Observe(Enemy(0xc0, -670, 600));
        time.Advance(ActionLines.SettleMilliseconds - 1);

        Assert.Equal(["Sweep"], Said());

        time.Advance(1);

        Assert.Equal(["Sweep", "677, 698, 670. All about 4 eighths left."], Said());
    }

    [Fact]
    public void AHealAfterTheWinningHitIsSaidAtItsOwnResult()
    {
        lines.Enemies(0x50, [0xa0]);
        Start("Crush");
        lines.Observe(Enemy(0xa0, -534, 0, style: BattleHit.WeakStyle));
        time.Advance(683);

        lines.Observe(Ally(2, 20, 457));
        time.Advance(ActionLines.SettleMilliseconds);

        Assert.Equal(["Crush", "Enemy, 534, weak, defeated", "Third ally, 20 healed"], Said());
    }

    [Fact]
    public void AnEndBeforeTheSettleSaysTheLineOnce()
    {
        lines.Enemies(0x50, [0xa0, 0xb0]);
        Start("Zap");
        lines.Observe(Enemy(0xa0, -100, 900));

        lines.Actions.Ended();
        time.Advance(10 * ActionLines.SettleMilliseconds);

        Assert.Equal(2, Said().Count); // The name, then the one line.
    }

    [Fact]
    public void TheSettledLinePlaysItsPlacedHitSoundFirst()
    {
        lines.Enemies(0x50, [0xa0, 0xb0]);
        Start("Zap");
        lines.Observe(Enemy(0xb0, -100, 900));

        time.Advance(ActionLines.SettleMilliseconds);

        Assert.Equal(["Enemy sound before line 1"], sounds); // Line 0 is the move's name, said at the banner.
        Assert.Equal(2, Said().Count);
    }

    [Fact]
    public void ANulledHitSaysSoAfterTheSkillsName()
    {
        lines.Enemies(0x50, [0xa0]);
        Start("Zap");

        lines.Observe(Enemy(0xa0, 0, 465, kind: BattleHit.NullKind));
        time.Advance(ActionLines.SettleMilliseconds);

        Assert.Equal(["Zap", "Enemy nulled."], Said());
    }

    [Fact]
    public void AMissAmongAnAreaAttacksHitsIsSaidAfterTheNumbers()
    {
        Start("Rain");

        lines.Observe(Ally(1, -30, 400));
        lines.Observe(Ally(2, -30, 400));
        lines.Observe(Ally(0, 0, 453, kind: BattleHit.MissKind));
        time.Advance(ActionLines.SettleMilliseconds);

        Assert.Equal(["Rain", "30, 30. First ally missed."], Said());
    }

    [Fact]
    public void AMissRightAfterAHealOfTheSameNumberIsStillSaid()
    {
        // Kind 4 and a 4 HP heal once shared the repeat gate's key.
        Start("Rain");

        lines.Observe(Ally(0, 4, 453));
        lines.Observe(Ally(0, 0, 453, kind: BattleHit.MissKind));
        time.Advance(ActionLines.SettleMilliseconds);

        Assert.Contains("missed", Assert.Single(Said().Skip(1)), StringComparison.Ordinal);
    }

    [Fact]
    public void TheTurnLineHeldBehindTheFirstActionFollowsItsSettledLine()
    {
        lines.Enemies(0x50, [0xa0, 0xb0]);
        Start("Volley");
        lines.Actions.TurnStarted(battlesFirst: true);
        Assert.True(lines.Actions.HoldBehind(new Announcement("Your turn", Interrupt: false)));

        lines.Observe(Enemy(0xa0, -25, 900));
        time.Advance(ActionLines.SettleMilliseconds);

        Assert.Equal(["Volley", "First enemy, 25", "Your turn"], Said());
    }

    [Fact]
    public void AHitWithNoNumberSaysNothingWithTheActionLinesOff()
    {
        var plain = new HitLines(announcer, time, _ => null);

        plain.Observe(Enemy(0xa0, 0, 465, kind: BattleHit.NullKind));
        time.Advance(ActionLines.SettleMilliseconds);

        Assert.Empty(Said());
    }

    [Theory]
    [InlineData(BattleHit.MissKind, "missed")]
    [InlineData(BattleHit.NullKind, "nulled")]
    [InlineData(BattleHit.UnseenKind, "no damage")]
    [InlineData(1, null)]
    [InlineData(0x1000, null)]
    public void EachKindWithNoNumberHasItsWord(int kind, string? word) =>
        Assert.Equal(word, HitLines.ResultWord(kind));
}
