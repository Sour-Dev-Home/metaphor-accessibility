using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>Key Configuration with its bindings (#589, #564; <see cref="MenusFeature.KeyConfigBindings"/>): each cell as
/// "action, binding, n of total", the device tab on a switch, only the new binding on a rebind. Made-up texts under
/// the labels the page resolves, and a made-up key namer.</summary>
[Trait("Category", "Unit")]
public sealed class KeyConfigBindingsTests
{
    private const string SystemPcFile = "EN/message/system/System_Message_PC.msg";
    private const string KeyConfigPage = "ConfigMenuChoiceKeyConfig@ope@ui@app";

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors = new();
    private bool bindingsOn = true;

    public KeyConfigBindingsTests()
    {
        var library = new MessageLibrary();
        var screens = new MenuScreens(SettingsFocus.Screens);
        screens.MenusRead(open: true);
        messages.ObserveFiles(library);
        cursors.Observe(screens);
        screens.Observe(new SettingsFocus(library, announcer, new TextCleaner(TextCleanerRules.None), TimeProvider.System)
        {
            KeyBindings = () => bindingsOn,
            KeyName = code => code == 0x41 ? "A" : code == 0x26 ? "Up" : null,
        });
        messages.Compiled(new MessageFileCompiled(SystemPcFile, 49, string.Join("\n\n",
            Label("System_category_name_PC_05", "Keys Page"), Label("System_mid_subject_name_key_PC_15", "Board"),
            Label("System_mid_subject_name_key_PC_16", "Rodent"), Label("System_mid_subject_name_key_PC_17", "Pad"),
            Label("System_mid_subject_name_key_PC_01", "Tab Alpha"), Label("System_Keybind_name_PC_32", "Act One"),
            Label("System_Keybind_name_PC_33", "Act Two"), Label("System_mid_subject_name_key_PC_03", "Tab Field"),
            Label("System_mid_subject_name_key_PC_04", "Tab Dungeon"), Label("System_Keybind_name_PC_92", "Act Field"),
            Label("System_Keybind_name_PC_93", "Act Dungeon"))));
    }

    private static string Label(string label, string text) => $"//--------\n@{label}\n{{\n{text}\n<WAIT>\n}}";

    private void Cell(int column, int device, int binding, int line = 0, int count = 23, bool? onButton = null,
        int subTab = 0) =>
        cursors.Handled(new CursorInput(0xc0, GridCursor.ClassRva, Command: 0x1, Result: 1, Top: (line * 2) + column,
            Row: 0, Flags: 0x46, KeyConfigPage, count,
            Grid: GridCursor.Of(columns: 2, column, line, scroll: 0, page: 0, pageStride: 0), OnButton: onButton,
            KeyCell: new KeyConfigCell(device, subTab, Action: 7, binding)));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void OpeningSaysThePageTheDeviceTheSubTabAndTheCellWithItsBinding()
    {
        Cell(column: 0, KeyConfigTable.Keyboard, binding: 0x41);

        Assert.Equal(["Keys Page, Board, Tab Alpha, Act One, A, 1 of 23"], Said());
    }

    [Fact]
    public void MovingSaysTheActionItsBindingAndPosition()
    {
        Cell(column: 0, KeyConfigTable.Keyboard, binding: 0x41);

        Cell(column: 1, KeyConfigTable.Keyboard, binding: 0x26);

        Assert.Equal(["Act Two, Up, 2 of 23"], Said().Skip(1));
    }

    [Fact]
    public void SwitchingTheDeviceTabSaysItsNameThenTheCell()
    {
        Cell(column: 0, KeyConfigTable.Keyboard, binding: 0x41);

        Cell(column: 0, KeyConfigTable.Mouse, binding: 2);

        Assert.Equal(["Rodent, Act One, right mouse button, 1 of 23"], Said().Skip(1));
    }

    [Fact]
    public void ARebindSaysOnlyTheNewBinding()
    {
        Cell(column: 0, KeyConfigTable.Keyboard, binding: 0x41);

        Cell(column: 0, KeyConfigTable.Keyboard, binding: 0x26);
        Cell(column: 0, KeyConfigTable.Keyboard, binding: KeyBindingNames.KeyCleared);

        Assert.Equal(["Up", KeyBindingNames.Unassigned], Said().Skip(1));
    }

    [Fact]
    public void AControllerBindingIsSaidByItsButton()
    {
        Cell(column: 0, KeyConfigTable.Controller, binding: 0x1000);
        Cell(column: 1, KeyConfigTable.Controller, binding: 0x2000);

        Assert.Equal(["Keys Page, Pad, Tab Alpha, Act One, Y, 1 of 23", "Act Two, B, 2 of 23"], Said());
    }

    [Fact]
    public void FieldAndDungeonAreToldByTheSubTabNumberThoughTheyShareACount()
    {
        // Field and Dungeon both have 14 cells; the by-ear walk of 2026-11-30 numbered them 2 and 3 (#589).
        Cell(column: 0, KeyConfigTable.Keyboard, binding: 0x41, count: 14, subTab: 2);

        Cell(column: 0, KeyConfigTable.Keyboard, binding: 0x41, count: 14, subTab: 3);

        Assert.Equal(["Keys Page, Board, Tab Field, Act Field, A, 1 of 14", "Tab Dungeon, Act Dungeon, A, 1 of 14"],
            Said());
    }

    [Fact]
    public void ASubTabNumberThatDisagreesWithTheCountNamesNoActions()
    {
        Cell(column: 0, KeyConfigTable.Keyboard, binding: 0x41, count: 14, subTab: 0);

        Assert.Equal(["Keys Page, Board, A, 1 of 14"], Said());
    }

    [Fact]
    public void TheOkButtonIsSaidAsTheButton()
    {
        Cell(column: 0, KeyConfigTable.Keyboard, binding: 0x41);

        Cell(column: 0, KeyConfigTable.Keyboard, binding: 0x41, onButton: true);

        Assert.Equal(["OK, button"], Said().Skip(1));
    }

    [Fact]
    public void OffKeepsTheColumnAndRowAndSaysNothingOnARebind()
    {
        bindingsOn = false;
        Cell(column: 0, KeyConfigTable.Keyboard, binding: 0x41);

        Cell(column: 0, KeyConfigTable.Keyboard, binding: 0x26);

        Assert.Equal(["Keys Page, Tab Alpha, Act One, column 1, row 1 of 12"], Said());
    }

    [Fact]
    public void OffSaysNothingNewOnADeviceTabSwitch()
    {
        bindingsOn = false;
        Cell(column: 0, KeyConfigTable.Keyboard, binding: 0x41);

        Cell(column: 0, KeyConfigTable.Mouse, binding: 2);
        Cell(column: 1, KeyConfigTable.Mouse, binding: 1);

        Assert.Equal(["Act Two, column 2, row 1 of 12"], Said().Skip(1));
    }
}
