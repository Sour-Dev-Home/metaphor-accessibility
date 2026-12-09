using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The quest start screen (#1766): the batch of fetches it opens with, as the 2026-12-08 log shows it
/// (docs/findings/quest-start-screen-fetches-logged.md), says the kind, name, description and deadline once; the quest
/// list's and an opened quest's fetches say nothing; the repeat binding says it again. Made-up text and serials only.
/// </summary>
[Trait("Category", "Unit")]
public sealed class QuestStartScreenTests
{
    private const int SystemFirst = 1000;
    private const int SystemCount = 500;
    private const int NameFirst = 2000;
    private const int TextFirst = 2100;
    private const int Kind = SystemFirst + 12;
    private const int Button = SystemFirst + 20;
    private const int Accept = SystemFirst + 3;
    private const int ListLabel = SystemFirst + 7;
    // System_QUEST_18: serial 1613, System_Message.msg's first 1142 (the finding's table).
    private const int Deadline = SystemFirst + 1613 - 1142;

    private static readonly string[] Names = ["Lost Cat", "Old Ruins"];
    private static readonly string[] Texts = ["Find the cat", "Search the ruins."];

    private readonly RecordingAnnouncer announcer = new();
    private readonly FocusedRowMemory row = new();
    private readonly MessageEvents messages = new();
    private bool on = true;
    private long now = 90_000;

    public QuestStartScreenTests()
    {
        var serials = new MessageSerials([
            new SerialRange("message/system/System_Message.msg", SystemFirst, SystemCount),
            new SerialRange(MessageSerials.QuestNames, NameFirst, Names.Length),
            new SerialRange(MessageSerials.QuestTexts, TextFirst, Texts.Length),
        ]);
        // Through the menus' speech tap, as MenusModule wires it, so the repeat binding can say it again.
        var screen = new QuestStartScreen(
            serials, row.Tap(announcer), new TextCleaner(TextCleanerRules.None), () => now, () => on);
        messages.ObserveFiles(serials);
        messages.ObserveSerials(screen);
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 20,
            string.Join("\n\n", Enumerable.Range(0, SystemCount).Select(at => Entry($"System_{at:000}", SystemText(at))))));
        messages.Compiled(new MessageFileCompiled("EN/message/quest/Quest_1.msg", 33,
            string.Join("\n\n", Names.Select((text, at) => Entry($"QuestName_{at:000}", text)))));
        messages.Compiled(new MessageFileCompiled("EN/message/quest/Quest_2.msg", 34,
            string.Join("\n\n", Texts.Select((text, at) => Entry($"QuestInfo_{at:000}_000", text)))));
    }

    private static string SystemText(int at) => (SystemFirst + at) switch
    {
        Kind => "Mission",
        Deadline => "No set end",
        _ => $"Label {at}",
    };

    private static string Entry(string label, string text) => $"//--------\n@{label}\n{{\n{text}\n<WAIT>\n}}";

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    private void Fetched(int flags, params int[] fetched)
    {
        foreach (var serial in fetched)
        {
            messages.Resolved(new SerialResolved(serial, flags));
        }
    }

    // The start screen's batch in the 2026-12-08 log's order: the list's labels and the accept label, 85 ms later the
    // deadline, the name, the description, the kind and the button.
    private void StartScreen(bool deadline = true)
    {
        Fetched(6, ListLabel);
        Fetched(9, Accept);
        now += 85;
        if (deadline)
        {
            Fetched(QuestStartScreen.DeadlineFlags, Deadline);
        }
        Fetched(QuestStartScreen.NameFlags, NameFirst + 1);
        Fetched(QuestStartScreen.DescriptionFlags, TextFirst);
        now += 1;
        Fetched(QuestStartScreen.KindFlags, Kind);
        Fetched(9, Button);
    }

    [Fact]
    public void TheScreenOpeningSaysKindNameDescriptionAndDeadlineOnce()
    {
        StartScreen();

        Assert.Equal(["Mission. Old Ruins. Find the cat. No set end."], Said());
    }

    [Fact]
    public void NoDeadlineFetchedLeavesItOut()
    {
        StartScreen(deadline: false);

        Assert.Equal(["Mission. Old Ruins. Find the cat."], Said());
    }

    [Fact]
    public void TheRepeatBindingSaysItAgain()
    {
        StartScreen();

        Assert.Equal("Mission. Old Ruins. Find the cat. No set end.", row.Said);
    }

    [Fact]
    public void AnOpenedQuestsFetchesSayNothing()
    {
        // The quest detail screen: name with flags 10, description with flags 7, then the kind with flags 8.
        Fetched(QuestStartScreen.NameFlags, NameFirst);
        Fetched(7, TextFirst + 1);
        Fetched(QuestStartScreen.KindFlags, Kind);

        Assert.Empty(Said());
    }

    [Fact]
    public void TheQuestListsFetchesSayNothing()
    {
        // The list: each row's name and kind with flags 9, a deadline label among them.
        Fetched(9, NameFirst, Kind, Deadline, NameFirst + 1);
        Fetched(QuestStartScreen.KindFlags, Kind);

        Assert.Empty(Said());
    }

    [Fact]
    public void AKindLongAfterTheDescriptionSaysNothing()
    {
        Fetched(QuestStartScreen.NameFlags, NameFirst);
        Fetched(QuestStartScreen.DescriptionFlags, TextFirst);
        now += QuestStartScreen.BatchMilliseconds + 1;
        Fetched(QuestStartScreen.KindFlags, Kind);

        Assert.Empty(Said());
    }

    [Fact]
    public void ANameFromAnEarlierScreenIsNotSaid()
    {
        Fetched(QuestStartScreen.NameFlags, NameFirst);
        now += QuestStartScreen.BatchMilliseconds + 1;
        Fetched(QuestStartScreen.DescriptionFlags, TextFirst);
        Fetched(QuestStartScreen.KindFlags, Kind);

        Assert.Equal(["Mission. Find the cat."], Said());
    }

    [Fact]
    public void OffSaysNothing()
    {
        on = false;

        StartScreen();

        Assert.Empty(Said());
    }

    [Fact]
    public void OneScreenIsSaidOnceThoughTheKindIsFetchedAgain()
    {
        StartScreen();
        Fetched(QuestStartScreen.KindFlags, Kind);

        Assert.Single(Said());
    }
}
