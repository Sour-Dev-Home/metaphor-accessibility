using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The camp Party, Status and Tactics screens (#218): Party's name on entry and each member by name and
/// position, Status's name and the character's on entry and on switching character, Tactics' name and each option's
/// position of six. Hook events in (cursor input with screen class, fetches by serial), announcements out; made-up file
/// text and serials only.</summary>
[Trait("Category", "Unit")]
public sealed class PartyFocusTests
{
    private const string PartyClass = "StatusCharaSelChoice@ope@ui@app";
    private const string StatusClass = "StatusMenuChoice@ope@ui@app";
    private const string TacticsClass = "TacticalChangeChoice@ope@ui@app";
    private const int Settle = 0x1;
    private static readonly string[] MemberTexts = ["Strohl", "Hulkenberg", "Heismay", "Gallica"];

    // Made-up labels in the game's shapes (docs/raw-sources/camp-party-tactics-message-log-2026-11-29.md): the members'
    // CharaName_PCnn_, and the Tactics options' labels at 100 to 105 and their descriptions at 106 to 111.
    private static readonly string[] MemberLabels = ["CharaName_PC02_Stroll", "CharaName_PC03_Hulkenberg", "CharaName_PC04_Haizame", "CharaName_PC11_Gallica"];
    private const int TacticsFirst = 100;
    private const int Moved = 0x14;

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors = new();
    private readonly FakeParty party = new();
    private readonly List<string> probeLines = [];
    private readonly PartyFocus focus;
    private bool detailsOn = true;
    private bool levelOn;
    private long now = 1000;

    public PartyFocusTests()
    {
        var serials = new MessageSerials([
            new SerialRange(MessageSerials.CharacterNames, 0, 4),
            new SerialRange("message/system/System_Message.msg", TacticsFirst, 12),
        ]);
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        focus = new PartyFocus(serials, announcer, new TextCleaner(TextCleanerRules.None))
        {
            ProtagonistName = () => "Will",
            PartySlots = party,
            DetailsOn = () => detailsOn,
            LevelOn = () => levelOn,
            Log = probeLines.Add,
            MillisecondsNow = () => now,
        };
        cursors.Observe(focus);
        cursors.Observe(screens);
        screens.Observe(focus);
        screens.Observe(new UnknownScreenFocus(announcer));
        messages.ObserveFiles(serials);
        messages.ObserveSerials(focus);
        messages.Compiled(new MessageFileCompiled("EN/message/CharaName.msg", 21,
            Source(MemberLabels.Zip(MemberTexts))));
        var tactics = Enumerable.Range(1, 6).Select(n => ($"System_Battle_Tactics_{n:00}", $"Option {n}"))
            .Concat(Enumerable.Range(1, 6).Select(n => ($"System_Battle_Tactics_Text{n:00}", $"What option {n} does")));
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 22, Source(tactics)));
    }

    private static string Source(IEnumerable<(string Label, string Text)> messages) => string.Join("\n\n",
        messages.Select(each => $"//--------\n@{each.Label}\n{{\n{each.Text}\n<WAIT>\n}}"));

    // The list's fetches as it opens or refreshes: option 2 first, then 1 and 3 to 6, each label then its description.
    private void TacticsFetched()
    {
        // The headings _07 and _08 the opening fetches with flags 8, which aren't options; made up at 106 and 107.
        messages.Resolved(new SerialResolved(TacticsFirst + 6, 8));
        messages.Resolved(new SerialResolved(TacticsFirst + 7, 8));
        foreach (var option in new[] { 2, 1, 3, 4, 5, 6 })
        {
            messages.Resolved(new SerialResolved(TacticsFirst + option - 1, PartyFocus.TacticsLabelFlags));
            messages.Resolved(new SerialResolved(TacticsFirst + 5 + option, PartyFocus.TacticsTextFlags));
        }
    }

    private string? TacticsDetails(int index) =>
        focus.Details(new ScreenEvent(ScreenChange.FocusMoved, PartyFocus.Tactics, TacticsClass, index, 6));

    private void Fetched(params int[] serials)
    {
        foreach (var serial in serials)
        {
            messages.Resolved(new SerialResolved(serial, 9));
        }
    }

    private void Cursor(string screenClass, int index, int? count, long manager = 0xa0, int command = Settle) =>
        cursors.Handled(new CursorInput(manager, ClassRva: 0x100, command, Result: 1, Top: index, Row: 0, Flags: 0x46,
            screenClass, count));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void EnteringPartySaysItsNameThenEachMemberByNameAndPosition()
    {
        Fetched(0, 1);
        Cursor(PartyClass, 0, count: 4);
        Cursor(PartyClass, 1, count: 4);
        Cursor(PartyClass, 3, count: 4);

        Assert.Equal(["Party, Will, 1 of 4", "Strohl, 2 of 4", "4 of 4"], Said());
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }

    [Fact]
    public void StatusSaysItsNameAndTheCharacterThenEachCharacterSwitchedTo()
    {
        Fetched(0, 1);
        Cursor(PartyClass, 1, count: 4);
        Cursor(StatusClass, 0, count: 1, manager: 0xb0);
        Fetched(1);
        Cursor(StatusClass, 1, count: 4, manager: 0xb0);

        Assert.Equal(["Party, Strohl, 2 of 4", "Status, Strohl", "Hulkenberg, 2 of 4"], Said());
    }

    [Fact]
    public void StatusSaysTheCharacterItFetchedOnEntryBeforeThePartyRows()
    {
        Fetched(0);
        Cursor(PartyClass, 1, count: 4);
        Fetched(2);
        Cursor(StatusClass, 0, count: 1, manager: 0xb0);

        Assert.Equal(["Party, Strohl, 2 of 4", "Status, Heismay"], Said());
    }

    [Fact]
    public void TheStatusPagesFetchesLeaveThePartyRowsNamed()
    {
        Fetched(0, 1);
        Cursor(PartyClass, 1, count: 4);
        Cursor(StatusClass, 0, count: 1, manager: 0xb0);
        messages.Resolved(new SerialResolved(1500, 2));
        Fetched(2);
        Cursor(StatusClass, 1, count: 4, manager: 0xb0);
        Cursor(PartyClass, 2, count: 4, manager: 0xc0);

        Assert.Equal(["Party, Strohl, 2 of 4", "Status, Strohl", "Heismay, 2 of 4", "Party, Hulkenberg, 3 of 4"], Said());
    }

    [Fact]
    public void TacticsSaysItsNameThenEachOptionOfSixWhenTheCountCantBeRead()
    {
        Cursor(PartyClass, 0, count: 4);
        Cursor(TacticsClass, 0, count: null, manager: 0xc0);
        Cursor(TacticsClass, 5, count: null, manager: 0xc0);
        Cursor(TacticsClass, 2, count: 6, manager: 0xc0);

        Assert.Equal(["Party, Will, 1 of 4", "Tactics, 1 of 6", "6 of 6", "3 of 6"], Said());
    }

    [Fact]
    public void ARecordedVisitToPartyIsSpokenAsPartyNotAsAnUnknownScreen()
    {
        // The Party entry of the 2026-11-17 main menu session (tests/fixtures/sessions/main-menu-screen-class.txt, line
        // 36, build 548ddc95): its count wasn't logged, so the position alone follows the name.
        cursors.Handled(new CursorInput(0x6771ed90, ClassRva: 0x22045e8, Settle, Result: 1, Top: 0, Row: 0, Flags: 0x46,
            PartyClass));

        Assert.Equal(["Party, Will, 1"], Said());
    }

    [Fact]
    public void APartyRowInAPartySlotSaysItsHpMpAndRowAfterItsName()
    {
        // #1101: unit 3 is Hulkenberg's (CharaName_PC03_), unit 1 the protagonist's; Heismay (unit 4) is in no slot.
        party.Members =
        [
            new PartyMember(0, 1, 300, 310, 90, 0),
            new PartyMember(1, 3, 527, 527, 544, PartyMember.BackRowBit),
        ];
        Fetched(0, 1, 2);
        Cursor(PartyClass, 0, count: 4);
        Cursor(PartyClass, 2, count: 4);
        Cursor(PartyClass, 3, count: 4);

        Assert.Equal(
        [
            "Party, Will, 300 of 310 HP, 90 MP, front row, 1 of 4",
            "Hulkenberg, 527 max HP, 544 MP, back row, 3 of 4",
            "Heismay, 4 of 4",
        ], Said());
    }

    [Fact]
    public void APartyRowSaysItsLevelAfterItsNameWhileTheLevelIsOn()
    {
        // #1101 by ear 2026-12-01c: the maintainer wanted the level, which the unit's short at +0x20 holds.
        levelOn = true;
        party.Members =
        [
            new PartyMember(0, 1, 550, null, 392, 0, Level: 60),
            new PartyMember(1, 2, 527, null, 364, 0, Level: 59),
        ];
        Fetched(0, 1);
        Cursor(PartyClass, 0, count: 4);
        Cursor(PartyClass, 1, count: 4);

        Assert.Equal(
        [
            "Party, Will, level 60, 550 HP, 392 MP, front row, 1 of 4",
            "Strohl, level 59, 527 HP, 364 MP, front row, 2 of 4",
        ], Said());
    }

    [Fact]
    public void APartyRowLeavesTheLevelOutWhileTheLevelIsOff()
    {
        party.Members = [new PartyMember(1, 2, 527, null, 364, 0, Level: 59)];
        Fetched(0);
        Cursor(PartyClass, 1, count: 4);

        Assert.Equal(["Party, Strohl, 527 HP, 364 MP, front row, 2 of 4"], Said());
    }

    [Fact]
    public void GallicasPartyRowSaysOnlyHerNameAndPositionWhileAnotherMembersRowKeepsItsDetails()
    {
        // #1101 by ear 2026-12-01d: Gallica (CharaName_PC11, unit 11) said "level 1, 10 HP, 100 MP, back row", hidden
        // placeholders the game shows nowhere; Strohl's row is unchanged.
        levelOn = true;
        party.Members =
        [
            new PartyMember(1, 2, 527, null, 364, 0, Level: 59),
            new PartyMember(2, 11, 10, null, 100, 1, Level: 1),
        ];
        Fetched(0, 3);
        Cursor(PartyClass, 1, count: 8);
        Cursor(PartyClass, 2, count: 8);

        Assert.Equal(["Party, Strohl, level 59, 527 HP, 364 MP, front row, 2 of 8", "Gallica, 3 of 8"], Said());
    }

    [Fact]
    public void AReservePartyRowSaysItsUnitRecordsHpMpAndRow()
    {
        // #1101 by ear 2026-11-30: Strohl (unit 2) sat in no slot (slots held units 1, 5, 8 and 3), so his row said only
        // his name. A reserve's unit record is read by its unit number instead.
        party.Members = [new PartyMember(0, 1, 300, 310, 90, 0)];
        party.Reserves = [new PartyMember(-1, 2, 480, null, 120, 0)];
        Fetched(0, 1);
        Cursor(PartyClass, 1, count: 4);
        Cursor(PartyClass, 2, count: 4);

        Assert.Equal(["Party, Strohl, 480 HP, 120 MP, front row, 2 of 4", "Hulkenberg, 3 of 4"], Said());
    }

    [Fact]
    public void EachPartyRowLogsItsLabelUnitAndWhatItSaidOncePerChange()
    {
        party.Reserves = [new PartyMember(-1, 2, 480, null, 120, 0)];
        Fetched(0, 1);
        Cursor(PartyClass, 1, count: 4);
        Cursor(PartyClass, 1, count: 4);
        Cursor(PartyClass, 2, count: 4);

        Assert.Equal(
        [
            "party-row index=1 label=CharaName_PC02_Stroll unit=2 says=\"480 HP, 120 MP, front row\"",
            "party-row index=2 label=CharaName_PC03_Hulkenberg unit=3 says=\"\"",
        ], probeLines);
    }

    [Fact]
    public void TacticsSaysEachOptionsLabelTheListFetchedInScreenOrder()
    {
        TacticsFetched();
        Cursor(TacticsClass, 0, count: 6, manager: 0xc0);
        Cursor(TacticsClass, 1, count: 6, manager: 0xc0, command: Moved);
        Cursor(TacticsClass, 1, count: 6, manager: 0xc0);
        Cursor(TacticsClass, 2, count: 6, manager: 0xc0, command: Moved);
        TacticsFetched();
        Cursor(TacticsClass, 2, count: 6, manager: 0xc0);

        Assert.Equal(["Tactics, Option 2, 1 of 6", "Option 1, 2 of 6", "Option 3, 3 of 6"], Said());
    }

    [Fact]
    public void TheDetailsKeyOnTacticsSaysTheFocusedOptionsDescription()
    {
        TacticsFetched();
        Cursor(TacticsClass, 0, count: 6, manager: 0xc0);

        Assert.Equal("What option 2 does", TacticsDetails(0));
        Assert.Equal("What option 6 does", TacticsDetails(5));
        Assert.Null(focus.Details(new ScreenEvent(ScreenChange.FocusMoved, PartyFocus.Party, PartyClass, 0, 4)));
        detailsOn = false;
        Assert.Null(TacticsDetails(0));
    }

    private const int ShoulderPress = 0x30;

    [Fact]
    public void ARowChangeOnTheFocusedMemberSaysTheNewRowOnce()
    {
        // #1101, by ear 2026-12-03: LB and RB toggle the focused member's row. The next input on the list re-reads it.
        party.Members = [new PartyMember(0, 1, 300, 310, 90, 0)];
        Fetched(0, 1, 2);
        Cursor(PartyClass, 0, count: 4);
        party.Members = [new PartyMember(0, 1, 300, 310, 90, PartyMember.BackRowBit)];
        Cursor(PartyClass, 0, count: 4, command: ShoulderPress);
        Cursor(PartyClass, 0, count: 4, command: ShoulderPress + 1);

        Assert.Equal(["Back row"], Said().Skip(1));
    }

    // A pad read, then reads until the settle is over (#1101): the game sends no cursor input for LB or RB.
    private void PadPress(int buttons, int settleMilliseconds = PartyFocus.RowSettleMilliseconds)
    {
        focus.Pad(0, buttons, made: true);
        now += settleMilliseconds;
        focus.Pad(0, buttons, made: true);
        focus.Pad(0, 0, made: true);
    }

    private void OpenPartyRow(bool back)
    {
        party.Members = [new PartyMember(0, 1, 300, 310, 90, back ? PartyMember.BackRowBit : 0)];
        Fetched(0, 1, 2);
        Cursor(PartyClass, 0, count: 4);
    }

    [Fact]
    public void APadPressThenARowBitChangeSaysTheRowOnceWithNoCursorInput()
    {
        OpenPartyRow(back: false);
        focus.Pad(0, 0x400, made: true);
        party.Members = [new PartyMember(0, 1, 300, 310, 90, PartyMember.BackRowBit)];
        now += PartyFocus.RowSettleMilliseconds - 1;
        focus.Pad(0, 0x400, made: true);
        Assert.Single(Said());
        now += 1;
        focus.Pad(0, 0x400, made: true);
        focus.Pad(0, 0, made: true);
        focus.Pad(0, 0, made: true);

        Assert.Equal(["Back row"], Said().Skip(1));
    }

    [Fact]
    public void APadPressWithNoRowChangeSaysNothing()
    {
        OpenPartyRow(back: false);
        PadPress(0x800);

        Assert.Single(Said());
    }

    [Fact]
    public void APadPressThenACursorEventDoesNotSayTheSameChangeTwice()
    {
        OpenPartyRow(back: false);
        party.Members = [new PartyMember(0, 1, 300, 310, 90, PartyMember.BackRowBit)];
        PadPress(0x400);
        Cursor(PartyClass, 0, count: 4, command: ShoulderPress);

        Assert.Equal(["Back row"], Said().Skip(1));
    }

    [Fact]
    public void ACursorEventThenALaterPadPressDoesNotSayTheSameChangeTwice()
    {
        OpenPartyRow(back: false);
        party.Members = [new PartyMember(0, 1, 300, 310, 90, PartyMember.BackRowBit)];
        Cursor(PartyClass, 0, count: 4, command: ShoulderPress);
        PadPress(0x400);

        Assert.Equal(["Back row"], Said().Skip(1));
    }

    [Fact]
    public void APadPressOutsideThePartyListSaysNothing()
    {
        party.Members = [new PartyMember(0, 1, 300, 310, 90, 0)];
        PadPress(0x400);

        Assert.Empty(Said());
    }

    [Fact]
    public void NoRowChangeSaysNothing()
    {
        party.Members = [new PartyMember(0, 1, 300, 310, 90, 0)];
        Fetched(0, 1, 2);
        Cursor(PartyClass, 0, count: 4);
        Cursor(PartyClass, 0, count: 4, command: ShoulderPress);

        Assert.Single(Said());
    }

    [Fact]
    public void MovingToAnotherMemberStillSaysTheFullRowLine()
    {
        party.Members =
        [
            new PartyMember(0, 1, 300, 310, 90, 0),
            new PartyMember(1, 3, 527, 527, 544, PartyMember.BackRowBit),
        ];
        Fetched(0, 1, 2);
        Cursor(PartyClass, 0, count: 4);
        Cursor(PartyClass, 2, count: 4);

        Assert.Equal(
        [
            "Party, Will, 300 of 310 HP, 90 MP, front row, 1 of 4",
            "Hulkenberg, 527 max HP, 544 MP, back row, 3 of 4",
        ], Said());
    }

    private sealed class FakeParty : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members { get; set; } = [];

        // Units in no party slot, which only Member reads.
        public IReadOnlyList<PartyMember> Reserves { get; set; } = [];

        IReadOnlyList<PartyMember> IBattleParty.Members() => Members;

        PartyMember? IBattleParty.Member(int unit) =>
            Members.Concat(Reserves).FirstOrDefault(member => member.Unit == unit);
    }
}
