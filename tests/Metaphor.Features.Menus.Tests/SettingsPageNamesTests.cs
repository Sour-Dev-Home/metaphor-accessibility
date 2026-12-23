using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>#1087: the Sound, Graphics and Display rows' names and the Screen Brightness screen's level on game build
/// 548ddc95, said while <c>speech.settingsValues</c> (testing) is on; with it off, those rows and the screen say their
/// position as before. Hook events in, announcements out; made-up text and values only.</summary>
[Trait("Category", "Unit")]
public sealed class SettingsPageNamesTests
{
    private const string SystemFile = "EN/message/system/System_Message.msg";
    private const string SystemPage = "?$ConfigMenuChoicePcT@$0HG@@ope@ui@app";
    private const string SoundPage = "?$ConfigMenuChoicePcT@$0HH@@ope@ui@app";
    private const string GraphicsPage = "?$ConfigMenuChoicePcT@$0HI@@ope@ui@app";
    private const string DisplayPage = "?$ConfigMenuChoicePcT@$0HJ@@ope@ui@app";
    private const string BrightnessScreen = "ConfigBrightnessChoice@ope@ui@app";

    private static readonly string[] Labels =
    [
        "System_subject_name_PC_29", "System_subject_name_PC_30", "System_subject_name_PC_31", "System_Option_93",
        "System_subject_name_PC_28", "System_subject_name_PC_32", "System_Option_26", "System_subject_name_PC_35",
        "System_subject_name_PC_36", "System_subject_name_PC_63", "System_subject_name_PC_60",
        "System_subject_name_PC_39", "System_subject_name_PC_40", "System_subject_name_PC_42",
        "System_subject_name_PC_43", "System_subject_name_PC_44", "System_subject_name_PC_45", "System_Other_01",
        "System_Other_02", "System_subject_name_PC_62", "System_select_name_PC_07", "System_select_name_PC_08",
        "System_subject_name_PC_61", "System_tips_message_PC_73", "System_select_name_PC_09",
        "System_tips_message_PC_75", "System_tips_message_PC_76", "System_select_name_PC_10", "System_Option_14",
        "System_Option_16", "System_Option_17", "System_Option_18", "System_Option_19", "System_Option_20",
        "System_Option_103", "System_Option_89", "System_subject_name_PC_64", "System_select_name_PC_11",
        "System_select_name_PC_12", "System_select_name_PC_13",
    ];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MenuScreens screens = new(SettingsFocus.Screens);
    private readonly FakeClock clock = new();
    private bool tested = true;
    private Func<int, DisplayMode?> modes = _ => null;

    public SettingsPageNamesTests()
    {
        var library = new MessageLibrary();
        screens.MenusRead(open: true);
        screens.Observe(new SettingsFocus(
            library, announcer, new TextCleaner(TextCleanerRules.None), SettingsPageRows.Steam18330018,
            KeyConfigTab.Steam18330018, clock)
        {
            TestedRowIds = () => tested,
            DisplayMode = index => modes(index),
        });
        var files = new MessageEvents();
        files.ObserveFiles(library);
        files.Compiled(new MessageFileCompiled(
            SystemFile, 5, string.Join("\n\n", Labels.Select(label => Message(label, $"Fake {label}")))));
    }

    // Each page's rows in its fetch order (docs/raw-sources/settings-page-names-sessions-2026-11-24-to-30.md).
    [Theory]
    [InlineData(SoundPage, 6, 0, "Fake System_subject_name_PC_29, 1 of 6")]
    [InlineData(SoundPage, 6, 3, "Fake System_Option_93, 4 of 6")]
    [InlineData(SoundPage, 6, 4, "Fake System_subject_name_PC_28, 5 of 6")]
    [InlineData(SoundPage, 6, 5, "Fake System_subject_name_PC_32, 6 of 6")]
    [InlineData(GraphicsPage, 6, 0, "Fake System_Option_26, 1 of 6")]
    [InlineData(GraphicsPage, 6, 4, "Fake System_subject_name_PC_60, 5 of 6")]
    [InlineData(GraphicsPage, 6, 5, "Fake System_subject_name_PC_40, 6 of 6")]
    [InlineData(GraphicsPage, 7, 0, "Fake System_Option_26, 1 of 7")]
    [InlineData(GraphicsPage, 7, 5, "Fake System_subject_name_PC_39, 6 of 7")]
    [InlineData(GraphicsPage, 7, 6, "Fake System_subject_name_PC_40, 7 of 7")]
    [InlineData(DisplayPage, 4, 0, "Fake System_subject_name_PC_42, 1 of 4")]
    [InlineData(DisplayPage, 4, 1, "Fake System_subject_name_PC_43, 2 of 4")]
    [InlineData(DisplayPage, 4, 3, "Fake System_subject_name_PC_45, 4 of 4")]
    public void EachRowSaysItsNameWhileTested(string page, int count, int index, string said)
    {
        Cursor(page, count, index);

        Assert.Equal(said, announcer.Said[^1].Text);
    }

