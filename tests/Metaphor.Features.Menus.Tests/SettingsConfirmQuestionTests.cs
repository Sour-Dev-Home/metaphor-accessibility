using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>A settings page's yes/no dialog says its question before the focused choice (#562): the save-changes one
/// after B on a page or A on its OK button, the Restore Defaults one after Start, as the by-ear runs of 2026-11-21 opened
/// them (docs/raw-sources/settings-confirm-dialogs-session-2026-11-21.md). Pad reads and cursor inputs in,
/// announcements out; made-up message text only.</summary>
[Trait("Category", "Unit")]
public sealed class SettingsConfirmQuestionTests
{
    private const string SystemSource =
        "@System_Choice_YESNO SEL 0\n{\nAye\nNay\n<WAIT>\n}\n\n" +
        "@System_Option_63\n{\nKeep these?\n<WAIT>\n}\n\n" +
        "@System_Option_64\n{\nBack to the start?\n<WAIT>\n}\n\n" +
        "@System_Option_111\n{\nBright enough?\n<WAIT>\n}";
    private const string SystemPcSource = "@System_tips_message_PC_47\n{\nKeep it? Back in <V 0> seconds.\n<WAIT>\n}";
    private const string YesNoClass = "YesNoChoiceSample@ope@ui@app";
    private const string ListClass = "?$ConfigTopChoicePc@VConfigTopChoicePcLayoutInit@ui@app@@@ope@ui@app";
    private const string SubScreenClass = "ConfigBrightnessChoice@ope@ui@app";
    private const string KeyConfigClass = "ConfigMenuChoiceKeyConfig@ope@ui@app";
    private const int OnKeyConfig = 0x46;
    private const int Settle = 0x1;
    private const int OnRow = 0x47;
    private const int OnOkButton = 0x43;
    private const int A = 0x4000;
    private const int B = 0x2000;
    private const int Start = 0x0008;

    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private readonly MenuScreens screens = new([YesNoDialogFocus.Screen, .. SettingsFocus.Screens]);
    private readonly SettingsConfirmQuestion question = new();
    private readonly MessageLibrary library = new();
    private long manager = 0x100;

