namespace Metaphor.Features.Field.Tests;

/// <summary>The unit manager's lists a field read walks (#1179): <c>FieldMemory.Read</c> walks exactly the enemy, person,
/// chest and door lists and never the pickups or objects, which only <see cref="FieldUnitScan.ReadOptIn"/> reads (#1127); and
/// the pickups read reuses the manager its view was read with instead of reading it again.</summary>
[Trait("Category", "Unit")]
public sealed class FieldUnitScanTests
{
    private const long Manager = 0x1000;
    private static readonly FieldPose Player = new(1, 2, 3, 0);

    private readonly List<(long Manager, FieldKind Kind, int Begin, (float X, float Y, float Z) Player)> lists = [];
    private readonly List<double> reaches = [];
    private long? manager = Manager;
    private int managerReads;
    private readonly List<long> linkReads = [];
    private FieldUnit[] objectsRead = [new(FieldKind.Examinable, 0, 0, 0, Id: "object-1")];
    private HashSet<string> links = ["object-1"];

    [Fact]
    public void ReadWalksTheEnemyPersonChestAndDoorListsOnly()
    {
        Assert.NotNull(Scan().Read(_ => Player, View));

        Assert.Equal(
            [(FieldKind.Enemy, 0x18), (FieldKind.Person, 0x98), (FieldKind.Chest, 0x118), (FieldKind.Door, 0x158)],
            lists.Select(list => (list.Kind, list.Begin)));
        Assert.DoesNotContain(lists, list => list.Kind is FieldKind.Pickup or FieldKind.Examinable);
        Assert.All(lists, list => Assert.Equal((Manager, (1f, 2f, 3f)), (list.Manager, list.Player)));
    }

    [Fact]
    public void ReadReturnsTheListsUnitsAroundThePose()
    {
        var view = Scan().Read(_ => Player, View);

        Assert.Equal([FieldKind.Enemy, FieldKind.Person, FieldKind.Chest, FieldKind.Door], view!.Units.Select(u => u.Kind));
        Assert.Equal((1f, 3f), (view.X, view.Z));
    }

    // #2526: the area overview missed a door 126 steps away, since every read stopped at 60.
    [Fact]
    public void AWholeAreaReadHasNoDistanceLimitAndNeitherHaveItsPickups()
    {
        var scan = Scan();

        var near = scan.Read(_ => Player, View)!;
        scan.ReadOptIn(near, OptInLists.Pickups);
        Assert.Equal(5, reaches.Count);
        Assert.All(reaches, within => Assert.Equal(Nearby.MaxRadius, within));

        reaches.Clear();
        var area = scan.Read(_ => Player, View, wholeArea: true)!;
        scan.ReadOptIn(area with { Units = [] }, OptInLists.Pickups | OptInLists.Objects);
        Assert.True(area.WholeArea);
        Assert.False(near.WholeArea);
        Assert.Equal(6, reaches.Count);
        Assert.All(reaches, within => Assert.Equal(double.PositiveInfinity, within));
    }

    [Fact]
    public void ThePickupsReuseTheManagerTheirViewWasReadWith()
    {
        var scan = Scan();
        var view = scan.Read(_ => Player, View)!;

        var pickups = scan.ReadOptIn(view, OptInLists.Pickups);

        Assert.Equal(1, managerReads);
        Assert.Equal((Manager, FieldKind.Pickup, 0x1d8, (1f, 2f, 3f)), lists[^1]);
        Assert.Equal([FieldKind.Pickup], pickups.Select(u => u.Kind));
    }

    [Fact]
    public void ObjectsAreTheObjectListAtItsOffset()
    {
        var scan = Scan();
        var view = scan.Read(_ => Player, View)!;

        var objects = scan.ReadOptIn(view, OptInLists.Objects);

        Assert.Equal((Manager, FieldKind.Examinable, 0x198, (1f, 2f, 3f)), lists[^1]);
        Assert.Equal([FieldKind.Examinable], objects.Select(u => u.Kind));
    }