    [Theory]
    [InlineData(SoundPage, 6, 0, "1 of 6")]
    [InlineData(GraphicsPage, 6, 4, "5 of 6")]
    [InlineData(GraphicsPage, 7, 5, "6 of 7")]
    [InlineData(DisplayPage, 4, 1, "2 of 4")]
    public void WithoutTheTestedSettingEachRowSaysItsPositionAlone(string page, int count, int index, string said)
    {
        tested = false;

        Cursor(page, count, index);

        Assert.Equal(said, announcer.Said[^1].Text);
    }

    // Sound's Voice Selection (setting 23) names its two languages, not Off and On: 0 is English (System_Other_02) and
    // 1 Japanese (System_Other_01), by ear 2026-12-01b (#1087).
    [Theory]
    [InlineData(0, "Fake System_Other_02")]
    [InlineData(1, "Fake System_Other_01")]
    public void VoiceSelectionSaysItsLanguage(int value, string language)
    {
        Cursor(SoundPage, 6, 3, Values((23, value)));

        Assert.Equal($"Fake System_Option_93, {language}, 4 of 6", announcer.Said[^1].Text);
    }

    // In play, System rows 0-6 are named in the order the page fetches them (session 2026-12-01b, #1087), while tested.
    [Theory]
    [InlineData(0, "Fake System_Option_14, Off, 1 of 24")]
    [InlineData(2, "Fake System_Option_17, Off, 3 of 24")]
    [InlineData(3, "Fake System_Option_18, Off, 4 of 24")]
    [InlineData(6, "Fake System_Option_103, Off, 7 of 24")]
    public void InPlaySystemsFirstRowsSayTheirFetchOrderNames(int index, string said)
    {
        Cursor(SystemPage, 24, index, Values((3, 0)));

        Assert.Equal(said, announcer.Said[^1].Text);
    }

    // #2463: in play, rows 2-6 each moved one setting, 6 to 10 in row order, between 0 and 1 (session 2026-12-21,
    // build 548ddc95), so they say Off and On as the title page's on/off rows do, not 0 and 1.
    [Theory]
    [InlineData(2, 6, 0, "Fake System_Option_17, Off")]
    [InlineData(2, 6, 1, "Fake System_Option_17, On")]
    [InlineData(3, 7, 0, "Fake System_Option_18, Off")]
    [InlineData(3, 7, 1, "Fake System_Option_18, On")]
    [InlineData(4, 8, 0, "Fake System_Option_19, Off")]
    [InlineData(4, 8, 1, "Fake System_Option_19, On")]
    [InlineData(5, 9, 0, "Fake System_Option_20, Off")]
    [InlineData(5, 9, 1, "Fake System_Option_20, On")]
    [InlineData(6, 10, 0, "Fake System_Option_103, Off")]
    [InlineData(6, 10, 1, "Fake System_Option_103, On")]
    public void InPlaySystemsOnOffRowsSayOffAndOn(int index, int id, int value, string said)
    {
        Cursor(SystemPage, 24, index, Values((id, value)));

        Assert.Equal($"{said}, {index + 1} of 24", announcer.Said[^1].Text);
    }

