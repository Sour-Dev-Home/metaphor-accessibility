namespace Metaphor.Features.Field;

/// <summary>The field reads with free roam also ended while the mod's settings menu is open and asks for quiet (#1446).
/// Every field sound and call-out goes through <see cref="FreeRoamGate"/> (#702), so ending free roam here silences the
/// sight zones, sonar, walls, route pings and beacon in one place, with no state to restore: the gate reopens the moment
/// <paramref name="quiet"/> reads false (menu closed, setting off, or free roam over). The field pause itself reads the
/// raw free roam, not this one, so it stays paused under the menu.</summary>
public sealed class SettingsMenuQuietGate(IFieldReads inner, Func<bool> quiet) : IFieldReads
{
    public bool InFreeRoam() => inner.InFreeRoam() && !quiet();

    public bool InputLocked() => inner.InputLocked();

    public FieldView? Read() => inner.Read();

    public FieldView? ReadArea() => inner.ReadArea();

    public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) => inner.ReadOptIn(around, lists);

    public int? MapId() => inner.MapId();

    public FieldPose? ReadPose() => inner.ReadPose();

    public string? PlayerLocks() => inner.PlayerLocks();
}
