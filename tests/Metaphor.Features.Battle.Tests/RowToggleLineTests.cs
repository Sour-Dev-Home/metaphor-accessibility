using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle.Tests;

/// <summary>LB or RB toggling a member's row on the battle Party screen or its reserve list (#1669). The 2026-12-05
/// log (game build 548ddc95…, Steam 18330018) showed the toggles only as pad presses, <c>0x0800</c> then <c>0x0400</c>,
/// on a reserve row whose flags went from <c>0x8001</c> to <c>0x408001</c>. Made-up names and HP.</summary>
[Trait("Category", "Unit")]
public sealed class RowToggleLineTests
{
    private const int RightShoulder = 0x0800;
    private const int Unit = 2;

    private readonly RecordingAnnouncer announcer = new();
    private readonly Party party = new();
    private readonly RowToggleLine line;
    private long now = 10_000;
    private int? focused = Unit;

    public RowToggleLineTests()
    {
        party.Flags = 0x8001;
        line = new RowToggleLine(party, announcer, () => now, () => focused);
    }

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    // Pad reads 50 ms apart, the button down for the first two.
    private void Press(int button = RightShoulder, int frames = 6)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            line.Pad(0, frame < 2 ? button : 0, made: true);
            now += 50;
        }
    }

    [Fact]
    public void AToggleSaysTheNewRow()
    {
        line.Pad(0, 0, made: true);
        party.Flags = 0x408001;
        Press();
        party.Flags = 0x8001;
        Press(0x0400);

        Assert.Equal(["Back row", "Front row"], Said());
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }

    [Fact]
    public void ARowThatFlipsLateInTheWatchIsStillSaid()
    {
        line.Pad(0, 0, made: true);
        Press(frames: 6);
        party.Flags = 0x408001;
        Press(0, frames: 2);

        Assert.Equal(["Back row"], Said());
    }

    [Fact]
    public void TwoQuickTogglesAreBothSaid()
    {
        line.Pad(0, 0, made: true);
        line.Pad(0, RightShoulder, made: true);
        party.Flags = 0x408001;
        now += 50;
        line.Pad(0, 0, made: true);
        line.Pad(0, RightShoulder, made: true);
        party.Flags = 0x8001;
        now += 50;
        line.Pad(0, 0, made: true);

        Assert.Equal(["Back row", "Front row"], Said());
    }

    [Fact]
    public void ARowSaidIsRecentForASecondForThatUnitOnly()
    {
        line.Pad(0, 0, made: true);
        party.Flags = 0x408001;
        Press();

        Assert.True(line.SaidRecently(Unit));
        Assert.False(line.SaidRecently(3));
        now += RowToggleLine.RecentMilliseconds;
        Assert.False(line.SaidRecently(Unit));
    }

    [Fact]
    public void APressAfterTheWatchEndsIsNeededToReadAgain()
    {
        line.Pad(0, 0, made: true);
        Press(frames: 12);
        party.Flags = 0x408001;
        Press(0, frames: 4);

        Assert.Empty(Said());
        Assert.Equal(1 + 11, party.Reads);
    }

    [Fact]
    public void APressThatChangesNothingSaysNothing()
    {
        line.Pad(0, 0, made: true);
        Press();

        Assert.Empty(Said());
    }

    [Fact]
    public void AKeyPressRereadsTheRowToo()
    {
        line.Keys([]);
        party.Flags = 0x408001;
        line.Keys([0x51]);
        now += 150;
        line.Keys([]);

        Assert.Equal(["Back row"], Said());
    }

    [Fact]
    public void AMoveToAnotherMemberIsNotAToggle()
    {
        line.Pad(0, 0, made: true);
        focused = 3;
        party.Flags = 0x408001;
        Press(0x0040);

        Assert.Empty(Said());
    }

    [Fact]
    public void WithNoMemberFocusedNothingIsRead()
    {
        focused = null;
        party.Flags = 0x408001;
        Press();

        Assert.Empty(Said());
        Assert.Equal(0, party.Reads);
    }

    [Fact]
    public void EveryReadReachesTheGameUnchanged()
    {
        Assert.Equal(RightShoulder, line.Pad(0, RightShoulder, made: true));
        Assert.Equal([0x51], line.Keys([0x51]));
    }

    [Fact]
    public void TheReserveListFocusesTheUnitItsRowsNameLabelNames()
    {
        const int nameFirst = 500;
        var serials = new MessageSerials([new SerialRange(MessageSerials.CharacterNames, nameFirst, 1)]);
        serials.Observe(new MessageFileCompiled("EN/message/CharaName.msg", 1,
            "//--------\n@CharaName_PC02_One\n{\nAlly One\n<WAIT>\n}"));
        var reserve = new ReserveScreenFocus(serials, new TextCleaner(TextCleanerRules.None), announcer, () => now);

        reserve.Observe(new ScreenEvent(ScreenChange.Entered, BattleScreens.Reserve, "BTL_OrderPartyReserve", 0, Count: 3));
        Assert.Null(reserve.FocusedUnit);
        now += 75;
        reserve.Observe(new SerialResolved(nameFirst, ReserveScreenFocus.NameFlags));

        Assert.Equal(2, reserve.FocusedUnit);
    }

    [Fact]
    public void ThePartyScreenFocusesItsSlotsUnitUntilLeft()
    {
        var serials = new MessageSerials([]);
        var members = new Party { Slot = 1, Flags = 0 };
        var screen = new PartyScreenFocus(serials, new TextCleaner(TextCleanerRules.None), members, announcer, () => now);

        screen.Observe(new ScreenEvent(ScreenChange.Entered, BattleScreens.Party, "BTL_OrderPartyBattleMember", 1, Count: 4));
        Assert.Equal(Unit, screen.FocusedUnit);
        screen.Observe(new ScreenEvent(ScreenChange.Entered, BattleScreens.Reserve, "BTL_OrderPartyReserve", 0, Count: 3));

        Assert.Null(screen.FocusedUnit);
    }

    private sealed class Party : IBattleParty
    {
        public int Flags { get; set; }

        public int Slot { get; init; } = -1;

        public int Reads { get; private set; }

        public IReadOnlyList<PartyMember> Members() => [new PartyMember(Slot, Unit, 100, null, 10, Flags)];

        public PartyMember? Member(int unit)
        {
            Reads++;
            return unit == Unit ? Members()[0] : new PartyMember(-1, unit, 100, null, 10, 0x8001);
        }
    }
}
