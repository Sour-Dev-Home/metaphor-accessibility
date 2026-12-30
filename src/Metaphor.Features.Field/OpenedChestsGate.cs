namespace Metaphor.Features.Field;

/// <summary>The field reads with a chest's <see cref="FieldUnit.Opened"/> kept only while
/// <see cref="ExamineFeature.OpenedChests"/> is on (#1306); off, every chest reads as not opened, so it is said as a chest
/// as before. Testing until a by-ear session confirms the opened bit (docs/findings/field-chest-opened-bit-static.md).
/// </summary>
public sealed class OpenedChestsGate(IFieldReads inner, Func<bool> on) : IFieldReads
{
    public bool InFreeRoam() => inner.InFreeRoam();

    public bool InputLocked() => inner.InputLocked();

    public FieldView? Read() => inner.Read() is { } view ? Gate(view) : null;

    public FieldView? ReadArea() => inner.ReadArea() is { } view ? Gate(view) : null;

    public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) => inner.ReadOptIn(around, lists);

    public int? MapId() => inner.MapId();

    public FieldPose? ReadPose() => inner.ReadPose();

    public string? PlayerLocks() => inner.PlayerLocks();

    private FieldView Gate(FieldView view) => on() || !view.Units.Any(unit => unit.Opened)
        ? view
        : view with { Units = [.. view.Units.Select(unit => unit.Opened ? unit with { Opened = false } : unit)] };
}