    // Untested, the rows pinned for #2463 say their position alone, as the #1087 rows do.
    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void WithoutTheTestedSettingTheNewInPlayRowsSayNoValue(int index)
    {
        tested = false;

        Cursor(SystemPage, 24, index, Values((index + 4, 1)));

        Assert.Equal($"{index + 1} of 24", announcer.Said[^1].Text);
    }

    // #2464: Display's Screen Mode moved setting 45 (session 2026-12-21); its three choices are the game's own words,
    // in the order of its list in the value-widget switch (serials 11631, 11630, 11629).
    [Theory]
    [InlineData(0, "Fake System_select_name_PC_13")]
    [InlineData(1, "Fake System_select_name_PC_12")]
    [InlineData(2, "Fake System_select_name_PC_11")]
    public void ScreenModeSaysItsMode(int value, string mode)
    {
        Cursor(DisplayPage, 4, 1, Values((45, value)));

        Assert.Equal($"Fake System_subject_name_PC_43, {mode}, 2 of 4", announcer.Said[^1].Text);
    }

    // #2464: Resolution (setting 44) is an index into the game's display-mode list, read from memory; said as width by
    // height on reaching the row.
    [Fact]
    public void ResolutionSaysTheModeItsIndexPicks()
    {
        modes = index => index == 3 ? new DisplayMode(1234, 567) : null;

        Cursor(DisplayPage, 4, 0, Values((44, 3)));

        Assert.Equal("Fake System_subject_name_PC_42, 1234 by 567, 1 of 4", announcer.Said[^1].Text);
    }

    // A change is said once it has been still (#735), as the mode the new index picks.
    [Fact]
    public void ChangingResolutionSaysTheNewMode()
    {
        modes = index => new DisplayMode(1000 + index, 500 + index);
        Cursor(DisplayPage, 4, 0, Values((44, 3)));

        Cursor(DisplayPage, 4, 0, Values((44, 2)));
        clock.Advance(TimeSpan.FromMilliseconds(200));

        Assert.Equal("1002 by 502", announcer.Said[^1].Text);
    }

    // An unread list (the global not located, a failed read, an entry that isn't a mode) says nothing new: the index.
    [Fact]
    public void AnUnreadModeSaysTheIndex()
    {
        Cursor(DisplayPage, 4, 0, Values((44, 7)));

        Assert.Equal("Fake System_subject_name_PC_42, 7, 1 of 4", announcer.Said[^1].Text);
    }

    // Behind testing, like the page's other values: off, Resolution says its position and nothing is read.
    [Fact]
    public void WithoutTheTestedSettingResolutionSaysItsPosition()
    {
        tested = false;
        var asked = false;
        modes = _ =>
        {
            asked = true;
            return new DisplayMode(1234, 567);
        };

        Cursor(DisplayPage, 4, 0, Values((44, 3)));

        Assert.Equal("1 of 4", announcer.Said[^1].Text);
        Assert.False(asked);
    }

    // The mode list is Resolution's alone: another row's value is never looked up in it.
    [Fact]
    public void OtherRowsDontReadTheModeList()
    {
        modes = _ => new DisplayMode(1234, 567);

        Cursor(DisplayPage, 4, 3, Values((47, 1)));

        Assert.Equal("Fake System_subject_name_PC_45, On, 4 of 4", announcer.Said[^1].Text);
    }

    // Untested, those seven rows say their position alone, while row 7 on, pinned by the walk, keeps its name.
    [Theory]
    [InlineData(3, "4 of 24")]
    [InlineData(7, "Fake System_Option_89, 8 of 24")]
    public void WithoutTheTestedSettingOnlyTheWalkedSystemRowsAreNamed(int index, string said)
    {
        tested = false;

        Cursor(SystemPage, 24, index);

        Assert.Equal(said, announcer.Said[^1].Text);
    }

    // Dash (setting 43) says Off and On, by ear 2026-12-01b (#957): it said 0 and 1.
    [Theory]
    [InlineData(0, "Off")]
    [InlineData(1, "On")]
    public void DashSaysOffAndOn(int value, string word)
    {
        Cursor(SystemPage, 24, 23, Values((43, value)));

        Assert.Equal($"Fake System_subject_name_PC_64, {word}, 24 of 24", announcer.Said[^1].Text);
    }

