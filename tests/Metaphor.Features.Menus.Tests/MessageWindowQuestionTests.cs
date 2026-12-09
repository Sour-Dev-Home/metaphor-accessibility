using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>A yes/no dialog opened under a message-window line, with no select window and no scripts' choice, says that
/// line as its question, then the focused answer (#1578): a battle event's prompt on 2026-12-08 said only "Yes, 1 of 2",
/// its question line having been cut by a press. The repeat binding on an open yes/no says the question, then the row.
/// Hook events in, announcements out; made-up message text only.</summary>
[Trait("Category", "Unit")]
public sealed class MessageWindowQuestionTests
{
    private const string SystemSource = "@System_Choice_YESNO SEL 0\n{\nAye\nNay\n<WAIT>\n}";
    private const string EventSource =
        "@MES_TEST_001\n{\nA fight starts.\n<WAIT>\n}\n\n@MES_TEST_002\n{\nJump in?\n<WAIT>\n}";
    private const string YesNoClass = "YesNoChoiceSample@ope@ui@app";
    private const long Dialog = 0xa0;
    private const int Settle = 0x1;

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors = new();
    private readonly MenuScreens screens = new([YesNoDialogFocus.Screen, QuickMenuFocus.Screen]);
    private readonly FocusedRowMemory row = new();
    private readonly MessageWindowQuestion question;
    private readonly YesNoDialogFocus focus;