    public SettingsConfirmQuestionTests()
    {
        var messages = new MessageEvents();
        messages.ObserveFiles(library);
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 6, SystemSource));
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message_PC.msg", 7, SystemPcSource));
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        screens.Observe(new YesNoDialogFocus(library, announcer, new TextCleaner(TextCleanerRules.None), question));
        screens.Observe(question);
    }

    private void Cursor(string screenClass, int row = 0, int flags = OnRow, int count = 20) =>
        cursors.Handled(new CursorInput(manager, 0x100, Settle, Result: 1, Top: row, Row: 0, flags, screenClass, count));

    private void OnPage(int row = 0, int flags = OnRow) => Cursor(SettingsPages.SystemPage.Screen.ScreenClass, row, flags);

    private void Press(int buttons)
    {
        question.Pad(0, buttons, made: true);
        question.Pad(0, 0, made: true);
    }

    private void DialogOpens()
    {
        manager++;
        Cursor(YesNoClass, count: 2);
    }

    private string LastSaid() => announcer.Said[^1].Text;

    [Fact]
    public void BOnAPageOpensTheSaveQuestion()
    {
        OnPage(row: 16);

        Press(B);
        DialogOpens();

        Assert.Equal("Keep these? Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void StartOnAPageOpensTheRestoreDefaultsQuestion()
    {
        OnPage(row: 3);

        Press(Start);
        DialogOpens();

        Assert.Equal("Back to the start? Aye, 1 of 2", LastSaid());
    }

    // Start on Key Configuration opened its Restore Defaults dialog with no select window
    // (docs/raw-sources/key-config-restore-defaults-session-2026-11-21.md).
    [Fact]
    public void StartOnKeyConfigurationOpensTheRestoreDefaultsQuestion()
    {
        Cursor(KeyConfigClass, row: 4, flags: OnKeyConfig, count: 23);

        Press(Start);
        DialogOpens();

        Assert.Equal("Back to the start? Aye, 1 of 2", LastSaid());
    }

    // No save question was seen there: B opened no dialog in that run.
    [Fact]
    public void BOnKeyConfigurationGivesNoQuestion()
    {
        Cursor(KeyConfigClass, row: 4, flags: OnKeyConfig, count: 23);

        Press(B);
        DialogOpens();

        Assert.Equal("Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void AOnThePagesOkButtonOpensTheSaveQuestion()
    {
        OnPage(row: 0, flags: OnOkButton);

        Press(A);
        DialogOpens();

        Assert.Equal("Keep these? Aye, 1 of 2", LastSaid());
    }

    // A on a row opens that row's own screen, not one of these two dialogs.
    [Fact]
    public void AOnARowGivesNoQuestion()
    {
        OnPage(row: 2);

        Press(A);
        DialogOpens();

        Assert.Equal("Aye, 1 of 2", LastSaid());
    }

    // B on the brightness screen opened a dialog both times
    // (docs/raw-sources/settings-brightness-confirm-session-2026-11-21.md); its question is said only while tested.
    [Fact]
    public void BOnAScreenOpenedFromAPageGivesNoQuestion()
    {
        OnPage(row: 2);
        manager++;
        Cursor(SubScreenClass, count: 1);

        Press(B);
        DialogOpens();

        Assert.Equal("Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void BOnTheBrightnessScreenOpensTheBrightnessQuestionWhileTested()
    {
        var tested = new SettingsConfirmQuestion(brightnessOn: () => true);
        screens.Observe(new YesNoDialogFocus(library, announcer, new TextCleaner(TextCleanerRules.None), tested));
        screens.Observe(tested);
        OnPage(row: 2);
        manager++;
        Cursor(SubScreenClass, count: 1);

        tested.Pad(0, B, made: true);
        tested.Pad(0, 0, made: true);
        DialogOpens();

        // The default-built focus says the bare choice first; the tested one's line comes last.
        Assert.Equal("Bright enough? Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void TheBrightnessQuestionIsKeptBackWhileItsSettingIsOff()
    {
        var off = new SettingsConfirmQuestion(brightnessOn: () => false);
        screens.Observe(off);
        OnPage(row: 2);
        manager++;
        Cursor(SubScreenClass, count: 1);

        off.Pad(0, B, made: true);

        Assert.Null(off.TakeQuestion());
    }

    [Fact]
    public void StartOnTheBrightnessScreenGivesNoQuestion()
    {
        var tested = new SettingsConfirmQuestion(brightnessOn: () => true);
        screens.Observe(tested);
        OnPage(row: 2);
        manager++;
        Cursor(SubScreenClass, count: 1);

        tested.Pad(0, Start, made: true);

        Assert.Null(tested.TakeQuestion());
    }

    // B with nothing changed goes straight to the category list; a dialog opened later isn't the save one.
    [Fact]
    public void AQuestionIsForgottenWhenAnotherScreenOpensFirst()
    {
        OnPage();
        Press(B);
        manager++;
        Cursor(ListClass, count: 5);

        DialogOpens();

        Assert.Equal("Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void AQuestionIsForgottenWhenTheFocusMovesFirst()
    {
        OnPage();
        Press(Start);
        OnPage(row: 1);

        DialogOpens();

        Assert.Equal("Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void AQuestionIsSaidOnceAndMovesSayTheChoiceAlone()
    {
        OnPage();
        Press(B);
        DialogOpens();

        cursors.Handled(new CursorInput(manager, 0x100, Settle, Result: 1, Top: 1, Row: 0, 0x46, YesNoClass, 2));

        Assert.Equal(["Keep these? Aye, 1 of 2", "Nay, 2 of 2"], announcer.Said.Select(said => said.Text));
    }

    // A read the game reports as not made (#225), or a button still held from before, is no press.
    [Fact]
    public void OnlyAMadeReadsNewPressCounts()
    {
        question.Pad(0, B, made: true);
        OnPage();

        question.Pad(0, B, made: true);
        question.Pad(1, Start, made: false);
        DialogOpens();

        Assert.Equal("Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void ThePressOnAnyPadCounts()
    {
        OnPage();

        question.Pad(1, B, made: true);
        DialogOpens();

        Assert.Equal("Keep these? Aye, 1 of 2", LastSaid());
    }

    private const int Tab = 0x09;
    private const int Space = 0x20;
    private const int CKey = 0x43;
    private const int Escape = 0x1B;

    private static void Type(SettingsConfirmQuestion watched, int key)
    {
        watched.Keys([key]);
        watched.Keys([]);
    }

    // #1565, by ear 2026-12-04: Tab opened Return to default settings and only the answer was said.
    [Fact]
    public void TabOnAPageOpensTheRestoreDefaultsQuestion()
    {
        OnPage(row: 3);

        Type(question, Tab);
        DialogOpens();

        Assert.Equal("Back to the start? Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void TabOnKeyConfigurationOpensTheRestoreDefaultsQuestion()
    {
        Cursor(KeyConfigClass, row: 4, flags: OnKeyConfig, count: 23);

        Type(question, Tab);
        DialogOpens();

        Assert.Equal("Back to the start? Aye, 1 of 2", LastSaid());
    }

    [Theory]
    [InlineData(CKey)]
    [InlineData(Escape)]
    public void BackOnAPageOpensTheSaveQuestion(int key)
    {
        OnPage(row: 16);

        Type(question, key);
        DialogOpens();

        Assert.Equal("Keep these? Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void ConfirmOnThePagesOkButtonOpensTheSaveQuestionButNotOnARow()
    {
        OnPage(row: 0, flags: OnOkButton);
        Type(question, Space);
        DialogOpens();
        Assert.Equal("Keep these? Aye, 1 of 2", LastSaid());

        OnPage(row: 2);
        Type(question, Space);
        DialogOpens();
        Assert.Equal("Aye, 1 of 2", LastSaid());
    }

    // The keys are the live map's (#1506): Restore Defaults moved to M opens on M, not on Tab.
    [Fact]
    public void TheMenuKeyIsTheOneItIsBoundToNow()
    {
        var remapped = new SettingsConfirmQuestion
        {
            BoundKeys = new BoundKeys(() => new Dictionary<int, ActionBinding> { [6] = new(0, 0, 0x4D) }, _ => null),
        };
        screens.Observe(new YesNoDialogFocus(library, announcer, new TextCleaner(TextCleanerRules.None), remapped));
        screens.Observe(remapped);
        OnPage(row: 3);

        Type(remapped, Tab);
        DialogOpens();
        Assert.Equal("Aye, 1 of 2", LastSaid());

        OnPage(row: 3);
        Type(remapped, 0x4D);
        DialogOpens();
        Assert.Equal("Back to the start? Aye, 1 of 2", LastSaid());
    }

    // The graphics revert countdown (docs/findings/settings-revert-and-language-dialogs-static.md): the page opens it
    // after its save question when a Graphics or Display setting changed. Said only while tested.
    private SettingsConfirmQuestion RevertTested()
    {
        var tested = new SettingsConfirmQuestion { RevertOn = () => true };
        screens.Observe(new YesNoDialogFocus(library, announcer, new TextCleaner(TextCleanerRules.None), tested));
        screens.Observe(tested);
        return tested;
    }

    private static void PressOn(SettingsConfirmQuestion watched, int buttons)
    {
        watched.Pad(0, buttons, made: true);
        watched.Pad(0, 0, made: true);
    }

    [Fact]
    public void TheDialogAfterTheSaveQuestionAsksTheRevertQuestionWhileTested()
    {
        var tested = RevertTested();
        OnPage(row: 0, flags: OnOkButton);
        PressOn(tested, A);
        DialogOpens();

        PressOn(tested, A);
        DialogOpens();

        Assert.Equal("Keep it? Back in seconds. Aye, 1 of 2", LastSaid());
    }

    // The page may take the focus back before it opens the countdown (its deferred path, vf48).
    [Fact]
    public void TheRevertQuestionOutlastsThePageTakingTheFocusBack()
    {
        var tested = RevertTested();
        OnPage(row: 16);
        PressOn(tested, B);
        DialogOpens();
        PressOn(tested, A);
        manager++;
        OnPage(row: 16);

        DialogOpens();

        Assert.Equal("Keep it? Back in seconds. Aye, 1 of 2", LastSaid());
    }

    // Moving between Yes and No on the save question before answering keeps the countdown's question.
    [Fact]
    public void TheRevertQuestionOutlastsMovesInTheSaveDialog()
    {
        var tested = RevertTested();
        OnPage(row: 16);
        PressOn(tested, B);
        DialogOpens();
        cursors.Handled(new CursorInput(manager, 0x100, Settle, Result: 1, Top: 1, Row: 0, 0x46, YesNoClass, 2));
        cursors.Handled(new CursorInput(manager, 0x100, Settle, Result: 1, Top: 0, Row: 0, 0x46, YesNoClass, 2));
        PressOn(tested, A);

        DialogOpens();

        Assert.Equal("Keep it? Back in seconds. Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void TheRevertQuestionIsKeptBackWhileItsSettingIsOff()
    {
        OnPage(row: 16);
        Press(B);
        DialogOpens();
        Press(A);

        DialogOpens();

        Assert.Equal("Aye, 1 of 2", LastSaid());
    }

    // Nothing to revert: the save question goes on to the category list, so a later dialog isn't the countdown.
    [Fact]
    public void TheRevertQuestionIsForgottenWhenTheCategoryListOpens()
    {
        var tested = RevertTested();
        OnPage(row: 16);
        PressOn(tested, B);
        DialogOpens();
        PressOn(tested, A);
        manager++;
        Cursor(ListClass, count: 5);

        DialogOpens();

        Assert.Equal("Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void TheRevertQuestionIsForgottenWhenThePageFocusMoves()
    {
        var tested = RevertTested();
        OnPage(row: 16);
        PressOn(tested, B);
        DialogOpens();
        manager++;
        OnPage(row: 16);
        OnPage(row: 15);

        DialogOpens();

        Assert.Equal("Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void OnlyTheSaveQuestionIsFollowedByTheRevertQuestion()
    {
        var tested = RevertTested();
        OnPage(row: 3);
        PressOn(tested, Start);
        DialogOpens();
        PressOn(tested, A);
        manager++;
        OnPage(row: 3);

        DialogOpens();

        Assert.Equal("Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void TheRevertQuestionIsAskedOnce()
    {
        var tested = RevertTested();
        OnPage(row: 16);
        PressOn(tested, B);
        DialogOpens();
        DialogOpens();

        DialogOpens();

        Assert.Equal("Aye, 1 of 2", LastSaid());
    }

    // A press on the page after the save question asks its own question, not the countdown.
    [Fact]
    public void APressOnThePageWinsOverTheRevertQuestion()
    {
        var tested = RevertTested();
        OnPage(row: 16);
        PressOn(tested, B);
        DialogOpens();
        manager++;
        OnPage(row: 16);
        PressOn(tested, Start);

        DialogOpens();

        Assert.Equal("Back to the start? Aye, 1 of 2", LastSaid());
    }

    // A key held down across reads is one press: the focus moving forgets it, and holding it on gives no question.
    [Fact]
    public void AHeldKeyIsOnePress()
    {
        OnPage(row: 3);
        question.Keys([Tab]);
        OnPage(row: 4);

        question.Keys([Tab]);
        DialogOpens();

        Assert.Equal("Aye, 1 of 2", LastSaid());
    }
}
