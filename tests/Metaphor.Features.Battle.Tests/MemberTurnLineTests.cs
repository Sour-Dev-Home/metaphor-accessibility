using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>Each member's turn line (#252): as the command panel shows for a party member, the member's name, HP and
/// any condition, queued. Made-up records, units and numbers only.</summary>
[Trait("Category", "Unit")]
public sealed class MemberTurnLineTests
{
    private const long Rowan = 0x1000;
    private const long Strohl = 0x2000;
    private const int Shown = MemberTurnLine.OpenState + 1;

    private readonly RecordingAnnouncer announcer = new();
    private readonly Party party = new();
    private readonly Icons icons = new() { Now = new TurnIcons(TurnIcons.PlayerSide, 4, 0) };
    private readonly ManualTime time = new();
    private readonly MemberTurnLine line;

    public MemberTurnLineTests()
    {
        party.Records[Rowan] = new PartyMember(0, 1, 550, 550);
        party.Records[Strohl] = new PartyMember(1, 2, 320, 480);
        line = new MemberTurnLine(party, party, icons, unit => unit == 1 ? "Rowan" : unit == 2 ? "Strohl" : null,
            announcer, time);
    }

    [Fact]
    public void ThePanelShowingSaysTheMembersNameAndFullHpAsMax()
    {
        Show(line, Rowan);

        var said = Assert.Single(announcer.Said);
        Assert.Equal("Rowan's turn, 550 max HP", said.Text);
        Assert.False(said.Interrupt);
        // #1459's reviewer: kinded, so the policy keeps it in turn behind the action lines.
        Assert.Equal(SpeechKind.BattleEvent, said.Kind);
        Assert.Equal("member turn", said.Set?.Source);
    }

    // #1449: each showing ends the action before it, even when the member isn't said again.
    [Fact]
    public void EachShowingIsToldBeforeItsLine()
    {
        var order = new List<string>();
        var told = new MemberTurnLine(party, party, icons, _ => "Rowan", new Ordered(order), time)
        {
            PanelShown = () => order.Add("shown"),
        };

        Show(told, Rowan);
        Show(told, Rowan);

        Assert.Equal(["shown", "Rowan's turn, 550 max HP", "shown"], order);
    }

    // #1486, the 2026-12-04 log after Slam Shatter: 22 to 0 as it ran (1942922), its hits, 0 to 27 (1946620), 27 to 1
    // (1947029), then 1 to 6 only as the player pressed. The action's line goes at 0 to 27, before the menu.
    [Fact]
    public void ThePanelComingBackAfterAnActionIsTold()
    {
        var returned = 0;
        var told = new MemberTurnLine(party, party, icons, _ => "Rowan", announcer, time)
        {
            PanelReturned = () => returned++,
        };

        // The battle's first panel comes from the closed state too.
        foreach (var state in new[] { MemberTurnLine.OpenState, 6, 22, MemberTurnLine.ClosedState })
        {
            told.Frame(state, Rowan);
        }
        Assert.Equal(1, returned);
        told.Frame(27, Rowan);
        Assert.Equal(2, returned);
        foreach (var state in new[] { MemberTurnLine.OpenState, 6, 22 })
        {
            told.Frame(state, Rowan);
        }
        told.Frame(MemberTurnLine.ClosedState, Rowan);
        told.Frame(27, 0);

        Assert.Equal(2, returned);
    }

    private sealed class Ordered(List<string> order) : IAnnouncer
    {
        public void Announce(Announcement announcement) => order.Add(announcement.Text);
    }

    // #2157, the 2026-12-17 log: the panel went 27 to 1 as the member's turn started and stayed at 1 for 58 s, until
    // the player's first press; the line, made as it left 1, came after that press. It is said as the panel opens.
    [Fact]
    public void TheLineIsSaidAsThePanelOpensBeforeAnyPress()
    {
        line.Frame(27, Strohl);
        line.Frame(MemberTurnLine.OpenState, Strohl);

        Assert.Equal("Strohl's turn, 320 of 480 HP", Assert.Single(announcer.Said).Text);
        line.Frame(MemberTurnLine.OpenState, Strohl);
        line.Frame(Shown, Strohl);
        Assert.Single(announcer.Said);
    }

    [Fact]
    public void AMemberReadLaterInTheOpenStateIsTheOneSaid()
    {
        line.Frame(MemberTurnLine.OpenState, 0);
        Assert.Empty(announcer.Said);
        line.Frame(MemberTurnLine.OpenState, Strohl);
        line.Frame(Shown, Strohl);

        Assert.Equal("Strohl's turn, 320 of 480 HP", Assert.Single(announcer.Said).Text);
    }

    [Fact]
    public void AMemberReadOnlyAsTheStateLeavesOpenIsStillSaid()
    {
        line.Frame(MemberTurnLine.OpenState, 0);
        line.Frame(Shown, Strohl);

        Assert.Equal("Strohl's turn, 320 of 480 HP", Assert.Single(announcer.Said).Text);
    }

    [Fact]
    public void AnUnknownMaxSaysTheHpAlone()
    {
        party.Records[Strohl] = new PartyMember(1, 2, 320, null);

        Show(line, Strohl);

        Assert.Equal("Strohl's turn, 320 HP", Assert.Single(announcer.Said).Text);
    }

