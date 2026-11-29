namespace Metaphor.Features.Field;

/// <summary>The field reads with pickups (#949, #950) left out while <see cref="FieldFeature.Pickups"/> is off, so the
/// nearby list, the sonar and everything else that reads the field see them only while it's tested.</summary>
public sealed class PickupsGate(IFieldReads inner, Func<bool> on) : IFieldReads
{
    public bool InFreeRoam() => inner.InFreeRoam();

    public FieldView? Read()
    {
        var view = inner.Read();
        return view is null || on()
            ? view
            : view with { Units = [.. view.Units.Where(unit => unit.Kind != FieldKind.Pickup)] };
    }

    public int? MapId() => inner.MapId();

    public FieldPose? ReadPose() => inner.ReadPose();

    public string? PlayerLocks() => inner.PlayerLocks();
}
