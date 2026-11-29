namespace Metaphor.Features.Field.Tests;

/// <summary>The testing setting <c>field.pickups</c> (#949, #950): off, the field reads carry no pickups, so nothing
/// that reads the field lists or sounds them; on, they pass through as read.</summary>
[Trait("Category", "Unit")]
public sealed class PickupsGateTests
{
    private static readonly FieldUnit Door = new(FieldKind.Door, 0, 0, 300);
    private static readonly FieldUnit Pickup = new(FieldKind.Pickup, 0, 0, 200);

    private readonly ViewField inner = new(new FieldView(0, 0, 0, 0, [Door, Pickup], MapId: 7));

    [Fact]
    public void OffItLeavesPickupsOut()
    {
        var view = new PickupsGate(inner, () => false).Read();

        Assert.Equal([Door], view!.Units);
        Assert.Equal(7, view.MapId);
    }

    [Fact]
    public void OnItPassesPickupsThrough() =>
        Assert.Equal([Door, Pickup], new PickupsGate(inner, () => true).Read()!.Units);

    private sealed class ViewField(FieldView view) : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => view;

        public int? MapId() => view.MapId;

        public FieldPose? ReadPose() => null;
    }
}
