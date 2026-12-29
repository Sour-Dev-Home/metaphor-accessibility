using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>A yes/no dialog, such as the name-entry confirmation (#549), is recognised by its screen class and each
/// choice the cursor settles on spoken as "text, n of 2", each cutting off the last. The text is the line of the yes/no
/// choice message at the cursor's index (docs/raw-sources/yes-no-dialog-labels-2026-11-20.md). Hook events in (cursor
/// inputs carrying a screen class, message files compiled), announcements out; made-up choice text only.</summary>
[Trait("Category", "Unit")]
public sealed class YesNoDialogFocusTests
{
    private const string SystemFile = "EN/message/system/System_Message.msg";
    private const string SystemSource =
        "@System_Choice_OK\n{\nFine\n<WAIT>\n}\n\n@System_Choice_YESNO SEL 0\n{\nAye<COLOR -1>\nNay\n<WAIT>\n}\n\n" +
        "@System_NameEntry_08\n{\nIs the name <V 0>?\n<COLOR 0> *Settled *later.\n<WAIT>\n}\n\n" +
        "@System_mode_13\n{\nBegin on this one?\n<WAIT>\n}\n\n@MainMenu_Equip_24\n{\nSwap the gear?\n<WAIT>\n}\n\n" +
        "@System_Option_107\n{\nNew tongue, new name. Go on?\n<WAIT>\n}";
    private const string YesNo = "System_Choice_YESNO";
    private const string YesNoClass = "YesNoChoiceSample@ope@ui@app";
    private const long Dialog = 0xa0;
    private const int Settle = 0x1;
    private const int Up = 0x15;

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors;
    private readonly MenuScreens screens;
    private Func<bool, bool> sayPositions = _ => true;
    private readonly FakeClock clock = new();
    private readonly YesNoDialogFocus focus;
    private string? typedName;

    public YesNoDialogFocusTests()
    {
        var library = new MessageLibrary();
        cursors = new CursorEvents(Now);
        screens = new([YesNoDialogFocus.Screen, YesNoDialogFocus.ClassChange], first => sayPositions(first));
        screens.MenusRead(open: true);
        messages.ObserveFiles(library);
        cursors.Observe(screens);
        focus = new YesNoDialogFocus(library, announcer, new TextCleaner(TextCleanerRules.None))
        {
            TypedName = () => typedName,
            Clock = Now,
        };
        screens.Observe(focus);
        messages.ObserveChoices(focus);
        messages.ObserveSelects(focus);
        screens.Observe(new UnknownScreenFocus(announcer));
    }

    private void Cursor(int command, int row, int top = 0, string? screenClass = YesNoClass, long manager = Dialog, int? rowId = null) =>
        cursors.Handled(new CursorInput(manager, ClassRva: 0x100, command, Result: 1, top, row, Flags: 0x46, screenClass, Count: 2, RowId: rowId));

    private void SystemFileCompiled() => messages.Compiled(new MessageFileCompiled(SystemFile, 6, SystemSource));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    // The name-entry confirmation opened on index 1, then the player moved up to index 0 (log of 2026-11-20).
    [Fact]
    public void EachChoiceIsSpokenAsItsTextThenItsPosition()
    {
        SystemFileCompiled();

        Cursor(Settle, row: 0, top: 1);
        Cursor(Up, row: 0);
        Cursor(Settle, row: 0);

        Assert.Equal(
            [new Announcement("Nay, 2 of 2", Interrupt: true) { Kind = SpeechKind.Navigation }, new Announcement("Aye, 1 of 2", Interrupt: true) { Kind = SpeechKind.Navigation }],
            announcer.Said);
    }

    // #1452, 2026-12-03: the strongest-equipment prompt said only "1 of 2".
    [Fact]
    public void TheEquipmentChangeConfirmSaysItsQuestionThenItsChoiceOnOpening()
    {
        SystemFileCompiled();

        Cursor(Settle, row: 0, screenClass: "EquipMenuClassChangeConfirm@ope@ui@app");
        Cursor(Settle, row: 0, top: 1, screenClass: "EquipMenuClassChangeConfirm@ope@ui@app");

        Assert.Equal(["Swap the gear? Aye, 1 of 2", "Nay, 2 of 2"], Said());
    }

    // #540's run: once the title's handle cleared, the menus read closed, and the yes/no after the difficulty list was
    // silent; a second dialog opening on the same item is a new manager, so it is heard too.
    [Fact]
    public void ADialogIsSpokenWhileTheMenusAreClosedEachTimeItOpens()
    {
        SystemFileCompiled();
        screens.MenusRead(open: false);

        Cursor(Settle, row: 0, top: 1);
        Cursor(Settle, row: 0, top: 1, manager: 0xb0);

        Assert.Equal(["Nay, 2 of 2", "Nay, 2 of 2"], Said());
    }

    [Fact]
    public void AChoiceWhoseTextIsMissingIsSpokenByItsPosition()
    {
        Cursor(Settle, row: 1);

        Assert.Equal(["2 of 2"], Said());
    }

    [Fact]
    public void APositionPastTheTwoChoicesIsNotAnnounced()
    {
        SystemFileCompiled();

        Cursor(Settle, row: 2);

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void AnotherScreenIsNotSpokenAsAYesNoDialog()
    {
        SystemFileCompiled();

        Cursor(Settle, row: 1, screenClass: "SingleChoiceBase@ope@ui@app", manager: 0xb0);

        Assert.Equal(["2 of 2"], Said());
    }

    private void SelectOpened(string prompt, string choice = YesNo) =>
        messages.SelectOpened(new SelectRequested(1, prompt, choice));

    // #569: the name entry opens its confirmation itself, outside the scripts' choices, so its text was never heard.
    // It is said once, with the first focus in one announcement so neither cuts the other off; its asterisk line is a
    // note (the maintainer's wording, 2026-11-20). The typed name's tag is dropped until where it is held is known.
    [Fact]
    public void ADialogOpenedOutsideTheScriptsSpeaksItsTextWithTheFirstFocusOnly()
    {
        SystemFileCompiled();

        SelectOpened("System_NameEntry_08");
        Cursor(Settle, row: 0, top: 1);
        Cursor(Up, row: 0);
        Cursor(Settle, row: 0);

        Assert.Equal(
            [
                new Announcement("Is the name? Note: Settled *later. Nay, 2 of 2", Interrupt: true) { Kind = SpeechKind.Navigation },
                new Announcement("Aye, 1 of 2", Interrupt: true) { Kind = SpeechKind.Navigation },
            ],
            announcer.Said);
    }

    // #562: the text-language warning opens through the same select window call, with System_Option_99 or _107 as its
    // prompt (docs/findings/settings-revert-and-language-dialogs-static.md), so it says its question as it opens.
    [Fact]
    public void TheTextLanguageWarningSaysItsQuestionAsItOpens()
    {
        SystemFileCompiled();

        SelectOpened("System_Option_107");
        Cursor(Settle, row: 0);

        Assert.Equal(["New tongue, new name. Go on? Aye, 1 of 2"], Said());
    }

    // #850: the confirmation's <V 0> is the name just typed, said in its place and recorded by its length only.
    [Fact]
    public void TheNameConfirmationSaysTheTypedNameForItsValueTag()
    {
        SystemFileCompiled();
        typedName = "Ada";

        SelectOpened("System_NameEntry_08");
        Cursor(Settle, row: 0, top: 1);

        Assert.Equal(
            [new Announcement("Is the name Ada? Note: Settled *later. Nay, 2 of 2", Interrupt: true, Private: true) { Kind = SpeechKind.Navigation }],
            announcer.Said);
    }

    [Fact]
    public void WithoutAKnownNameTheTagIsLeftOutAsBefore()
    {
        SystemFileCompiled();

        SelectOpened("System_NameEntry_08");
        Cursor(Settle, row: 0, top: 1);

        Assert.Equal("Is the name? Note: Settled *later. Nay, 2 of 2", announcer.Said[0].Text);
        Assert.False(announcer.Said[0].Private);
    }

    // #569's second case: the difficulty list's confirmation.
    [Fact]
    public void AQuestionIsJoinedToTheFocusWithoutAComma()
    {
        SystemFileCompiled();

        SelectOpened("System_mode_13");
        Cursor(Settle, row: 0, top: 1);

        Assert.Equal(["Begin on this one? Nay, 2 of 2"], Said());
    }

    [Fact]
    public void TheTextIsSpokenOncePerOpening()
    {
        SystemFileCompiled();

        SelectOpened("System_mode_13");
        Cursor(Settle, row: 0, top: 1);
        clock.Advance(TimeSpan.FromSeconds(1));
        Cursor(Settle, row: 0, top: 1, manager: 0xb0);

        Assert.Equal(["Begin on this one? Nay, 2 of 2", "Nay, 2 of 2"], Said());
    }

    // #2520: the cursor told the difficulty confirmation's answer again 4 ms after it opened, and the name
    // confirmation's 270 and then 279 ms after (docs/findings/yes-no-dialog-tells-its-answer-again.md); each time the
    // answer alone cut the question off.
    [Theory]
    [InlineData("System_mode_13", "Begin on this one? Nay, 2 of 2")]
    [InlineData("System_NameEntry_08", "Is the name Ada? Note: Settled *later. Nay, 2 of 2")]
    public void AnAnswerToldAgainAsTheDialogOpensDoesNotCutItsQuestion(string prompt, string whole)
    {
        SystemFileCompiled();
        typedName = "Ada";

        SelectOpened(prompt);
        Cursor(Settle, row: 0, top: 1);
        After(4, () => Cursor(Settle, row: 0, top: 1, rowId: 1));
        After(270, () => Cursor(Settle, row: 0, top: 1, rowId: 1));
        After(279, () => Cursor(Settle, row: 0, top: 1, rowId: 1));

        Assert.Equal([whole], Said());
    }

    [Fact]
    public void AnAnswerToldAgainKeepsTheQuestionForRepeatAndEachMoveIsStillSaid()
    {
        SystemFileCompiled();

        SelectOpened("System_mode_13");
        Cursor(Settle, row: 0, top: 1);
        After(272, () => Cursor(Settle, row: 0, top: 1));

        Assert.Equal("Begin on this one? Nay, 2 of 2", focus.Repeat(announcer.Said[^1].Text));

        After(16, () => Cursor(Settle, row: 0));
        After(16, () => Cursor(Settle, row: 0, top: 1));

        Assert.Equal(["Begin on this one? Nay, 2 of 2", "Aye, 1 of 2", "Nay, 2 of 2"], Said());
    }

    // #664's "first focus only": the first focus says "Nay, 2 of 2" and the same answer told again would say "Nay".
    [Fact]
    public void AnAnswerToldAgainWithoutItsPositionDoesNotCutTheQuestion()
    {
        SystemFileCompiled();
        sayPositions = first => first;

        SelectOpened("System_mode_13");
        Cursor(Settle, row: 0, top: 1);
        After(4, () => Cursor(Settle, row: 0, top: 1, rowId: 1));

        Assert.Equal(["Begin on this one? Nay, 2 of 2"], Said());
    }

    [Fact]
    public void AnotherSystemChoiceToldAgainKeepsItsQuestionAndItsRows()
    {
        LostBattleChoice();

        LostRow(0, line: 0, count: 2);
        After(272, () => LostRow(0, line: 0, count: 2));
        After(16, () => LostRow(1, line: 1, count: 2));

        Assert.Equal(["Carry on? From the save, 1 of 2", "Stand up, 2 of 2"], Said());
    }

    [Fact]
    public void ANewWindowStraightAfterAQuestionIsSaid()
    {
        SystemFileCompiled();

        SelectOpened("System_mode_13");
        Cursor(Settle, row: 0, top: 1);
        SelectOpened("System_missing");
        After(272, () => Cursor(Settle, row: 0, top: 1));

        Assert.Equal(["Begin on this one? Nay, 2 of 2", "Nay, 2 of 2"], Said());
    }

    private long Now() => clock.GetTimestamp() / TimeSpan.TicksPerMillisecond;

    private void After(int milliseconds, Action happens)
    {
        clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        happens();
    }

    // The scripts' choices already speak their prompt (DialogueChoices, #82); the window they open is the same call.
    [Fact]
    public void AScriptsChoiceIsNotGivenItsPromptAgain()
    {
        SystemFileCompiled();

        messages.ChoiceOpened(new ChoiceRequested(1, "System_mode_13", YesNo));
        SelectOpened("System_mode_13");
        Cursor(Settle, row: 0, top: 1);

        Assert.Equal(["Nay, 2 of 2"], Said());
    }

    // The save prompt by ear (maintainer, 2026-11-21): the scripts' choice spoke "<prompt>" and the choice count, then
    // the dialog's first focus cut both off. After a scripts' choice the first focus waits its turn; moves still cut off.
    [Fact]
    public void AScriptsChoiceDialogsFirstFocusWaitsForThePrompt()
    {
        SystemFileCompiled();

        messages.ChoiceOpened(new ChoiceRequested(1, "System_mode_13", YesNo));
        SelectOpened("System_mode_13");
        Cursor(Settle, row: 0, top: 1);
        Cursor(Settle, row: 0, top: 0);

        Assert.Equal(
            [new Announcement("Nay, 2 of 2", Interrupt: false) { Kind = SpeechKind.Navigation }, new Announcement("Aye, 1 of 2", Interrupt: true) { Kind = SpeechKind.Navigation }],
            announcer.Said);
    }

    [Fact]
    public void ASystemChoiceWhoseRowsDontFitItsMessageSaysPositionsOnly()
    {
        SystemFileCompiled();

        SelectOpened("System_mode_13", choice: "System_Choice_OK");
        Cursor(Settle, row: 0, top: 1);

        Assert.Equal(["Begin on this one? 2 of 2"], Said());
    }

    [Fact]
    public void TheTextIsDroppedWhenAnotherScreenOpensFirst()
    {
        SystemFileCompiled();

        SelectOpened("System_mode_13");
        Cursor(Settle, row: 1, screenClass: "SingleChoiceBase@ope@ui@app", manager: 0xb0);
        Cursor(Settle, row: 0, top: 1);

        Assert.Equal(["2 of 2", "Nay, 2 of 2"], Said());
    }

    [Fact]
    public void APromptWithNoMessageGivesTheDialogNoText()
    {
        SystemFileCompiled();

        SelectOpened("System_missing");
        Cursor(Settle, row: 0, top: 1);

        Assert.Equal(["Nay, 2 of 2"], Said());
    }

    // #2098: after a lost battle the game opens a system choice on the same screen, with most of its message's lines
    // hidden (docs/findings/mine-questions-and-prompts-static.md): its rows were said "Yes", "No" and then nothing.
    private const string LostChoice = "Made_Up_Lost";

    private void LostBattleChoice(int kind = 1)
    {
        SystemFileCompiled();
        messages.Compiled(new MessageFileCompiled("EN/message/system/Made_Up.msg", 7,
            "@Made_Up_Prompt\n{\nCarry on?\n<WAIT>\n}\n\n@Made_Up_Lost SEL 0\n{\nFrom the save<COLOR -1>\nStand up<COLOR -1>\n" +
            "Fight again<COLOR -1>\nTo the title\n<WAIT>\n}"));
        messages.SelectOpened(new SelectRequested(kind, "Made_Up_Prompt", LostChoice));
    }

    private void LostRow(int row, int? line, int? count = 3) => cursors.Handled(new CursorInput(
        Dialog, ClassRva: 0x100, Settle, Result: 1, 0, row, Flags: 0x46, YesNoClass, Count: count, RowId: line));

    [Fact]
    public void ASystemChoiceOtherThanYesOrNoSaysItsQuestionAndTheRowsItShows()
    {
        LostBattleChoice();

        LostRow(0, line: 0);
        LostRow(1, line: 1);
        LostRow(2, line: 3);

        Assert.Equal(["Carry on? From the save, 1 of 3", "Stand up, 2 of 3", "To the title, 3 of 3"], Said());
    }

    [Fact]
    public void ARowWhoseLineIsUnknownSaysItsPositionNeverYesOrNo()
    {
        LostBattleChoice();

        LostRow(0, line: null);
        LostRow(1, line: 0);
        LostRow(2, line: 3, count: null);

        Assert.Equal(["Carry on? 1 of 3", "2 of 3", "To the title, 3"], Said());
    }

    [Fact]
    public void ADialogOfThreeRowsWithNoKnownChoiceIsNeverYesOrNo()
    {
        SystemFileCompiled();

        LostRow(1, line: 1);
        LostRow(2, line: 3);

        Assert.Equal(["2 of 3", "3 of 3"], Said());
    }

    [Fact]
    public void ADialogKnownToBeYesOrNoSaysSoWhateverCountIsRead()
    {
        SystemFileCompiled();
        SelectOpened("System_mode_13");

        LostRow(0, line: null, count: 40);

        Assert.Equal(["Begin on this one? Aye, 1 of 2"], Said());
    }

    [Fact]
    public void AReplyChoiceBeforeAYesNoLeavesItsAnswersAlone()
    {
        LostBattleChoice(kind: 0);

        Cursor(Settle, row: 0, top: 1);

        Assert.Equal(["Nay, 2 of 2"], Said());
    }

    [Fact]
    public void TheNextYesNoAfterASystemChoiceSaysItsOwnAnswers()
    {
        LostBattleChoice();
        LostRow(0, line: 0);
        SelectOpened("System_mode_13");

        Cursor(Settle, row: 0, manager: 0xc0);

        Assert.Equal(["Carry on? From the save, 1 of 3", "Begin on this one? Aye, 1 of 2"], Said());
    }
}
