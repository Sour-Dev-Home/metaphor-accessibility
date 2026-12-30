namespace Metaphor.Features.Field;

/// <summary>The field reads with free roam also ended while the player's input-lock word is non-zero (#702), only while
/// <see cref="FieldFeature.LockPause"/> is on. The idle scene alone reads as free roam through a door's walk to the next
/// map; the lock word was non-zero through it in every session log from 2026-11-29 to 2026-12-01 (for example
/// <c>lock34CC=128 freeRoam=1</c> for five seconds before the map changed). Off, the lock is never read.</summary>
public sealed class InputLockGate(IFieldReads inner, Func<bool> on) : IFieldReads
{
    public bool InFreeRoam() => inner.InFreeRoam() && !(on() && inner.InputLocked());

    public bool InputLocked() => inner.InputLocked();

    public FieldView? Read() => inner.Read();

    public FieldView? ReadArea() => inner.ReadArea();

    public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) => inner.ReadOptIn(around, lists);

    public int? MapId() => inner.MapId();

    public FieldPose? ReadPose() => inner.ReadPose();

    public string? PlayerLocks() => inner.PlayerLocks();
}