    public MessageWindowQuestionTests()
    {
        var library = new MessageLibrary();
        messages.ObserveFiles(library);
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 6, SystemSource));
        messages.Compiled(new MessageFileCompiled("EN/message/event/test.msg", 7, EventSource));
        // In a battle: the menus read closed.
        screens.MenusRead(open: false);
        cursors.Observe(screens);
        question = new MessageWindowQuestion(library);
        messages.ObserveShownLines(question);
        focus = new YesNoDialogFocus(
            library, row.Tap(announcer), new TextCleaner(TextCleanerRules.None), new YesNoQuestions([question]));
        screens.Observe(row);
        screens.Observe(focus);
        messages.ObserveChoices(focus);
        messages.ObserveSelects(focus);
    }

    private void LineShown(string label) => messages.Shown(new LineShown(0, MessageLibrary.LabelHash(label)));

    private void Window(long message) => question.WindowRead(message);

    private void Cursor(int command, int index, string screenClass = YesNoClass, long manager = Dialog) =>
        cursors.Handled(new CursorInput(manager, 0x100, command, Result: 1, Top: index, Row: 0, 0x46, screenClass, Count: 2));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    private string? Repeat() => focus.Repeat(row.Said);

    // 2026-12-08 run 2: the question line came up, a press cut what was speaking, and the yes/no opened 1.3 s later
    // with the window still holding the line. The line is the window's, whatever speech made of it.
    [Fact]
    public void AYesNoOpenedUnderAWindowLineSaysThatLineThenTheAnswer()
    {
        Window(0x3e214d0);
        LineShown("MES_TEST_001");
        LineShown("MES_TEST_002");

        Cursor(Settle, index: 0);

        Assert.Equal(["Jump in? Aye, 1 of 2"], Said());
    }

    [Fact]
    public void RepeatOnTheYesNoSaysTheQuestionThenTheRow()
    {
        Window(0x3e214d0);
        LineShown("MES_TEST_002");
        Cursor(Settle, index: 0);
        Assert.Equal("Jump in? Aye, 1 of 2", Repeat());

        Cursor(Settle, index: 1);

        Assert.Equal("Jump in? Nay, 2 of 2", Repeat());
    }

    [Fact]
    public void AYesNoWithNoQuestionSaysTheRowAloneAsDoesRepeat()
    {
        Cursor(Settle, index: 0);

        Assert.Equal(["Aye, 1 of 2"], Said());
        Assert.Equal("Aye, 1 of 2", Repeat());
    }

    [Fact]
    public void ALineFromAWindowThatClosedIsNotTheQuestion()
    {
        Window(0x3e214d0);
        LineShown("MES_TEST_002");
        Window(0);

        Cursor(Settle, index: 0);

        Assert.Equal(["Aye, 1 of 2"], Said());
    }

    // A line can come before the read that sees its window open; the closed read before it doesn't drop it.
    [Fact]
    public void ALineShownBeforeItsWindowReadsOpenIsKept()
    {
        Window(0);
        LineShown("MES_TEST_002");
        Window(0);
        Window(0x3e214d0);

        Cursor(Settle, index: 0);

        Assert.Equal(["Jump in? Aye, 1 of 2"], Said());
    }

    // A window that can't be read gives no question, so an old line is never said for a new dialog.
    [Fact]
    public void AnUnreadableWindowGivesNoQuestion()
    {
        LineShown("MES_TEST_002");
        question.WindowRead(null);

        Cursor(Settle, index: 0);

        Assert.Equal(["Aye, 1 of 2"], Said());
    }

    [Fact]
    public void TheQuestionIsSaidOncePerLine()
    {
        Window(0x3e214d0);
        LineShown("MES_TEST_002");
        Cursor(Settle, index: 0);

        // A second yes/no, under the same line.
        Cursor(Settle, index: 0, manager: 0xb0);

        Assert.Equal(["Jump in? Aye, 1 of 2", "Aye, 1 of 2"], Said());
    }

    // The scripts' choice says its prompt itself (DialogueChoices, #82); the yes/no must not say it again.
    [Fact]
    public void AScriptsChoiceIsNotGivenTheWindowLine()
    {
        Window(0x3e214d0);
        LineShown("MES_TEST_002");
        messages.ChoiceOpened(new ChoiceRequested(0, "MES_TEST_002", "System_Choice_YESNO"));
        messages.SelectOpened(new SelectRequested(0, "MES_TEST_002", "System_Choice_YESNO"));

        Cursor(Settle, index: 0);

        Assert.Equal(["Aye, 1 of 2"], Said());
    }

    // Another screen's row is repeated as it is, with no yes/no question before it.
    [Fact]
    public void RepeatOnAnotherScreenAfterTheYesNoSaysItsRowAlone()
    {
        Window(0x3e214d0);
        LineShown("MES_TEST_002");
        Cursor(Settle, index: 0);

        row.Tap(announcer).Announce(new Announcement("Item, 1 of 3", Interrupt: true) { Kind = SpeechKind.Navigation });

        Assert.Equal("Item, 1 of 3", Repeat());
    }

    // 2026-12-09 release replay: two of the battle event's lines came up, then the yes/no. The event's script asks
    // MsgSystemConfirm with its own question label, which no line request carries
    // (docs/findings/battle-event-confirm-question-static.md), so the yes/no says that, not the last line.
    [Fact]
    public void ABattleEventYesNoSaysItsConfirmQuestionNotTheLastLine()
    {
        CompileBattleEvent();
        Window(0x3e214d0);
        LineShown("MES_BE_0602_004_000");
        LineShown("MES_BE_0602_005_000");

        Cursor(Settle, index: 0);

        Assert.Equal(["Send help? Aye, 1 of 2"], Said());
        Assert.Equal("Send help? Aye, 1 of 2", Repeat());
    }

    // Without the confirm's message file compiled, the window's line is still better than nothing.
    [Fact]
    public void ABattleEventYesNoWithoutItsConfirmMessageSaysTheLine()
    {
        messages.Compiled(new MessageFileCompiled(
            "EN/message/battle/event/BE_0602.msg", 8, "@MES_BE_0602_005_000\n{\nCan I go?\n<WAIT>\n}"));
        Window(0x3e214d0);
        LineShown("MES_BE_0602_005_000");

        Cursor(Settle, index: 0);

        Assert.Equal(["Can I go? Aye, 1 of 2"], Said());
    }

    private void CompileBattleEvent()
    {
        messages.Compiled(new MessageFileCompiled(
            "EN/message/system/CommandBattle_Message.msg", 8, "@CommandBattle_GALICAText_02\n{\nSend help?\n<WAIT>\n}"));
        messages.Compiled(new MessageFileCompiled(
            "EN/message/battle/event/BE_0602.msg", 9,
            "@MES_BE_0602_004_000\n{\nWatch out.\n<WAIT>\n}\n\n@MES_BE_0602_005_000\n{\nCan I go?\n<WAIT>\n}"));
    }
}
