using Metaphor.Core.Battle;

namespace Metaphor.Core.Tests;

/// <summary>The battle package's enemy list (#750): walked from its head through each node's action and unit to the
/// unit record, and handed on only when the package, the count or a gap in the frames says it may have changed.
/// Made-up addresses in a fake memory.</summary>
[Trait("Category", "Unit")]
public sealed class BattleEnemyListTests
{
    private const long Package = 0x1000;

    private readonly Dictionary<long, long> pointers = [];
    private readonly Dictionary<long, int> ints = [];
    private readonly List<(long Package, IReadOnlyList<long> Records)> seen = [];
    private readonly Dictionary<long, float> floats = [];
    private readonly List<IReadOnlyList<int>?> placed = [];
    private long now;

    private long? Pointer(long address) => pointers.TryGetValue(address, out var value) ? value : null;

    private int? Int32(long address) => ints.TryGetValue(address, out var value) ? value : null;

    // Builds the list at the package: node n at 0x2000 + n×0x100, its action, unit and record after it.
    private void List(long package, params long[] records)
    {
        pointers[package + BattleEnemyList.HeadAt] = records.Length == 0 ? 0 : package + 0x2000;
        for (var i = 0; i < records.Length; i++)
        {
            var node = package + 0x2000 + i * 0x100;
            pointers[node] = i + 1 < records.Length ? node + 0x100 : 0;
            pointers[node + 0x28] = node + 0x40;
            pointers[node + 0x40 + 0x30] = node + 0x80;
            pointers[node + 0x80 + 0x8] = records[i];
        }
        ints[package + BattleEnemyList.CountAt] = records.Length;
    }

    private BattleEnemyWatch Watch() => new(
        new Recorder(seen), () => now, address => Pointer(address), address => Int32(address));

    [Fact]
    public void WalksTheListInOrderToEachUnitRecord()
    {
        List(Package, 0xA0, 0xB0, 0xC0);

        Assert.Equal([0xA0L, 0xB0, 0xC0], BattleEnemyList.Records(Package, Pointer));
    }

    [Fact]
    public void ABrokenLinkEndsTheWalkWithNoList()
    {
        List(Package, 0xA0, 0xB0);
        pointers.Remove(Package + 0x2100 + 0x28);

        Assert.Null(BattleEnemyList.Records(Package, Pointer));
    }

    [Fact]
    public void ALoopingListStopsAtTheMostEnemies()
    {
        List(Package, 0xA0);
        pointers[Package + 0x2000] = Package + 0x2000;

        Assert.Equal(BattleEnemyList.MostEnemies, BattleEnemyList.Records(Package, Pointer)!.Count);
    }

    [Fact]
    public void HandsTheListOnOnceAPackageAppearsThenOnlyWhenTheCountChanges()
    {
        var watch = Watch();
        List(Package, 0xA0, 0xB0);

        watch.Frame(Package);
        now += 16;
        watch.Frame(Package);
        List(Package, 0xB0);
        now += 16;
        watch.Frame(Package);

        Assert.Equal([[0xA0L, 0xB0], [0xB0L]], seen.Select(list => list.Records));
    }

    [Fact]
    public void ANewPackageOrAGapInTheFramesHandsItOnAgain()
    {
        var watch = Watch();
        List(Package, 0xA0);
        List(0x9000, 0xD0);

        watch.Frame(Package);
        now += 16;
        watch.Frame(0x9000);
        now += BattleEnemyWatch.GapMilliseconds + 1;
        watch.Frame(0x9000);

        Assert.Equal([Package, 0x9000L, 0x9000], seen.Select(list => list.Package));
    }

    [Fact]
    public void AnUnreadableCountHandsNothingOn()
    {
        var watch = Watch();

        watch.Frame(Package);

        Assert.Empty(seen);
    }

    // #1447: each node's unit is at node + 0x80, so its world X is at node + 0x80 + 0x90.
    private void Xs(long package, params float?[] xs)
    {
        for (var i = 0; i < xs.Length; i++)
        {
            var unit = package + 0x2000 + i * 0x100 + 0x80;
            if (xs[i] is { } x)
            {
                floats[unit + BattleEnemyList.ScreenXAt] = x;
            }
            else
            {
                floats.Remove(unit + BattleEnemyList.ScreenXAt);
            }
        }
    }

    private BattleEnemyWatch PlacedWatch() => new(
        new Recorder(seen, placed), () => now, address => Pointer(address), address => Int32(address),
        address => floats.TryGetValue(address, out var value) ? value : null);

