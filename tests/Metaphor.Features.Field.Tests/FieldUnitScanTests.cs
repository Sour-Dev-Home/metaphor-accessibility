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
    private long? manager = Manager;
    private int managerReads;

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
        (at, kind, begin, player, into) =>
        {
            lists.Add((at, kind, begin, player));
            into.Add(new FieldUnit(kind, 0, 0, 0));
        });
}