    // The Brightness screen opened from Graphics row 1 says the level that page last held (setting 21).
    [Fact]
    public void TheBrightnessScreenSaysThePagesLevel()
    {
        Cursor(GraphicsPage, 6, 0, Values((21, 13)));

        Cursor(BrightnessScreen, 1, 0);

        Assert.Equal("Fake System_Option_26, 13", announcer.Said[^1].Text);
    }

    // Back on the screen from its confirm dialog, with no page event between, the page's level may be old.
    [Fact]
    public void ReenteringTheBrightnessScreenWithoutThePageSaysItsNameAlone()
    {
        Cursor(GraphicsPage, 6, 0, Values((21, 13)));
        Cursor(BrightnessScreen, 1, 0);
        Cursor("YesNoChoiceSample@ope@ui@app", 2, 0);

        Cursor(BrightnessScreen, 1, 0);

        Assert.Equal("Fake System_Option_26", announcer.Said[^1].Text);
    }

    // The screen's own level (+0x3e0) on opening, ahead of the page's copy, which changes only once the screen closes.
    [Fact]
    public void TheBrightnessScreenSaysItsOwnLevelWhenRead()
    {
        Cursor(GraphicsPage, 6, 0, Values((21, 13)));

        Cursor(BrightnessScreen, 1, 0, shown: 15);

        Assert.Equal("Fake System_Option_26, 15", announcer.Said[^1].Text);
    }

    // #1087 by-ear 2026-12-07 run 6: moving the slider said nothing. A held press steps about every 100 ms, so only the
    // level it settles on is said, 200 ms after its last step (#735), alone.
    [Fact]
    public void MovingTheSliderSaysTheLevelItSettlesOn()
    {
        Cursor(GraphicsPage, 6, 0, Values((21, 13)));
        Cursor(BrightnessScreen, 1, 0, shown: 13);
        foreach (var level in new[] { 14, 15, 16 })
        {
            Cursor(BrightnessScreen, 1, 0, shown: level);
            clock.Advance(TimeSpan.FromMilliseconds(100));
        }

        Assert.Equal("Fake System_Option_26, 13", announcer.Said[^1].Text);
        clock.Advance(TimeSpan.FromMilliseconds(100));

        Assert.Equal(["Fake System_Option_26, 13", "16"], announcer.Said.Skip(1).Select(said => said.Text));
        Assert.True(announcer.Said[^1].Interrupt);
    }

    [Fact]
    public void WithoutTheTestedSettingMovingTheSliderSaysNothing()
    {
        tested = false;
        Cursor(BrightnessScreen, 1, 0, shown: 13);
        Cursor(BrightnessScreen, 1, 0, shown: 12);
        clock.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(["1 of 1"], announcer.Said.Select(said => said.Text));
    }

    [Fact]
    public void TheBrightnessScreenWithNoPageLevelSaysItsName()
    {
        Cursor(BrightnessScreen, 1, 0);

        Assert.Equal("Fake System_Option_26", announcer.Said[^1].Text);
    }

    [Fact]
    public void WithoutTheTestedSettingTheBrightnessScreenSaysItsPosition()
    {
        tested = false;
        Cursor(GraphicsPage, 6, 0, Values((21, 13)));

        Cursor(BrightnessScreen, 1, 0);

        Assert.Equal("1 of 1", announcer.Said[^1].Text);
    }

