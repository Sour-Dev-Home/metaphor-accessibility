using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>#561: the Screen Brightness screen's instruction on opening, and the text-language and audio-device lists'
/// heading and positions while tested (docs/findings/settings-language-and-audio-lists-static.md). Cursor inputs in,
/// announcements out; made-up message text only.</summary>
[Trait("Category", "Unit")]
public sealed class SettingsSubScreensTests
{
    private const string BrightnessScreen = "ConfigBrightnessChoice@ope@ui@app";
    private const string TitleBrightnessScreen = "TitleConfigBrightnessChoice@ope@ui@app";
    private const string LanguageList = "UUIC_Common_CampLanguageSelect@ui@app";
    private const string AudioList = "UUIC_Common_CampAudioSelectPc@ui@app";
    private const string Source =
        "@System_Option_85\n{\nDim it till the moon hides.\n<WAIT>\n}\n\n" +
        "@System_Option_95\n{\nPick a tongue.\n<WAIT>\n}\n\n" +
        "@System_message_PC_32\n{\nPick a speaker.\n<WAIT>\n}";

    private readonly RecordingAnnouncer announcer = new();
    private readonly MenuScreens screens = new(SettingsFocus.Screens);
    private bool subLists = true;
    private long manager = 0xb0;

    public SettingsSubScreensTests()
    {
        var library = new MessageLibrary();
        screens.MenusRead(open: true);
        screens.Observe(new SettingsFocus(library, announcer, new TextCleaner(TextCleanerRules.None), TimeProvider.System)
        {
            SubLists = () => subLists,
        });
        var files = new MessageEvents();
        files.ObserveFiles(library);
        files.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 5, Source));
    }

    private void Cursor(string screenClass, int count, int index) =>
        screens.Observe(new CursorInput(manager, 0x100, 0x1, 1, Top: index, Row: 0, Flags: 0x46, screenClass, count));

    private string LastSaid() => announcer.Said[^1].Text;

    [Fact]
    public void TheBrightnessScreenSaysItsInstructionOnOpening()
    {
        Cursor(BrightnessScreen, 1, 0);

        Assert.Equal("1 of 1. Dim it till the moon hides.", LastSaid());
    }

    // The first-launch screen (TitleConfigBrightnessChoice) tells a new player the default is fine and what finishes.
    [Fact]
    public void TheFirstLaunchBrightnessScreenSaysTheDefaultIsFineAndWhatFinishes()
    {
        Cursor(TitleBrightnessScreen, 1, 0);

        Assert.StartsWith("1 of 1. Dim it till the moon hides. The default is fine to keep. To finish, press ", LastSaid());
        Assert.EndsWith(", then answer Yes.", LastSaid());
    }

    [Fact]
    public void TheFirstLaunchBrightnessScreenIsLeftAloneWhileTheSettingIsOff()
    {
        subLists = false;

        Cursor(TitleBrightnessScreen, 1, 0);

        Assert.Equal("1 of 1", LastSaid());
    }

    [Theory]
    [InlineData(LanguageList, 12, "Pick a tongue. 1 of 12")]
    [InlineData(AudioList, 9, "Pick a speaker. 1 of 9")]
    public void EachListSaysItsHeadingAndPositionOnOpening(string list, int count, string said)
    {
        Cursor(list, count, 0);

        Assert.Equal(said, LastSaid());
    }

    // The language list wraps from its last row to its first (session 2026-11-23 13.52, build 548ddc95).
    [Fact]
    public void AMoveSaysThePositionAlone()
    {
        Cursor(LanguageList, 12, 11);

        Cursor(LanguageList, 12, 0);

        Assert.Equal("1 of 12", LastSaid());
    }

    // Off, the settings focus leaves the lists and the instruction to others (the lists to the tested-screens fallback).
    [Fact]
    public void TheListsAndTheInstructionAreLeftAloneWhileTheirSettingIsOff()
    {
        subLists = false;

        Cursor(LanguageList, 12, 0);
        Cursor(LanguageList, 12, 1);
        manager++;
        Cursor(AudioList, 9, 0);
        manager++;
        Cursor(BrightnessScreen, 1, 0);

        Assert.Equal(["1 of 1"], announcer.Said.Select(said => said.Text));
    }

    // With the fallback beside it, as the menus module wires them: off says the position alone, once.
    [Theory]
    [InlineData(false, "3 of 12")]
    [InlineData(true, "Pick a tongue. 3 of 12")]
    public void WithTheFallbackEachOpeningIsSaidOnce(bool on, string said)
    {
        subLists = on;
        screens.Observe(new TestedScreensFallback(SettingsFocus.SubListScreens, () => subLists, announcer));

        Cursor(LanguageList, 12, 2);

        Assert.Equal([said], announcer.Said.Select(line => line.Text));
    }
}
