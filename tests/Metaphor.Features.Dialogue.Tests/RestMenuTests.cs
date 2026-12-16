using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>The rest area's menu (#2041), a talk choice whose mask hides rows in some dungeons, wired as
/// <see cref="DialogueModule"/> wires it: what is said as it opens, and each row by its own line of the message, never
/// by its place on screen. Made-up messages; the labels and the row numbers are the game's
/// (docs/findings/rest-area-menu-is-a-masked-talk-choice-static.md).</summary>
[Trait("Category", "Unit")]
public sealed class RestMenuTests
{
    private const string Prompt = "MES_dng_global_safe_intro_000";
    private const string Rows = "MES_dng_global_safe_select_000";
    private const string Talk = "CommonTalkChoice@ope@ui@app";

    // The message lines the mine's menu shows: its script hides 3 and 4.
    private static readonly int[] Mine = [0, 1, 2, 5];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents events = new();
    private readonly MessageLibrary library = new();
    private readonly ChoiceFocus focus;

    public RestMenuTests()
    {
        var cleaner = new TextCleaner(TextCleanerRules.None);
        var dialogue = new DialogueAnnouncer(announcer, cleaner, new DialogueHistory(), new FakeClock());
        var choices = new DialogueChoices(library, dialogue);
        focus = new ChoiceFocus(library, announcer, cleaner, dialogue.Release) { RowHint = RestMenu.Hint };
        events.ObserveChoices(choices);
        events.ObserveChoices(new RestMenu(announcer));
        events.ObserveChoices(focus);
        events.ObserveSelects(choices);
    }

    private void Compile()
    {
        library.Compiled($"@{Prompt}\n{{\nWhat now?\n<WAIT>\n}}");
        library.Compiled($"@{Rows} SEL 0\n{{\nSave\nChat\nTree\nGate\nTravel\nGo on\n<WAIT>\n}}");
    }

    private void Opens(string prompt = Prompt)
    {
        events.ChoiceOpened(new ChoiceRequested(0, prompt, Rows));
        events.SelectOpened(new SelectRequested(0, prompt, Rows));
    }

    private void Cursor(int row, int? count, int? line) =>
        focus.Observe(new CursorInput(
            0xc0, ClassRva: 0x100, Command: 0x1, Result: 1, Top: 0, Row: row, Flags: 0x46, ScreenClass: Talk,
            Count: count, RowId: line));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void TheMinesMenuSaysItOpenedAndEachShownRowByItsOwnLine()
    {
        Compile();

        Opens();
        for (var row = 0; row < Mine.Length; row++)
        {
            Cursor(row, Mine.Length, Mine[row]);
        }

        Assert.Equal(
            [
                "What now?", "Rest menu", "Choice, 4 options", "Save, 1 of 4", "Chat, 2 of 4", "Tree, 3 of 4",
                "Go on, leaves the rest area, 4 of 4",
            ],
            Said());
    }

    [Fact]
    public void ADungeonThatHidesNoRowSaysAllSix()
    {
        Compile();

        Opens();
        for (var row = 0; row < 6; row++)
        {
            Cursor(row, 6, row);
        }

        Assert.Equal(
            ["Choice, 6 options", "Save, 1 of 6", "Chat, 2 of 6", "Tree, 3 of 6", "Gate, 4 of 6", "Travel, 5 of 6",
                "Go on, leaves the rest area, 6 of 6"],
            Said().Skip(2));
    }

    // The menu opens again after each row but the last, and says so again.
    [Fact]
    public void EachOpeningIsHeard()
    {
        Compile();

        Opens();
        Cursor(0, 4, 0);
        Opens();
        Cursor(0, 4, 0);

        Assert.Equal(2, Said().Count(line => line == "Rest menu"));
        Assert.Equal(2, Said().Count(line => line == "Save, 1 of 4"));
    }

    // A hidden row can't be named by its place: null is an unreadable line; 6 is past the message, 2 is above its own
    // place on screen, and 3 on the first row leaves too few lines for the rows after it.
    [Theory]
    [InlineData(3, null)]
    [InlineData(3, 6)]
    [InlineData(3, 2)]
    [InlineData(0, 3)]
    public void ARowWhoseLineDoesNotFitSaysItsPositionAlone(int row, int? line)
    {
        Compile();
        Opens();

        Cursor(row, 4, line);

        Assert.Equal($"{row + 1} of 4", Said().Last());
    }

    [Fact]
    public void WithItsMessagesUnknownTheMenuStillSaysItOpenedAndEachPosition()
    {
        Opens();
        Cursor(0, 4, 0);
        Cursor(3, 4, 5);

        Assert.Equal(["Rest menu", "Choice", "1 of 4", "leaves the rest area, 4 of 4"], Said());
    }

    [Fact]
    public void WithNeitherMessagesNorACountEachRowStillSaysItsNumber()
    {
        Opens();
        Cursor(0, null, null);
        Cursor(1, null, null);

        Assert.Equal(["Rest menu", "Choice", "1", "2"], Said());
    }

    // The count and the line are separate reads: without the count a row never goes by its place.
    [Theory]
    [InlineData(5, "Go on, leaves the rest area, 4")]
    [InlineData(6, "4")]
    [InlineData(null, "4")]
    public void WithOnlyTheCountUnreadARowIsNamedByItsLineOrSaysItsNumber(int? line, string said)
    {
        Compile();
        Opens();

        Cursor(3, null, line);

        Assert.Equal(said, Said().Last());
    }

    // With the choice count off every option is read out, but which ones a masked choice hides isn't known there.
    [Fact]
    public void WithTheChoiceCountOffAMaskedChoiceStillSaysItsCountNotItsHiddenRows()
    {
        var dialogue = new DialogueAnnouncer(
            announcer, new TextCleaner(TextCleanerRules.None), new DialogueHistory(), new FakeClock(),
            choiceCountOn: () => false);

        dialogue.Offer("A\nB\nC", shown: 2);
        dialogue.Offer("A\nB\nC", shown: 3);

        Assert.Equal(["Choice, 2 options", "Choose: A; B; C"], Said());
    }

    [Fact]
    public void WithTheDialogueOffTheMenuIsNotNamed()
    {
        new RestMenu(announcer, () => false).Observe(new ChoiceRequested(0, Prompt, Rows));

        Assert.Empty(announcer.Said);
    }

    // Any masked choice names its rows so; only the rest area's is headed and hinted.
    [Fact]
    public void AnotherMaskedChoiceNamesItsRowsButSaysNothingOfTheRestArea()
    {
        Compile();
        Opens("MES_other");

        Cursor(0, 4, 0);
        Cursor(3, 4, 5);

        Assert.Equal(["Choice, 4 options", "Save, 1 of 4", "Go on, 4 of 4"], Said());
    }
}
