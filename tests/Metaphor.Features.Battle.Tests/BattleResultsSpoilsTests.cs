using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle.Tests;

/// <summary>#166: the results screen's items said after its numbers, named by the item names the screen's fill fetches
/// by serial (docs/findings/battle-results-screen-spoils-static.md). Made-up items and texts; the numbers are the
/// 2026-12-01d screen's.</summary>
[Trait("Category", "Unit")]
public sealed class BattleResultsSpoilsTests
{
    private const int First = 5000;
    private const string Numbers = "Gained 1067 experience, 467 archetype experience, 1559 MAG, and 444 money";

    private static readonly BattleResultNumbers Shown = new(1067, 467, 444, 1559);
    private static readonly BattleSpoil[] Two = [new(0x4003, 1), new(0x6010, 2)];

    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly FakePurse purse = new() { MoneyNow = 1000, MagNow = 50 };
    private readonly MessageSerials serials = new([new SerialRange(MessageSerials.ItemNames, First, 2)]);
    // The item tables' names by ID; empty, as while they load, unless a test fills it.
    private readonly Dictionary<int, string> tables = [];
    private readonly SpoilNames names;
    private readonly BattleRewards rewards;

    public BattleResultsSpoilsTests()
    {
        serials.Observe(new MessageFileCompiled("EN/" + MessageSerials.ItemNames, 1,
            "//--------\n@ItemName_01\n{\nHerb\n}\n\n//--------\n@ItemName_02\n{\nCopper Ore\n}"));
        names = new SpoilNames(serials, new TextCleaner(TextCleanerRules.None), Now, tables.GetValueOrDefault);
        rewards = new BattleRewards(purse, announcer, time)
        {
            ScreenOn = () => true,
            ExpOn = () => true,
            Spoils = names,
        };
    }

    private long Now() => time.GetUtcNow().ToUnixTimeMilliseconds();

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Won()
    {
        rewards.Played(new LayoutAnimation(BattleStartLine.Layout, 906));
        rewards.Played(new LayoutAnimation(BattleEndLine.Layout, BattleEndLine.VictoryAnimation));
    }

    private void Wait(long milliseconds)
    {
        for (var waited = 0L; waited < milliseconds; waited += 50)
        {
            time.Advance(50);
            rewards.Keys([]);
        }
    }

    // The hook hears the record before the fill runs; the fill then fetches each row's name.
    private void Opened(IReadOnlyList<BattleSpoil> spoils, params int[] fetched)
    {
        rewards.Opened(Shown, spoils);
        foreach (var serial in fetched)
        {
            names.Observe(new SerialResolved(serial, 0x85));
        }
    }

    [Fact]
    public void TheItemsAreSaidAfterTheNumbersByTheNamesTheFillFetched()
    {
        Won();
        Wait(BattleRewards.ResultsDelayMilliseconds + 100);
        Opened(Two, First, First + 1, First + 1);
        Wait(SpoilNames.WatchMilliseconds + 100);

        Assert.Equal([Numbers + ". Spoils: Herb, 2 Copper Ore"], Said());
        Assert.Equal(Numbers + ". Spoils: Herb, 2 Copper Ore", rewards.OnScreen);
    }

    // The tables name an item by its ID, whatever the fill fetched; one they don't name takes the heard names' rule.
    [Fact]
    public void TheItemTablesNameAnItemByItsId()
    {
        tables[0x6010] = "Iron Ore";
        Won();
        Opened(Two, First);
        Wait(BattleRewards.ResultsDelayMilliseconds + 100);

        Assert.Equal([Numbers + ". Spoils: unnamed item, 2 Iron Ore"], Said());
    }

    [Fact]
    public void ItemsWhoseNamesDontMatchOneForOneAreSaidUnnamed()
    {
        Won();
        Opened(Two, First);
        Wait(BattleRewards.ResultsDelayMilliseconds + 100);

        Assert.Equal([Numbers + ". Spoils: unnamed item, 2 unnamed item"], Said());
    }

    [Fact]
    public void ANameFetchedAfterTheWatchIsNotTaken()
    {
        Won();
        rewards.Opened(Shown, [new BattleSpoil(0x4003, 1)]);
        time.Advance(SpoilNames.WatchMilliseconds + 1);
        names.Observe(new SerialResolved(First, 0x85));
        Wait(BattleRewards.ResultsDelayMilliseconds + 100);

        Assert.Equal([Numbers + ". Spoils: unnamed item"], Said());
    }

    [Fact]
    public void AScreenWithItemsAndNoNumbersSaysTheItems()
    {
        Won();
        rewards.Opened(new BattleResultNumbers(0, 0, 0, 0), [new BattleSpoil(0x4003, 1)]);
        names.Observe(new SerialResolved(First, 0x85));
        Wait(BattleRewards.ResultsDelayMilliseconds + 100);

        Assert.Equal(["Spoils: Herb"], Said());
    }

    // A screen set up before "Victory" plays keeps its items until the line is said after it.
    [Fact]
    public void AScreenBeforeVictoryKeepsItsItems()
    {
        rewards.Played(new LayoutAnimation(BattleStartLine.Layout, 906));
        Opened(Two, First, First + 1);
        Wait(500);
        Assert.Empty(Said());
        rewards.Played(new LayoutAnimation(BattleEndLine.Layout, BattleEndLine.VictoryAnimation));
        Wait(BattleRewards.ResultsDelayMilliseconds + 100);

        Assert.Equal([Numbers + ". Spoils: Herb, 2 Copper Ore"], Said());
    }

    [Fact]
    public void AScreenWithNoItemsSaysTheNumbersAlone()
    {
        Won();
        Opened([]);
        Wait(BattleRewards.ResultsDelayMilliseconds + 100);

        Assert.Equal([Numbers], Said());
    }

    // The fill runs in the hook's call, so the line waits for its names even when "Victory" is long past.
    [Fact]
    public void ALateScreenWaitsForItsNames()
    {
        Won();
        Wait(BattleRewards.ResultsDelayMilliseconds + 1_000);
        rewards.Opened(Shown, [new BattleSpoil(0x4003, 1)]);
        rewards.Keys([]);
        Assert.Empty(Said());
        names.Observe(new SerialResolved(First, 0x85));
        Wait(SpoilNames.WatchMilliseconds + 50);

        Assert.Equal([Numbers + ". Spoils: Herb"], Said());
    }

    private sealed class FakePurse : IBattlePurse
    {
        public int? MoneyNow { get; set; }

        public int? MagNow { get; set; }

        public int? Money() => MoneyNow;

        public int? Mag() => MagNow;
    }
}
