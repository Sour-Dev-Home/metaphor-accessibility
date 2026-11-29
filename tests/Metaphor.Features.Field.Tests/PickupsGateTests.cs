namespace Metaphor.Features.Field.Tests;

/// <summary>The testing setting <c>field.pickups</c> (#949, #950, #1127): off, the pickups aren't read at all, so no
/// pickup memory is touched and nothing that reads the field lists or sounds them; on, they're read and added to the
/// field as read.</summary>
[Trait("Category", "Unit")]
public sealed class PickupsGateTests
{
    private static readonly FieldUnit Door = new(FieldKind.Door, 0, 0, 300);
    private static readonly FieldUnit Pickup = new(FieldKind.Pickup, 0, 0, 200);

    private readonly ViewField inner = new(new FieldView(0, 0, 0, 0, [Door], MapId: 7), [Pickup]);

    [Fact]
    public void OffItNeverReadsPickups()
    {
        var view = new PickupsGate(inner, () => false).Read();

        Assert.Equal([Door], view!.Units);
        Assert.Equal(7, view.MapId);
        Assert.Equal(0, inner.PickupReads);
    }

    [Fact]
    public void OnItReadsPickupsAroundTheView()
    {
        var view = new PickupsGate(inner, () => true).Read();

        Assert.Equal([Door, Pickup], view!.Units);
        Assert.Equal(1, inner.PickupReads);
        Assert.Equal(7, inner.Around!.MapId);
    }

    [Fact]
    public void NoViewReadsNoPickups()
    {
        var empty = new ViewField(null, [Pickup]);

        Assert.Null(new PickupsGate(empty, () => true).Read());
        Assert.Equal(0, empty.PickupReads);
    }

    private sealed class ViewField(FieldView? view, IReadOnlyList<FieldUnit> pickups) : IFieldReads
    {
        public int PickupReads { get; private set; }

        public FieldView? Around { get; private set; }

        public bool InFreeRoam() => true;

        public FieldView? Read() => view;

        public IReadOnlyList<FieldUnit> ReadPickups(FieldView around)
        {
            PickupReads++;
            Around = around;
            return pickups;
        }

        public int? MapId() => view?.MapId;

        public FieldPose? ReadPose() => null;
    }
}