    // Graphics rows 1-5 name their values from the game's own lists (docs/findings/graphics-value-names-static.md):
    // Graphics Quality (38), Rendering Scale (39, drawn as percentages), Ambient Occlusion (40, the on/off toggle),
    // Texture Quality (41) and Anti-Aliasing (49).
    [Theory]
    [InlineData(1, 38, 0, "Fake System_subject_name_PC_35, Fake System_subject_name_PC_62, 2 of 6")]
    [InlineData(1, 38, 1, "Fake System_subject_name_PC_35, Fake System_select_name_PC_07, 2 of 6")]
    [InlineData(1, 38, 2, "Fake System_subject_name_PC_35, Fake System_select_name_PC_08, 2 of 6")]
    [InlineData(1, 38, 3, "Fake System_subject_name_PC_35, Fake System_subject_name_PC_61, 2 of 6")]
    [InlineData(2, 39, 0, "Fake System_subject_name_PC_36, 50%, 3 of 6")]
    [InlineData(2, 39, 2, "Fake System_subject_name_PC_36, 100%, 3 of 6")]
    [InlineData(2, 39, 6, "Fake System_subject_name_PC_36, 200%, 3 of 6")]
    [InlineData(3, 40, 0, "Fake System_subject_name_PC_63, Off, 4 of 6")]
    [InlineData(3, 40, 1, "Fake System_subject_name_PC_63, On, 4 of 6")]
    [InlineData(4, 41, 0, "Fake System_subject_name_PC_60, Fake System_tips_message_PC_73, 5 of 6")]
    [InlineData(4, 41, 1, "Fake System_subject_name_PC_60, Fake System_select_name_PC_09, 5 of 6")]
    [InlineData(5, 49, 0, "Fake System_subject_name_PC_40, Fake System_tips_message_PC_75, 6 of 6")]
    [InlineData(5, 49, 1, "Fake System_subject_name_PC_40, Fake System_tips_message_PC_76, 6 of 6")]
    [InlineData(5, 49, 2, "Fake System_subject_name_PC_40, Fake System_select_name_PC_10, 6 of 6")]
    public void GraphicsRowsSayTheirValueNames(int index, int id, int value, string said)
    {
        Cursor(GraphicsPage, 6, index, Values((id, value)));

        Assert.Equal(said, announcer.Said[^1].Text);
    }

    // At 7 rows (V-Sync off) Frame Rate Limit sits before Anti-Aliasing, so Anti-Aliasing is row 6.
    [Theory]
    [InlineData(1, 38, 0, "Fake System_subject_name_PC_35, Fake System_subject_name_PC_62, 2 of 7")]
    [InlineData(6, 49, 1, "Fake System_subject_name_PC_40, Fake System_tips_message_PC_76, 7 of 7")]
    public void SevenRowGraphicsSaysTheSameValueNames(int index, int id, int value, string said)
    {
        Cursor(GraphicsPage, 7, index, Values((id, value)));

        Assert.Equal(said, announcer.Said[^1].Text);
    }

    // Ambient Occlusion's Off and On and Texture Quality's order aren't confirmed, and the 7-row order is fetch order
    // only, so without the tested setting those say their position; the 6-row lists the game's code orders still say
    // their value.
    [Theory]
    [InlineData(6, 3, 40, "4 of 6")]
    [InlineData(6, 4, 41, "5 of 6")]
    [InlineData(6, 1, 38, "Fake System_select_name_PC_07, 2 of 6")]
    [InlineData(6, 2, 39, "75%, 3 of 6")]
    [InlineData(6, 5, 49, "Fake System_tips_message_PC_76, 6 of 6")]
    [InlineData(7, 6, 49, "7 of 7")]
    public void WithoutTheTestedSettingOnlyPinnedGraphicsValuesAreSaid(int count, int index, int id, string said)
    {
        tested = false;

        Cursor(GraphicsPage, count, index, Values((id, 1)));

        Assert.Equal(said, announcer.Said[^1].Text);
    }

    private void Cursor(string screenClass, int count, int index, SettingValues? values = null, int? shown = null) =>
        screens.Observe(new CursorInput(0xb0, 0x100, 0x1, 1, Top: index, Row: 0, Flags: 0x47, screenClass, count,
            Values: values, Shown: shown));

    // A page's values with the given settings set and every other one 0 (SettingValues' layout).
    private static SettingValues Values(params (int Id, int Value)[] values)
    {
        var bytes = new byte[SettingsPages.WorkingCopyLength];
        BitConverter.GetBytes(SettingValues.Count).CopyTo(bytes, 0x8);
        foreach (var (id, value) in values)
        {
            BitConverter.GetBytes(value).CopyTo(bytes, 0x10 + (4 * id));
        }
        return SettingValues.Of(bytes)!;
    }

    private static string Message(string label, string text) => $"//--------\n@{label}\n{{\n{text}\n<WAIT>\n}}";
}
