using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The field reads with the <see cref="OptInLists"/> whose setting is on read and added: pickups while
/// <see cref="FieldFeature.Pickups"/> is on (#949, #950), objects to examine while
/// <see cref="ExamineFeature.ExamineObjects"/> is (#949). So the nearby list, the sonar and everything else that reads the
/// field see a list only while it's on, and with it off none of its memory is read at all (#1127).</summary>
public sealed class OptInListsGate(IFieldReads inner, Func<OptInLists> on) : IFieldReads
{
    /// <summary>The lists whose setting is on in <paramref name="settings"/>.</summary>
    public static OptInLists From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return (settings.IsOn(FieldFeature.Pickups) ? OptInLists.Pickups : OptInLists.None) |
            (settings.IsOn(ExamineFeature.ExamineObjects) ? OptInLists.Objects : OptInLists.None);
    }

    public bool InFreeRoam() => inner.InFreeRoam();

    public bool InputLocked() => inner.InputLocked();

    public FieldView? Read() => With(inner.Read());

    public FieldView? ReadArea() => With(inner.ReadArea());

    private FieldView? With(FieldView? view)
    {
        var lists = on();
        return view is null || lists == OptInLists.None
            ? view
            : view with { Units = [.. view.Units, .. inner.ReadOptIn(view, lists)] };
    }

    public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) =>
        (lists & on()) is var allowed && allowed != OptInLists.None ? inner.ReadOptIn(around, allowed) : [];

    public int? MapId() => inner.MapId();

    public FieldPose? ReadPose() => inner.ReadPose();

    public string? PlayerLocks() => inner.PlayerLocks();
}
