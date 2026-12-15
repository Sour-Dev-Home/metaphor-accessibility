using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Akademeia's archetype change (#1973): the question with Yes or No, or the notice that the equipment
/// changed, told apart by the text fetched as it opens. Hook events in, announcements out; made-up text, the labels are
/// the game's. The notice's fetches are in the order the 2026-12-15 session logged.</summary>
[Trait("Category", "Unit")]
public sealed class ArchetypeChangeFocusTests
{
    private const int ClassFirst = 10;
    private const int SystemFirst = 20;
    private const int Channel = SystemFirst;
    private const int ChangeGear = SystemFirst + 1;
    private const int Changed = SystemFirst + 2;
    private const int GearFirst = 30;

    private readonly RecordingAnnouncer announcer = new();
    // Each input comes a second after the last, as a player's presses do: a screen gone back to is told again (#557).
    private long now;
    private readonly CursorEvents cursors;
    private readonly MessageEvents messages = new();

    public ArchetypeChangeFocusTests()
    {
        cursors = new CursorEvents(() => now);
        var library = new MessageLibrary();
        var serials = new MessageSerials(
        [
            new SerialRange(MessageSerials.ClassNames, ClassFirst, 2),
            new SerialRange("message/system/System_Message.msg", SystemFirst, 4),
            new SerialRange(MessageSerials.EquipmentNames, GearFirst, 3),
        ]);
        messages.ObserveFiles(library);
        messages.ObserveFiles(serials);
        Compile("EN/message/ClassName.msg", ("ClassName_02_01", "Conjurer"), ("ClassName_03_01", "Brawler"));
        Compile("EN/message/system/System_Message.msg",
            ("MainMenu_Equip_Archetype", "Become the <CLASS 65535 0>?"), ("MainMenu_Equip_24", "Swap your gear?"),
            ("MainMenu_Equip_15", "Gear swapped!"), ("System_Choice_YESNO", "Aye\nNay"));
        Compile("EN/message/system/Equip_Message_1.msg", ("E_0", "Wand"), ("E_1", "Robe"), ("E_2", "Boots"));
        var focus = new ArchetypeChangeFocus(
            serials, library, announcer, new TextCleaner(TextCleanerRules.None));
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        messages.ObserveSerials(focus);
        cursors.Observe(focus);
        cursors.Observe(screens);
        screens.Observe(focus);
    }

    private void Compile(string path, params (string Label, string Text)[] entries) =>
        messages.Compiled(new MessageFileCompiled(path, 21, string.Join("\n\n", entries.Select(entry =>
            $"//--------\n@{entry.Label}\n{{\n{entry.Text}\n<WAIT>\n}}"))));

    private void Fetch(int serial, int flags) => messages.Resolved(new SerialResolved(serial, flags));

    private void Cursor(int index, string? screenClass = null, long manager = 0xa0)
    {
        now += 1000;
        cursors.Handled(new CursorInput(screenClass is null ? manager : 0xb0, ClassRva: 0x100, 0x1, Result: 1, Top: index,
            Row: 0, Flags: 0x46, screenClass ?? ArchetypeChangeFocus.Screen.ScreenClass, Count: 2));
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void TheQuestionNamesTheArchetypeThenYesAndNo()
    {
        Fetch(ClassFirst, 9);
        Fetch(Channel, 8);
        Cursor(0);
        Cursor(1);

        Assert.Equal(["Become the Conjurer? Aye, 1 of 2", "Nay, 2 of 2"], Said());
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }

    [Fact]
    public void TheQuestionFetchedBeforeTheArchetypeIsKept()
    {
        Fetch(Channel, 8);
        Fetch(ClassFirst + 1, 9);
        Cursor(0);

        Assert.Equal(["Become the Brawler? Aye, 1 of 2"], Said());
    }

    [Fact]
    public void TheEquipmentQuestionIsSaidWithItsChoice()
    {
        Fetch(ClassFirst, 9);
        Fetch(ChangeGear, 8);
        Cursor(1);

        Assert.Equal(["Swap your gear? Nay, 2 of 2"], Said());
    }

    [Fact]
    public void TheNoticeSaysTheArchetypeAndTheNewEquipmentAndNoChoice()
    {
        Fetch(GearFirst + 2, 8);
        Fetch(ClassFirst, 9);
        Fetch(GearFirst, 8);
        Fetch(GearFirst + 1, 8);
        Fetch(GearFirst, 8);
        Fetch(Changed, 8);
        Cursor(0);

        Assert.Equal(["Gear swapped! Conjurer, Wand, Robe"], Said());
    }

    [Fact]
    public void WithNoTextKnownItSaysItsNameAndTheChoice()
    {
        Cursor(0);

        Assert.Equal(["Archetype change, Aye, 1 of 2"], Said());
    }

    [Fact]
    public void TextFetchedBeforeAnotherScreensInputIsNotTheScreens()
    {
        Fetch(ClassFirst, 9);
        Fetch(Changed, 8);
        Cursor(0, "Other@ope@ui@app");
        Cursor(0);

        Assert.Equal(["Archetype change, Aye, 1 of 2"], Said());
    }

    [Fact]
    public void TheNoticeDrawnAfterYesIsSaidWithNoCursorInput()
    {
        Fetch(ClassFirst, 9);
        Fetch(Channel, 8);
        Cursor(0);
        Fetch(GearFirst, 8);
        Fetch(Changed, 8);
        Cursor(1);

        Assert.Equal(["Become the Conjurer? Aye, 1 of 2", "Gear swapped! Conjurer, Wand", "2 of 2"], Said());
    }

    [Fact]
    public void AQuestionDrawnAgainIsNotSaidAgain()
    {
        Fetch(ClassFirst, 9);
        Fetch(Channel, 8);
        Cursor(0);
        Fetch(Channel, 8);

        Assert.Single(Said());
    }

    // The tree has no cursor, so its archetype fetch (flags 10) is all that comes between two openings.
    [Fact]
    public void OpenedTwiceFromTheTreeItIsSaidOnceEachTime()
    {
        Fetch(ClassFirst, 9);
        Fetch(Channel, 8);
        Cursor(0);
        Fetch(ClassFirst + 1, ArchetypeTreeFocus.NodeFlags);
        Fetch(ClassFirst + 1, 9);
        Fetch(Changed, 8);
        Cursor(0, manager: 0xc0);

        Assert.Equal(["Become the Conjurer? Aye, 1 of 2", "Gear swapped! Brawler"], Said());
    }

    [Fact]
    public void TheNextOpeningSaysItsOwnText()
    {
        Fetch(ClassFirst, 9);
        Fetch(Channel, 8);
        Cursor(0);
        Cursor(0, "Other@ope@ui@app");
        Fetch(ClassFirst + 1, 9);
        Fetch(Changed, 8);
        Cursor(0);

        Assert.Equal(["Become the Conjurer? Aye, 1 of 2", "Gear swapped! Brawler"], Said());
    }
}
