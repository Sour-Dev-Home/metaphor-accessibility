using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>A party member's basic attack is named (#2131): the game shows no move banner for it, so before this only
/// its target and damage were said. Replays the 2026-12-17 chapter 1 boss fight (game build 548ddc95…): a member's
/// command panel closes as its command runs, a skill's banner follows about 50 ms later, its hit about 0.8 s after
/// that; a basic attack's hit comes with no banner, or (the mine boss fight, #2146) after a banner of skill 0; the guest,
/// who has no command panel, hits once more after the last member's action, with no banner. Made-up records and names;
/// numbers are the log's.</summary>
[Trait("Category", "Unit")]
public sealed class PartyAttackNameTests
{
    private const long Spear = 0x13cb6f000, Sword = 0x13cb6f330, Package = 0x50;
    private const long Rowan = 0x1000, Strohl = 0x2000, Guest = 0x3000;
    private const int GuestUnit = 10;

    private readonly ManualTime time = new();
    private readonly RecordingAnnouncer announcer = new();
    private readonly HitLines lines;
    private readonly Party party = new();
    private readonly Icons icons = new() { Now = new TurnIcons(TurnIcons.PlayerSide, 3, 0) };
    private readonly MemberTurnLine panel;
    private long now;

    public PartyAttackNameTests()
    {
        lines = new HitLines(announcer, time, _ => null) { ActionsOn = () => true };
        lines.Enemies(Package, [Spear, Sword]);
        party.Records[Rowan] = new PartyMember(0, 1, 124, 124);
        party.Records[Strohl] = new PartyMember(1, 2, 141, 141);
        party.Records[Guest] = new PartyMember(2, GuestUnit, 252, 252);
        panel = new MemberTurnLine(party, party, icons, Name, new SilentAnnouncer(), time)
        {
            PanelShown = lines.Actions.MemberTurn,
            PanelReturned = lines.Actions.Ended,
            CommandRan = lines.Actions.CommandRan,
        };
        lines.Actions.Unpanelled = panel.Unpanelled;
    }

    private static string? Name(int unit) => unit switch
    {
        1 => "Rowan",
        2 => "Strohl",
        GuestUnit => "Grius",
        _ => null,
    };

    private void At(long logged)
    {
        while (now < logged)
        {
            var step = Math.Min(10, logged - now);
            now += step;
            time.Advance(step);
            panel.Keys([]);
        }
    }

    // A member's turn: the panel opens, its command is chosen, and the panel closes as the command runs.
    private void Turn(long logged, long member)
    {
        At(logged);
        panel.Frame(27, member);
        panel.Frame(MemberTurnLine.OpenState, member);
        panel.Frame(6, member);
        panel.Frame(22, member);
        panel.Frame(MemberTurnLine.ClosedState, member);
    }

    private void Banner(long logged, string move)
    {
        At(logged);
        lines.ActionStarted();
        lines.Actions.Named(move);
    }

    private void Hit(long logged, long record, int change, int left)
    {
        At(logged);
        lines.Observe(new BattleHit(record, change, left, 1, BattleSide.Enemy, HpMax: 220, Style: BattleHit.PlainStyle));
    }

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    [Fact]
    public void TheGuestsAttackAfterTheMembersActionsIsNamedWithTheGuest()
    {
        Turn(612137, Strohl);
        Banner(614258, "Diagonal Slash");
        Hit(615635, Spear, -138, 82);
        Turn(616355, Rowan);
        Banner(622064, "Cyc");
        Hit(623702, Spear, -109, 0);
        Hit(625547, Sword, -49, 171);
        At(627000);

        Assert.Equal(
            ["Diagonal Slash", "Enemy, 138", "Cyc", "Enemy, 109, defeated", "Grius: Attack", "Second enemy, 49"],
            Said());
    }

    [Fact]
    public void AMembersBasicAttackIsNamedWithItsTarget()
    {
        Turn(759955, Rowan);
        lines.Actions.Aimed("Spear Foe", first: true);
        panel.Frame(MemberTurnLine.ClosedState, Rowan);
        Hit(761590, Spear, -27, 0);
        At(763000);

        Assert.Equal("Attack on Spear Foe", Said()[0]);
    }

    // #2146: in the 2026-12-17 mine boss fight each basic attack showed a move banner of skill 0 about 30 ms after its
    // command ran; it counted as a skill's banner, so the hit was never named.
    [Fact]
    public void ABasicAttacksSkillZeroBannerStillNamesItsHit()
    {
        At(919481);
        panel.Frame(27, Guest);
        At(919891);
        panel.Frame(MemberTurnLine.OpenState, Guest);
        At(921981);
        panel.Frame(26, Guest);
        At(921993);
        panel.Frame(MemberTurnLine.ClosedState, Guest);
        At(922020);
        lines.ActionStarted(basicAttack: true);
        Hit(922920, Spear, -26, 194);
        At(924000);

        Assert.Equal(["Attack", "Enemy, 26"], Said());
    }