    [Fact]
    public void BothOptInListsShareOneManagerRead()
    {
        var scan = Scan();
        var view = scan.Read(_ => Player, View)!;

        var both = scan.ReadOptIn(view, OptInLists.Pickups | OptInLists.Objects);

        Assert.Equal(1, managerReads);
        Assert.Equal([FieldKind.Pickup, FieldKind.Examinable], both.Select(u => u.Kind));
    }

    [Fact]
    public void AnObjectNoPickupLinksToIsNeitherListedNorSounded()
    {
        // #1713: map 372's obj_013 and obj_015 (object-46/48 by-ear) have no pickup linked; object-7 has one.
        objectsRead = [new(FieldKind.Examinable, 0, 0, 100, Id: "object-46"), new(FieldKind.Examinable, 0, 0, 200, Id: "object-7")];
        links = ["object-7"];
        var scan = Scan();
        var view = scan.Read(_ => Player, View)!;

        var objects = scan.ReadOptIn(view, OptInLists.Objects);

        Assert.Equal(["object-7"], objects.Select(u => u.Id));
        Assert.Equal([Manager], linkReads);
        // The sonar sounds what the view holds: both objects before the cut, only the linked one after.
        static IEnumerable<string?> Sounded(IReadOnlyList<FieldUnit> units) =>
            Sonar.Select(new FieldView(0, 0, 0, 0, units), Nearby.Radius, perKind: 2, voices: 3).Select(u => u.Id);
        Assert.Equal(["object-46", "object-7"], Sounded(objectsRead));
        Assert.Equal(["object-7"], Sounded(objects));
    }

    [Fact]
    public void PickupsAloneReadNoLinks()
    {
        var scan = Scan();
        var view = scan.Read(_ => Player, View)!;

        scan.ReadOptIn(view, OptInLists.Pickups);

        Assert.Empty(linkReads);
    }

    [Fact]
    public void NoOptInListReadsNothing()
    {
        var scan = Scan();
        var view = scan.Read(_ => Player, View)!;
        var walked = lists.Count;

        Assert.Empty(scan.ReadOptIn(view, OptInLists.None));
        Assert.Equal((walked, 1), (lists.Count, managerReads));
    }

    [Fact]
    public void TheSharedManagerServesOnePickupsRead()
    {
        var scan = Scan();
        var view = scan.Read(_ => Player, View)!;

        scan.ReadOptIn(view, OptInLists.Pickups);
        scan.ReadOptIn(view, OptInLists.Pickups);

        Assert.Equal(2, managerReads);
    }

    [Fact]
    public void AViewTheScanDidntReturnReadsTheManagerAfresh()
    {
        var scan = Scan();
        scan.Read(_ => Player, View);

        scan.ReadOptIn(new FieldView(1, 2, 3, 0, []), OptInLists.Pickups);

        Assert.Equal(2, managerReads);
    }

    [Fact]
    public void NoManagerReadsNothing()
    {
        manager = null;
        var scan = Scan();

        Assert.Null(scan.Read(_ => Player, View));
        Assert.Empty(scan.ReadOptIn(new FieldView(1, 2, 3, 0, []), OptInLists.Pickups));
        Assert.Empty(lists);
    }

    [Fact]
    public void NoPoseReadsNoList()
    {
        Assert.Null(Scan().Read(_ => null, View));
        Assert.Empty(lists);
    }

    [Fact]
    public void ThePoseIsReadAtTheScansManager()
    {
        long? at = null;

        Scan().Read(m => { at = m; return Player; }, View);

        Assert.Equal((Manager, 1), (at, managerReads));
    }

    private static FieldView View(FieldPose pose, List<FieldUnit> units) => new(pose.X, pose.Y, pose.Z, pose.Heading, units);

    private FieldUnitScan Scan() => new(
        () =>
        {
            managerReads++;
            return manager;
        },
        (at, kind, begin, player, within, into) =>
        {
            lists.Add((at, kind, begin, player));
            reaches.Add(within);
            if (kind == FieldKind.Examinable)
            {
                into.AddRange(objectsRead);
            }
            else
            {
                into.Add(new FieldUnit(kind, 0, 0, 0));
            }
        },
        at =>
        {
            linkReads.Add(at);
            return links;
        });
}
