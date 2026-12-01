namespace Metaphor.Features.Field;

/// <summary>The field reads with pickups (#949, #950) read and added only while <see cref="FieldFeature.Pickups"/> is
/// on, so the nearby list, the sonar and everything else that reads the field see them only while it's tested, and
/// with it off no pickup memory is read at all (#1127).</summary>
public sealed class PickupsGate(IFieldReads inner, Func<bool> on) : IFieldReads
{
    public bool InFreeRoam() => inner.InFreeRoam();

    public bool InputLocked() => inner.InputLocked();

    public FieldView? Read()
    {
        var view = inner.Read();
        return view is null || !on() ? view : view with { Units = [.. view.Units, .. inner.ReadPickups(view)] };
    }

    public IReadOnlyList<FieldUnit> ReadPickups(FieldView around) => on() ? inner.ReadPickups(around) : [];

    public int? MapId() => inner.MapId();

    public FieldPose? ReadPose() => inner.ReadPose();

    public string? PlayerLocks() => inner.PlayerLocks();
}