    [Fact]
    public void EachConditionIsSaidByNameOrNumberButNotAKnockOut()
    {
        party.Conditions[Strohl] = 0x20000 | 0x4 | 0x80000;
        var named = new MemberTurnLine(party, party, icons, _ => "Strohl", announcer, time)
        {
            Name = mask => mask == 0x4 ? "poisoned" : null,
        };

        Show(named, Strohl);

        Assert.Equal("Strohl's turn, 320 of 480 HP, poisoned, condition 17", Assert.Single(announcer.Said).Text);
    }

    [Fact]
    public void AMemberWithNoNameIsSaidByTheirSlot()
    {
        party.Records[Strohl] = new PartyMember(1, 9, 320, 480);

        Show(line, Strohl);

        Assert.Equal("Second ally's turn, 320 of 480 HP", Assert.Single(announcer.Said).Text);
    }

    [Fact]
    public void BackingOutToTheSameMembersPanelWithNoActionSpentSaysNothingAgain()
    {
        Show(line, Rowan);
        Poll();
        Show(line, Rowan);

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void TheNextMemberOrTheSameOneAfterAnActionIsSaid()
    {
        Show(line, Rowan);
        Show(line, Strohl);
        icons.Now = new TurnIcons(TurnIcons.PlayerSide, 3, 0);
        Show(line, Strohl);

        Assert.Equal(["Rowan's turn, 550 max HP", "Strohl's turn, 320 of 480 HP", "Strohl's turn, 320 of 480 HP"],
            announcer.Said.Select(said => said.Text));
    }

    // #261: a pass, as the 2026-12-05 Debug log logged it (docs/findings/battle-pass-hands-the-panel-on-logged.md):
    // the passer's panel goes to 26, then 0 as the banner shows, the icons drop a full one for a half one, and the
    // panel comes back through 27 and opens for the next member, who is said before any press.
    [Fact]
    public void APassSaysTheNextMemberAsTheirPanelOpens()
    {
        Show(line, Rowan);
        line.Frame(26, Rowan);
        line.Frame(MemberTurnLine.ClosedState, Rowan);
        icons.Now = new TurnIcons(TurnIcons.PlayerSide, 3, 1);
        Poll();
        line.Frame(27, Strohl);
        line.Frame(MemberTurnLine.OpenState, Strohl);

        Assert.Equal(["Rowan's turn, 550 max HP", "Strohl's turn, 320 of 480 HP"], announcer.Said.Select(said => said.Text));
    }

    // #261: the 2026-12-08 log's pass came back to the same member; the icons changed, so they are said again.
    [Fact]
    public void APassBackToTheSameMemberSaysThemAgain()
    {
        Show(line, Rowan);
        line.Frame(26, Rowan);
        line.Frame(MemberTurnLine.ClosedState, Rowan);
        icons.Now = new TurnIcons(TurnIcons.PlayerSide, 3, 1);
        Poll();
        line.Frame(27, Rowan);
        line.Frame(MemberTurnLine.OpenState, Rowan);

        Assert.Equal(["Rowan's turn, 550 max HP", "Rowan's turn, 550 max HP"], announcer.Said.Select(said => said.Text));
    }

    [Fact]
    public void ALoneMembersNextRoundWithTheSameIconsIsSaidOnceTheIconsChangedBetween()
    {
        icons.Now = new TurnIcons(TurnIcons.PlayerSide, 1, 0);
        Show(line, Rowan);
        icons.Now = new TurnIcons(TurnIcons.EnemySide, 2, 0);
        Poll();
        icons.Now = new TurnIcons(TurnIcons.PlayerSide, 1, 0);
        Poll();
        Show(line, Rowan);

        Assert.Equal(2, announcer.Said.Count);
    }

    [Fact]
    public void ARecordOutsideThePartyOrNoneSaysNothing()
    {
        Show(line, 0);
        Show(line, 0x9000);

        Assert.Empty(announcer.Said);
    }

    // #924: the Synthesis list's HP cost uses the max HP of the member whose panel showed last.
    [Fact]
    public void TheActingMembersMaxHpIsKnownFromThePanelAndFollowsIt()
    {
        Assert.Null(line.ActingMaxHp());

        Show(line, Strohl);
        Assert.Equal(480, line.ActingMaxHp());

        Show(line, Rowan);
        Assert.Equal(550, line.ActingMaxHp());
        party.Records[Rowan] = new PartyMember(0, 1, 500, null);
        Assert.Null(line.ActingMaxHp());
    }

    private static void Show(MemberTurnLine panel, long member)
    {
        panel.Frame(MemberTurnLine.OpenState, member);
        panel.Frame(Shown, member);
    }

    private void Poll()
    {
        time.Advance(MemberTurnLine.ReadEveryMilliseconds);
        line.Keys([]);
    }

    private sealed class Party : IBattleParty, IBattleUnits
    {
        public Dictionary<long, PartyMember> Records { get; } = [];

        public Dictionary<long, int> Conditions { get; } = [];

        public IReadOnlyList<PartyMember> Members() => [.. Records.Values];

        public (int Slot, int Unit)? Find(long record) =>
            Records.TryGetValue(record, out var member) ? (member.Slot, member.Unit) : null;

        public int? Hp(long record) => Records.TryGetValue(record, out var member) ? member.Hp : null;

        public int? Mp(long record) => null;

        int? IBattleUnits.Conditions(long record) => Conditions.TryGetValue(record, out var bits) ? bits : 0;
    }

    private sealed class Icons : IBattleTurnIcons
    {
        public TurnIcons? Now { get; set; }

        public TurnIcons? Read() => Now;
    }
}
