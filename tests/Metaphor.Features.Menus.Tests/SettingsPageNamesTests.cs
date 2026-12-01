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
        "System_Other_02",
    ];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MenuScreens screens = new(SettingsFocus.Screens);
    private bool tested = true;

    public SettingsPageNamesTests()
    {
        var library = new MessageLibrary();
        screens.MenusRead(open: true);
        screens.Observe(new SettingsFocus(library, announcer, new TextCleaner(TextCleanerRules.None))
        {
            TestedRowIds = () => tested,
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

    private void Cursor(string screenClass, int count, int index, SettingValues? values = null) =>
        screens.Observe(new CursorInput(0xb0, 0x100, 0x1, 1, Top: index, Row: 0, Flags: 0x47, screenClass, count,
            Values: values));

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
