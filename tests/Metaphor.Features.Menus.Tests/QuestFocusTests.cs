using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The quest list and an opened quest (#194): a row is named by the n-th quest name its view fetched (flags 9),
/// and an opened quest says the name (flags 10) and text (flags 7) fetched just before its cursor
/// (docs/findings/quest-message-serials-static.md). Hook events in, announcements out; made-up file text and serials
/// only.</summary>
[Trait("Category", "Unit")]
public sealed class QuestFocusTests
{
    private const string ListClass = "CampQuestChoice@ope@ui@app";
    private const string DetailClass = "CampQuestDetailChoice@ope@ui@app";
    private const string MainMenuClass = "RootMenuChoice@ope@ui@app";
    private const int Settle = 0x1;
    private const int Move = 0x14;
    private const int SystemFirst = 1300;
    private const int NameFirst = 500;
    private const int TextFirst = 600;
    private const int TypeSerial = SystemFirst;
    private const int Accepted = SystemFirst + 1;
    private const int Completed = SystemFirst + 2;
    private const int NoDeadline = SystemFirst + 3;
    private const int DaysLeft = SystemFirst + 4;
    private const int KindSerial = SystemFirst + 5;

    private static readonly string[] Names = ["Lost Cat", "Old Ruins", "Wolf Hunt", "Sky Fort"];
    private static readonly string[] Texts = ["Find the cat.", "Search the ruins", "Hunt the wolf."];

    // The system file's labels as the game has them: a type, two states, "No Deadline", the days label, another type.
    private static readonly string[][] System =
    [
        ["System_QUEST_07", "Hunt"], ["System_QUEST_14", "Accepted"], ["System_QUEST_16", "Completed"],
        ["System_Quest_list_15", "No Deadline"], ["System_Quest_list_13", "Days left:"], ["System_QUEST_12", "Operation"],
        ["System_QUEST_00", "Label 6"], ["System_QUEST_01", "Label 7"], ["System_QUEST_02", "Label 8"],
        ["System_QUEST_03", "Label 9"],
    ];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors;
    private bool on = true;
    private bool rowState = true;
    private bool whereOn;
    private readonly Dictionary<int, string> givers = [];
    private long now = 50_000;
    private readonly QuestFocus details;

    public QuestFocusTests()
    {
        cursors = new CursorEvents(() => now);
        var serials = new MessageSerials([
            new SerialRange("message/system/System_Message.msg", SystemFirst, 10),
            new SerialRange(MessageSerials.QuestNames, NameFirst, Names.Length),
            new SerialRange(MessageSerials.QuestTexts, TextFirst, Texts.Length),
        ]);
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        var focus = new QuestFocus(serials, announcer, new TextCleaner(TextCleanerRules.None), () => on)
        {
            RowState = () => rowState,
            WhereNow = () => new KnownGivers(givers),
            WhereNowOn = () => whereOn,
        };
        // The focus hears each cursor input before the screens turn it into a screen event, as MenusModule wires it.
        cursors.Observe(focus);
        cursors.Observe(screens);
        screens.Observe(focus);
        screens.Observe(new UnknownScreenFocus(announcer));
        details = focus;
        messages.ObserveFiles(serials);
        messages.ObserveSerials(focus);
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 20,
            string.Join("\n\n", System.Select(entry => Entry(entry[0], entry[1])))));
        messages.Compiled(new MessageFileCompiled("EN/message/quest/Quest_1.msg", 33,
            string.Join("\n\n", Names.Select((text, at) => Entry($"QuestName_{at:000}", text)))));
        messages.Compiled(new MessageFileCompiled("EN/message/quest/Quest_2.msg", 34,
            string.Join("\n\n", Texts.Select((text, at) => Entry($"QuestInfo_{at:000}_000", text)))));
    }

    private static string Entry(string label, string text) => $"//--------\n@{label}\n{{\n{text}\n<WAIT>\n}}";

    private void Fetched(int flags, params int[] fetched)
    {
        foreach (var serial in fetched)
        {
            messages.Resolved(new SerialResolved(serial, flags));
        }
    }

    // The list's view as the 2026-11-22 log fetched it: the first row's name, its kind label (a system message, flags
    // 9 too), then the other rows' names.
    private void ListView() =>
        Fetched(QuestFocus.RowNameFlags, NameFirst + 2, KindSerial, NameFirst + 1, NameFirst + 3, NameFirst);

    private void Cursor(string screenClass, int index, int? count, int command = Settle, long manager = 0xa0)
    {
        cursors.Handled(new CursorInput(manager, ClassRva: 0x100, command, Result: 1, Top: index, Row: 0, Flags: 0x46,
            screenClass, count));
        now += 10;
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void AListRowIsTheNthQuestNameTheViewFetched()
    {
        ListView();
        Cursor(ListClass, 0, count: 4);

        Assert.Equal(["Wolf Hunt, 1 of 4"], Said());
    }

    // #2240: the follow key acts on the highlighted quest, by its number and the game's name for it.
    [Fact]
    public void TheHighlightedQuestIsItsNumberAndName()
    {
        Assert.Null(details.Focused());

        ListView();
        Cursor(ListClass, 0, count: 4);
        Cursor(ListClass, 1, count: 4, Move);
        ListView();
        Cursor(ListClass, 1, count: 4);

        Assert.Equal(new FocusedQuest(1, "Old Ruins"), details.Focused());
    }

    [Fact]
    public void AKeysAnswerIsSaidThroughTheMenusSpeech()
    {
        details.Answer("Back to the story");

        Assert.Equal(["Back to the story"], Said());
    }

    [Fact]
    public void LeavingTheListLeavesNoQuestHighlighted()
    {
        ListView();
        Cursor(ListClass, 0, count: 4);
        Cursor(MainMenuClass, 0, count: 6);

        Assert.Null(details.Focused());
    }

    [Fact]
    public void AMoveThatFetchesTheViewAgainNamesTheNewRow()
    {
        ListView();
        Cursor(ListClass, 0, count: 4);
        Cursor(ListClass, 1, count: 4, Move);
        ListView();
        Cursor(ListClass, 1, count: 4);

        Assert.Equal(["Wolf Hunt, 1 of 4", "Old Ruins, 2 of 4"], Said());
    }

    [Fact]
    public void OffTheListSaysPositionsOnly()
    {
        on = false;
        ListView();
        Cursor(ListClass, 0, count: 4);

        Assert.Equal(["1 of 4"], Said());
    }

    [Fact]
    public void AnOpenedQuestSaysItsNameAndDescriptionThenStaysSilent()
    {
        ListView();
        Cursor(ListClass, 0, count: 4);
        Fetched(QuestFocus.TitleFlags, NameFirst + 2);
        Fetched(QuestFocus.DescriptionFlags, SystemFirst + 1, TextFirst + 1);
        Cursor(DetailClass, 0, count: 9, manager: 0xb0);
        Cursor(DetailClass, 1, count: 9, manager: 0xb0);

        Assert.Equal(["Wolf Hunt, 1 of 4", "Wolf Hunt. Search the ruins."], Said());
    }

    [Fact]
    public void OffAnOpenedQuestIsSilent()
    {
        on = false;
        Fetched(QuestFocus.TitleFlags, NameFirst);
        Fetched(QuestFocus.DescriptionFlags, TextFirst);
        Cursor(DetailClass, 0, count: 9, manager: 0xb0);

        Assert.Empty(Said());
    }

    [Fact]
    public void ANameFetchedBeforeAnotherScreensCursorIsNotAnOpenedQuests()
    {
        Fetched(QuestFocus.TitleFlags, NameFirst);
        Fetched(QuestFocus.DescriptionFlags, TextFirst);
        Cursor(MainMenuClass, 5, count: 9);
        var before = announcer.Said.Count;
        Cursor(DetailClass, 0, count: 9, manager: 0xb0);

        Assert.Equal(before, announcer.Said.Count);
    }

    // A row's fetches as the 2026-12-15 session's mark 11 had them: its name (flags 9), then its state (flags 7), its type
    // (flags 9) and, with none, "No Deadline" (flags 7).
    private void Row(int name, int state, int type, bool noDeadline = true)
    {
        Fetched(QuestFocus.RowNameFlags, name);
        Fetched(QuestFocus.StateFlags, state);
        Fetched(QuestFocus.RowNameFlags, type);
        if (noDeadline)
        {
            Fetched(QuestFocus.StateFlags, NoDeadline);
        }
    }

    private void OpenedList()
    {
        Row(NameFirst, Accepted, TypeSerial);
        Row(NameFirst + 1, Completed, KindSerial);
        Row(NameFirst + 2, Accepted, TypeSerial);
        Row(NameFirst + 3, Accepted, KindSerial, noDeadline: false);
        Fetched(8, SystemFirst + 4);
        Cursor(ListClass, 0, count: 4);
    }

    private static ScreenEvent Focus(int index) =>
        new(ScreenChange.FocusMoved, QuestFocus.List, QuestFocus.List.ScreenClass, index, 4);

    [Fact]
    public void ARowSaysItsStateAndNoDeadlineBetweenItsNameAndPosition()
    {
        OpenedList();
        Cursor(ListClass, 1, count: 4, Move);
        Cursor(ListClass, 1, count: 4);
        Cursor(ListClass, 2, count: 4, Move);
        Cursor(ListClass, 2, count: 4);
        Cursor(ListClass, 3, count: 4, Move);
        Cursor(ListClass, 3, count: 4);

        Assert.Equal(
            [
                "Lost Cat, Accepted, No Deadline, 1 of 4", "Old Ruins, Completed, No Deadline, 2 of 4",
                "Wolf Hunt, Accepted, No Deadline, 3 of 4", "Sky Fort, Accepted, 4 of 4",
            ],
            Said());
    }

    [Fact]
    public void OffTheRowSaysItsNameAndPositionOnly()
    {
        rowState = false;
        OpenedList();

        Assert.Equal(["Lost Cat, 1 of 4"], Said());
    }

    [Fact]
    public void AViewWithARowMissingItsStateSaysNamesAlone()
    {
        Row(NameFirst, Accepted, TypeSerial);
        Fetched(QuestFocus.RowNameFlags, NameFirst + 1, TypeSerial);
        Row(NameFirst + 2, Accepted, TypeSerial);
        Row(NameFirst + 3, Accepted, KindSerial);
        Cursor(ListClass, 0, count: 4);

        Assert.Equal(["Lost Cat, 1 of 4"], Said());
    }

    [Fact]
    public void AViewWhoseRowCountDiffersSaysNamesAlone()
    {
        Row(NameFirst, Accepted, TypeSerial);
        Row(NameFirst + 1, Accepted, TypeSerial);
        Cursor(ListClass, 0, count: 4);

        Assert.Equal(["Lost Cat, 1 of 4"], Said());
    }

    [Fact]
    public void ARowWithTwoStatesSaysNamesAlone()
    {
        Row(NameFirst, Accepted, TypeSerial);
        Fetched(QuestFocus.StateFlags, Completed);
        Row(NameFirst + 1, Accepted, TypeSerial);
        Cursor(ListClass, 0, count: 2);

        Assert.Equal(["Lost Cat, 1 of 2"], Said());
    }

    [Fact]
    public void AFetchAfterAnotherScreensInputIsNoRowsState()
    {
        Row(NameFirst, Accepted, TypeSerial);
        Cursor(MainMenuClass, 2, count: 9);
        Fetched(QuestFocus.StateFlags, Completed);
        Fetched(QuestFocus.RowNameFlags, TypeSerial);
        Cursor(ListClass, 0, count: 1);

        Assert.Equal("1 of 1", Said().Last());
    }

    [Fact]
    public void ADaysLeftLabelIsNoDeadline()
    {
        Row(NameFirst, Accepted, TypeSerial, noDeadline: false);
        Fetched(QuestFocus.StateFlags, DaysLeft);
        Cursor(ListClass, 0, count: 1);

        Assert.Equal(["Lost Cat, Accepted, 1 of 1"], Said());
    }

    [Fact]
    public void TheDetailsKeySaysTheFocusedRowsType()
    {
        OpenedList();

        Assert.Equal("Hunt", details.Details(Focus(0)));
        Assert.Equal("Operation", details.Details(Focus(1)));
    }

    [Fact]
    public void TheDetailsKeyIsSilentOffOrWhenTheViewDidNotFit()
    {
        OpenedList();
        rowState = false;

        Assert.Null(details.Details(Focus(0)));
    }

    [Fact]
    public void ANewVisitWithNoFetchedViewTellsNoStatesFromTheLastOne()
    {
        OpenedList();
        Cursor(ListClass, 0, count: 4, manager: 0xc0);

        Assert.Null(details.Details(Focus(0)));
    }

    // #2246: the details key says where the focused quest's giver is, by the number its name label gives.
    [Fact]
    public void TheDetailsKeySaysWhereTheGiverIsAfterTheType()
    {
        givers[1] = "Giver in Town now.";
        whereOn = true;
        OpenedList();

        Assert.Equal("Operation. Giver in Town now.", details.Details(Focus(1)));
        Assert.Equal("Hunt", details.Details(Focus(0)));

        rowState = false;

        Assert.Equal("Giver in Town now.", details.Details(Focus(1)));
    }

    [Fact]
    public void TheDetailsKeySaysNothingOfTheGiverWhileWhereIsOff()
    {
        givers[1] = "Giver in Town now.";
        OpenedList();

        Assert.Equal("Operation", details.Details(Focus(1)));
    }

    [Theory]
    [InlineData("QuestName_097", 97)]
    [InlineData("QuestName_000", 0)]
    [InlineData("QuestName_None", null)]
    [InlineData("QuestInfo_097_000", null)]
    [InlineData(null, null)]
    public void AQuestNameLabelGivesItsQuestNumber(string? label, int? quest) =>
        Assert.Equal(quest, QuestFocus.QuestNumber(label));

    private sealed class KnownGivers(Dictionary<int, string> lines) : IPeopleWhereNow
    {
        public string? Follower(int follower) => null;

        public string? QuestGiver(int quest) => lines.TryGetValue(quest, out var line) ? line : null;

        public void Warm()
        {
        }
    }
}
