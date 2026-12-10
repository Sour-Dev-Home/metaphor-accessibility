using System.Buffers.Binary;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The bounty counter: "Bounty counter" on opening, each row by the quest name its view fetched, its reward from
/// the quest table by the name's quest number, then its position (docs/findings/bounty-counter-rows-and-tables-static.md).
/// Hook events in, announcements out; made-up file text, serials and rewards only.</summary>
[Trait("Category", "Unit")]
public sealed class BountyCounterFocusTests
{
    private const string MainMenuClass = "RootMenuChoice@ope@ui@app";
    private const int Settle = 0x1;
    private const int Move = 0x14;
    private const int NameFirst = 500;
    private const int AnyFlags = 9;

    // QuestName_None, then quests 0 to 2.
    private static readonly string[] Labels = ["QuestName_None", "QuestName_000", "QuestName_001", "QuestName_002"];
    private static readonly string[] Names = ["None", "Lost Cat", "Old Ruins", "Wolf Hunt"];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors;
    private QuestRewardTable? rewards = QuestRewardTable.Parse(Rewards(0, 0, 10000));
    private bool on = true;
    private long now = 50_000;

    public BountyCounterFocusTests()
    {
        cursors = new CursorEvents(() => now);
        var serials = new MessageSerials([new SerialRange(MessageSerials.QuestNames, NameFirst, Names.Length)]);
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        var focus = new BountyCounterFocus(serials, announcer, new TextCleaner(TextCleanerRules.None), () => on)
        {
            Rewards = () => rewards,
        };
        // The focus hears each cursor input before the screens turn it into a screen event, as the wiring has it.
        cursors.Observe(focus);
        cursors.Observe(screens);
        screens.Observe(focus);
        screens.Observe(new UnknownScreenFocus(announcer));
        messages.ObserveFiles(serials);
        messages.ObserveSerials(focus);
        messages.Compiled(new MessageFileCompiled("EN/message/quest/Quest_1.msg", 33,
            string.Join("\n\n", Labels.Select((label, at) => $"//--------\n@{label}\n{{\n{Names[at]}\n<WAIT>\n}}"))));
    }

    // QuestID.bin's layout with quest n paying rewards[n].
    private static byte[] Rewards(params uint[] rewards)
    {
        var bytes = new byte[QuestRewardTable.Start + (rewards.Length * QuestRewardTable.RecordSize)];
        "QUEST"u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), (uint)rewards.Length);
        for (var quest = 0; quest < rewards.Length; quest++)
        {
            var at = QuestRewardTable.Start + (quest * QuestRewardTable.RecordSize);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at + QuestRewardTable.NumberOffset), (ushort)quest);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at + QuestRewardTable.RewardOffset), rewards[quest]);
        }
        return bytes;
    }

    // The serial of quest n's name.
    private static int Quest(int number) => NameFirst + 1 + number;

    private void Fetched(params int[] fetched)
    {
        foreach (var serial in fetched)
        {
            messages.Resolved(new SerialResolved(serial, AnyFlags));
        }
    }

    private void Cursor(string screenClass, int index, int? count, int command = Settle, long manager = 0xb0)
    {
        cursors.Handled(new CursorInput(manager, ClassRva: 0x100, command, Result: 1, Top: index, Row: 0, Flags: 0x46,
            screenClass, count));
        now += 10;
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void OpeningSaysTheCounterThenTheRowsNameRewardAndPosition()
    {
        Fetched(Quest(2), Quest(0));
        Cursor(CursorScreens.BountyCounterClass, 0, count: 2);

        Assert.Equal(["Bounty counter, Wolf Hunt, reward 10000 money, 1 of 2"], Said());
    }

    [Fact]
    public void AMoveSaysTheNewRowWithoutTheHeading()
    {
        Fetched(Quest(2), Quest(0));
        Cursor(CursorScreens.BountyCounterClass, 0, count: 2);
        Cursor(CursorScreens.BountyCounterClass, 1, count: 2, Move);
        Fetched(Quest(2), Quest(0));
        Cursor(CursorScreens.BountyCounterClass, 1, count: 2);

        Assert.Equal("Lost Cat, 2 of 2", Said().Last());
    }

    [Fact]
    public void ARowWhoseQuestPaysNothingOrBeforeTheTableLoadsSaysTheNameAlone()
    {
        rewards = null;
        Fetched(Quest(2));
        Cursor(CursorScreens.BountyCounterClass, 0, count: 1);

        Assert.Equal(["Bounty counter, Wolf Hunt, 1 of 1"], Said());
    }

    [Fact]
    public void OffTheCounterSaysPositionsOnly()
    {
        on = false;
        Fetched(Quest(2), Quest(0));
        Cursor(CursorScreens.BountyCounterClass, 0, count: 2);

        Assert.Equal(["Bounty counter, 1 of 2"], Said());
    }

    [Fact]
    public void WithNoNameFetchedTheRowSaysItsPosition()
    {
        Cursor(CursorScreens.BountyCounterClass, 0, count: 2);

        Assert.Equal(["Bounty counter, 1 of 2"], Said());
    }

    [Fact]
    public void QuestNameNoneIsNoRow()
    {
        Fetched(NameFirst, Quest(1));
        Cursor(CursorScreens.BountyCounterClass, 0, count: 1);

        Assert.Equal(["Bounty counter, Old Ruins, 1 of 1"], Said());
    }

    [Fact]
    public void NamesFetchedForAnotherScreenAreNotTheCountersRows()
    {
        Fetched(Quest(2));
        Cursor(MainMenuClass, 0, count: 5);
        Cursor(CursorScreens.BountyCounterClass, 0, count: 2);

        Assert.Equal("Bounty counter, 1 of 2", Said().Last());
    }
}