    [Fact]
    public void TheGuestsAttackAfterASkillZeroBannerIsNamedWithTheGuest()
    {
        Turn(612137, Strohl);
        Banner(614258, "Diagonal Slash");
        Hit(615635, Spear, -138, 82);
        Turn(616355, Rowan);
        Banner(622064, "Cyc");
        Hit(623702, Spear, -109, 0);
        At(625500);
        lines.ActionStarted(basicAttack: true);
        Hit(625547, Sword, -49, 171);
        At(627000);

        Assert.Equal("Grius: Attack", Said()[^2]);
    }

    [Fact]
    public void ASkillWithItsNameUnsaidIsNotCalledAnAttack()
    {
        // The move names off: the banner shows, but no name is said.
        Turn(612137, Strohl);
        At(614258);
        lines.ActionStarted();
        Hit(615635, Spear, -138, 82);
        At(617000);

        Assert.DoesNotContain(Said(), said => said.Contains("Attack", StringComparison.Ordinal));
    }

    [Fact]
    public void WithMoreThanOneMemberLeftAndNoCommandNothingIsNamed()
    {
        // Before any panel this turn, any of the three could be acting, or it may be no attack at all.
        Hit(625547, Sword, -49, 171);
        At(627000);

        Assert.Equal(["Enemy, 49"], Said());
    }

    // A skill's late hit, past the settle but soon after the one before, isn't the guest's attack.
    [Fact]
    public void ALateHitSoonAfterTheLastIsNotTheGuests()
    {
        Turn(616355, Rowan);
        Turn(616400, Strohl);
        Banner(622064, "Cyc");
        Hit(623702, Spear, -109, 30);
        Hit(624400, Spear, -20, 10);
        At(626000);

        Assert.DoesNotContain(Said(), said => said.Contains("Attack", StringComparison.Ordinal));
    }

    [Fact]
    public void ABattleWonOnThePlayersTurnLeavesNoGuessForTheNext()
    {
        Turn(612137, Strohl);
        Turn(616355, Rowan);
        lines.BattleOver();
        icons.Now = null;
        At(700000);
        icons.Now = new TurnIcons(TurnIcons.PlayerSide, 3, 0);
        Hit(701000, Sword, -49, 171);
        At(702000);

        Assert.DoesNotContain(Said(), said => said.Contains("Attack", StringComparison.Ordinal));
    }

    [Fact]
    public void AnEnemysTurnStartsTheGuessAfresh()
    {
        Turn(612137, Strohl);
        Banner(614258, "Diagonal Slash");
        Hit(615635, Spear, -138, 82);
        Turn(616355, Rowan);
        Banner(622064, "Cyc");
        Hit(623702, Spear, -109, 30);
        At(626000);
        icons.Now = new TurnIcons(TurnIcons.EnemySide, 2, 0);
        At(630000);
        icons.Now = new TurnIcons(TurnIcons.PlayerSide, 3, 0);
        Hit(631000, Sword, -49, 171);
        At(633000);

        Assert.Equal("Second enemy, 49", Said()[^1]);
        Assert.DoesNotContain(Said(), said => said.Contains("Grius", StringComparison.Ordinal));
    }

    [Fact]
    public void AnEnemysHitOnAMemberNamesNoAttack()
    {
        At(630000);
        lines.Observe(new BattleHit(Strohl, -16, 125, 1, BattleSide.Ally, Slot: 1, HpMax: 141, Unit: 2));
        At(631000);

        Assert.DoesNotContain(Said(), said => said.Contains("Attack", StringComparison.Ordinal));
    }

    private sealed class Party : IBattleParty, IBattleUnits
    {
        public Dictionary<long, PartyMember> Records { get; } = [];

        public IReadOnlyList<PartyMember> Members() => [.. Records.Values];

        public (int Slot, int Unit)? Find(long record) =>
            Records.TryGetValue(record, out var member) ? (member.Slot, member.Unit) : null;

        public int? Hp(long record) => Records.TryGetValue(record, out var member) ? member.Hp : null;

        public int? Mp(long record) => null;

        public int? Conditions(long record) => 0;
    }

    private sealed class Icons : IBattleTurnIcons
    {
        public TurnIcons? Now { get; set; }

        public TurnIcons? Read() => Now;
    }
}
