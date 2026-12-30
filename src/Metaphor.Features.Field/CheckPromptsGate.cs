namespace Metaphor.Features.Field;

/// <summary>The field reads with a person's <see cref="FieldUnit.CheckPrompt"/> kept only while
/// <see cref="ExamineFeature.CheckPrompts"/> is on (#949), and their <see cref="FieldUnit.ListenPrompt"/> too
/// (#1455); off, every person reads as one to talk to, so they are said as a person as before. Testing until a by-ear session confirms the prompt type
/// (docs/findings/field-npc-prompt-type-static.md).</summary>
public sealed class CheckPromptsGate(IFieldReads inner, Func<bool> on) : IFieldReads
{
    public bool InFreeRoam() => inner.InFreeRoam();

    public bool InputLocked() => inner.InputLocked();

    public FieldView? Read() => inner.Read() is { } view ? Gate(view) : null;

    public FieldView? ReadArea() => inner.ReadArea() is { } view ? Gate(view) : null;

    public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) => inner.ReadOptIn(around, lists);

    public int? MapId() => inner.MapId();

    public FieldPose? ReadPose() => inner.ReadPose();

    public string? PlayerLocks() => inner.PlayerLocks();

    private FieldView Gate(FieldView view) => on() || !view.Units.Any(unit => unit.CheckPrompt || unit.ListenPrompt)
        ? view
        : view with
        {
            Units = [.. view.Units.Select(unit => unit.CheckPrompt || unit.ListenPrompt
                ? unit with { CheckPrompt = false, ListenPrompt = false }
                : unit)],
        };
}
