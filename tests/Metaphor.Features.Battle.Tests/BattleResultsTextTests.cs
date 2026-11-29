using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The results screen's text (#921), as the 2026-11-24 log ran: "Purification Result", <c>Shop_Other_15</c>
/// and <c>System_QUEST_GET</c> fetched about a second before "Victory", fetched again later. Made-up texts.</summary>
[Trait("Category", "Unit")]
public sealed class BattleResultsTextTests
{
    private const int First = 1142;
    private static readonly (string Label, string Text)[] Messages =
    [
        ("Shop_Other_12", "Not results text"),
        ("Shop_Other_13", "Purification Result"),
        ("Shop_Other_15", "Second results line"),
        ("System_QUEST_GET", "You have reportable quests"),
    ];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageSerials serials = new([new SerialRange("message/system/System_Message.msg", First, 4)]);
    private readonly BattleResultsText results;
    private long now = 10_000;

    public BattleResultsTextTests()
    {
        serials.Observe(new MessageFileCompiled("EN/message/system/System_Message.msg", 1, string.Join("\n\n",
            Messages.Select(message => $"//--------\n@{message.Label}\n{{\n{message.Text}\n<WAIT>\n}}"))));
        results = new BattleResultsText(serials, new TextCleaner(TextCleanerRules.None), announcer, () => now);
    }

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Fetched(string label) =>
        results.Observe(new SerialResolved(First + Array.FindIndex(Messages, message => message.Label == label), 6));

    private void Start() => results.Played(new LayoutAnimation(BattleStartLine.Layout, 906));

    private void Ended(int animation) => results.Played(new LayoutAnimation(BattleEndLine.Layout, animation));

    [Fact]
    public void TheResultsTextFetchedBeforeVictoryIsSaidOnceInOrderAsVictoryPlays()
    {
        Start();
        Fetched("Shop_Other_13");
        Fetched("Shop_Other_12");
        Fetched("Shop_Other_15");
        Fetched("Shop_Other_13");
        now += 900;
        Fetched("System_QUEST_GET");

        Assert.Empty(Said());
        now += 100;
        Ended(BattleEndLine.VictoryAnimation);

        Assert.Equal(["Purification Result", "Second results line", "You have reportable quests"], Said());
        Assert.All(announcer.Said, said => Assert.False(said.Interrupt));
    }

    [Fact]
    public void ResultsTextFetchedAfterVictoryIsSaidAsItComesAndNeverTwice()
    {
        Start();
        Fetched("Shop_Other_13");
        Ended(BattleEndLine.VictoryAnimation);
        now += 2_000;
        Fetched("System_QUEST_GET");
        Fetched("Shop_Other_13");
        Fetched("System_QUEST_GET");

        Assert.Equal(["Purification Result", "You have reportable quests"], Said());
    }

    [Fact]
    public void NothingIsSaidOutsideABattleOrAfterItsWatch()
    {
        Fetched("Shop_Other_13");
        Ended(BattleEndLine.VictoryAnimation);
        Assert.False(results.Listening);

        Start();
        Assert.True(results.Listening);
        Ended(BattleEndLine.VictoryAnimation);
        now += BattleResultsText.WaitMilliseconds + 1;
        Fetched("Shop_Other_15");

        Assert.Empty(Said());
        Assert.False(results.Listening);
    }

    [Theory]
    [InlineData(BattleEndLine.EscapedAnimation)]
    [InlineData(BattleEndLine.DefeatedAnimation)]
    public void ABattleNotWonSaysNoResultsText(int animation)
    {
        Start();
        Fetched("Shop_Other_13");
        Ended(animation);
        Fetched("Shop_Other_15");
        Ended(BattleEndLine.VictoryAnimation);

        Assert.Empty(Said());
    }

    [Fact]
    public void EachBattleSaysItsOwnResultsText()
    {
        Start();
        Fetched("Shop_Other_13");
        Ended(BattleEndLine.VictoryAnimation);
        Start();
        Fetched("Shop_Other_13");
        Ended(BattleEndLine.VictoryAnimation);

        Assert.Equal(["Purification Result", "Purification Result"], Said());
    }

    [Fact]
    public void OffItNeitherListensNorSays()
    {
        var off = new BattleResultsText(serials, new TextCleaner(TextCleanerRules.None), announcer, () => now)
        {
            On = () => false,
        };
        off.Played(new LayoutAnimation(BattleStartLine.Layout, 906));
        off.Observe(new SerialResolved(First + 1, 6));
        off.Played(new LayoutAnimation(BattleEndLine.Layout, BattleEndLine.VictoryAnimation));

        Assert.False(off.Listening);
        Assert.Empty(Said());
    }
}