    [Theory]
    [InlineData(new[] { 5f, -5f }, new[] { 1, 0 })]
    [InlineData(new[] { 1f, -169f, 171.4f }, new[] { 1, 0, 2 })]
    [InlineData(new[] { 30f, -90f, 90f, -30f }, new[] { 2, 0, 3, 1 })]
    [InlineData(new[] { 0f, -200f, 200f, -100f, 100f }, new[] { 2, 0, 4, 1, 3 })]
    public void PlacesRunFromTheSmallestXOnTheLeft(float[] xs, int[] places)
    {
        Assert.Equal(places, BattleEnemyList.ScreenPlaces([.. xs.Select(x => (float?)x)]));
    }

    [Fact]
    public void EqualXsKeepTheListOrder()
    {
        Assert.Equal([2, 0, 1], BattleEnemyList.ScreenPlaces([50f, -10f, -10f]));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void ANonFiniteXLeavesNoPlaces(float bad)
    {
        Assert.Null(BattleEnemyList.ScreenPlaces([0f, bad, 10f]));
    }

    [Fact]
    public void AnUnreadXOrEveryXEqualLeavesNoPlaces()
    {
        Assert.Null(BattleEnemyList.ScreenPlaces([0f, null, 10f]));
        Assert.Null(BattleEnemyList.ScreenPlaces([0f, 0f, 0f]));
        Assert.Equal([0], BattleEnemyList.ScreenPlaces([0f]));
    }

    [Fact]
    public void TheWatchHandsOnEachEnemysPlaceFromItsUnitsX()
    {
        List(Package, 0xA0, 0xB0, 0xC0);
        Xs(Package, 1f, -169f, 171.4f);

        PlacedWatch().Frame(Package);

        Assert.Equal([[1, 0, 2]], placed);
    }

    [Fact]
    public void UnreadXsHandTheListOnWithoutPlacesThenOnceMoreWhenTheyCanBeRead()
    {
        var watch = PlacedWatch();
        List(Package, 0xA0, 0xB0);
        Xs(Package, 0f, 0f);

        watch.Frame(Package);
        now += 16;
        watch.Frame(Package);
        Xs(Package, 20f, -20f);
        now += 16;
        watch.Frame(Package);
        now += 16;
        watch.Frame(Package);

        Assert.Equal([null, [1, 0]], placed);
    }

    [Fact]
    public void XsNeverReadStopBeingTriedAfterTheMostTries()
    {
        var watch = PlacedWatch();
        List(Package, 0xA0, 0xB0);

        for (var frame = 0; frame <= BattleEnemyWatch.MostPlaceTries + 1; frame++)
        {
            watch.Frame(Package);
            now += 16;
        }
        Xs(Package, 20f, -20f);
        watch.Frame(Package);

        Assert.Equal([null], placed);
    }

    [Fact]
    public void AListThatTurnsUnreadableIsNotWalkedForEver()
    {
        var watch = PlacedWatch();
        List(Package, 0xA0, 0xB0);
        watch.Frame(Package);
        var link = pointers[Package + 0x2100 + 0x28];
        pointers.Remove(Package + 0x2100 + 0x28);

        for (var frame = 0; frame < BattleEnemyWatch.MostPlaceTries; frame++)
        {
            now += 16;
            watch.Frame(Package);
        }
        pointers[Package + 0x2100 + 0x28] = link;
        Xs(Package, 20f, -20f);
        now += 16;
        watch.Frame(Package);

        Assert.Equal([null], placed);
    }

    [Fact]
    public void TheLatestRecordsPassThePlacesOn()
    {
        var latest = new LatestEnemyRecords(new Recorder(seen, placed));

        latest.Enemies(Package, [0xA0L, 0xB0], [1, 0]);

        Assert.Equal([[1, 0]], placed);
        Assert.Equal([0xA0L, 0xB0], latest.Records);
    }

    private sealed class Recorder(List<(long, IReadOnlyList<long>)> seen, List<IReadOnlyList<int>?>? placed = null)
        : IBattleEnemyObserver
    {
        public void Enemies(long package, IReadOnlyList<long> records) => seen.Add((package, records));

        public void Enemies(long package, IReadOnlyList<long> records, IReadOnlyList<int>? places)
        {
            placed?.Add(places);
            Enemies(package, records);
        }
    }
}
