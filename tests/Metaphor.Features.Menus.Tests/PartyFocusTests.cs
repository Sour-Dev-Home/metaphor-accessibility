using Metaphor.Core.Announcements;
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
    private static readonly string[] MemberTexts = ["Strohl", "Hulkenberg", "Heismay"];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors = new();

    public PartyFocusTests()
    {
        var serials = new MessageSerials([new SerialRange(MessageSerials.CharacterNames, 0, 3)]);
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        var focus = new PartyFocus(serials, announcer, new TextCleaner(TextCleanerRules.None)) { ProtagonistName = () => "Will" };
        cursors.Observe(focus);
        cursors.Observe(screens);
        screens.Observe(focus);
        screens.Observe(new UnknownScreenFocus(announcer));
        messages.ObserveFiles(serials);
        messages.ObserveSerials(focus);
        var source = string.Join("\n\n", MemberTexts.Select((text, at) =>
            $"//--------\n@CharaName_{at:000}\n{{\n{text}\n<WAIT>\n}}"));
        messages.Compiled(new MessageFileCompiled("EN/message/CharaName.msg", 21, source));
    }

    private void Fetched(params int[] serials)
    {
        foreach (var serial in serials)
        {
            messages.Resolved(new SerialResolved(serial, 9));
        }
    }

    private void Cursor(string screenClass, int index, int? count, long manager = 0xa0) =>
        cursors.Handled(new CursorInput(manager, ClassRva: 0x100, Settle, Result: 1, Top: index, Row: 0, Flags: 0x46,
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
}
