using System.Collections.Concurrent;

namespace Metaphor.Features.Field;

/// <summary>The field reads with the map's examine points added as things to examine (#949), only while
/// <see cref="ExamineFeature.ExaminePoints"/> is on: each <c>.hittbl</c> volume the game prompts at (row kind
/// <see cref="PromptKind"/>) whose label is an <c>AccessPointName.msg</c> one, open by its story flags
/// (<see cref="FieldExits.IsOpen(int?, int?, Func{int, bool?})"/>), and with no thing to examine already within
/// <see cref="ExamineNamesGate.Reach"/> across the ground, which <see cref="ExamineNamesGate"/> names instead. So a
/// shop's glass window, a flower bed and the Luxurious Inn you can't enter are listed by the game's own words, at the
/// volume's centre, on game build 548ddc95…
/// (Steam build 18330018; docs/findings/field-prompt-volumes-are-kind-2-rows.md). That the game prompts at each such
/// volume while it is open is [NEEDS VERIFICATION] by ear. Testing.</summary>
/// <param name="inner">The reads to add to.</param>
/// <param name="fileOf">A map id's field file numbers, or null when unknown.</param>
/// <param name="points">Each field's labelled volumes, or null while loading.</param>
/// <param name="nameOf">The words for a label hash, or null when it isn't an examine point's label.</param>
/// <param name="flag">A story flag's state, or null when it can't be read.</param>
/// <param name="on">Whether the setting is on, read on each read.</param>
public sealed class ExaminePointsGate(
    IFieldReads inner, Func<int, (int A, int B)?> fileOf, Func<int, int, IReadOnlyList<ExaminePoint>?> points,
    Func<string, string?> nameOf, Func<int, bool?> flag, Func<bool> on) : IFieldReads
{
    /// <summary>The row kind of a volume the game prompts at.</summary>
    public const int PromptKind = 2;

    public bool InFreeRoam() => inner.InFreeRoam();

    public bool InputLocked() => inner.InputLocked();

    public FieldView? Read() => inner.Read() is { } view ? Add(view) : null;

    public FieldView? ReadArea() => inner.ReadArea() is { } view ? Add(view) : null;

    public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) => inner.ReadOptIn(around, lists);

    public int? MapId() => inner.MapId();

    public FieldPose? ReadPose() => inner.ReadPose();

    public string? PlayerLocks() => inner.PlayerLocks();

    private FieldView Add(FieldView view)
    {
        if (!on() || view.MapId is not { } map || fileOf(map) is not { } file ||
            points(file.A, file.B) is not { Count: > 0 } found)
        {
            return view;
        }
        var things = view.Units.Where(unit => unit.Says == NearbyKind.Examine).ToList();
        var added = new List<FieldUnit>();
        foreach (var point in found)
        {
            if (point.Row is { Kind: PromptKind } row && Word(point.LabelHash) is { } name &&
                FieldExits.IsOpen(row.Requires, row.Done, flag) &&
                !things.Any(unit => Within(unit, point)))
            {
                added.Add(new FieldUnit(FieldKind.Examinable, point.X, point.Y, point.Z, name, Raw: point.Volume));
            }
        }
        return added.Count == 0 ? view : view with { Units = view.Units.Concat(added).ToList() };
    }

    private static bool Within(FieldUnit unit, ExaminePoint point)
    {
        var dx = point.X - unit.X;
        var dz = point.Z - unit.Z;
        return (dx * dx) + (dz * dz) <= ExamineNamesGate.Reach * ExamineNamesGate.Reach;
    }

    // A label's words, kept once found so a read after the first cleans nothing; a label not yet compiled is asked again.
    private string? Word(string hash)
    {
        if (words.TryGetValue(hash, out var known))
        {
            return known;
        }
        var found = nameOf(hash);
        if (found is not null)
        {
            words[hash] = found;
        }
        return found;
    }

    private readonly ConcurrentDictionary<string, string> words = new(StringComparer.Ordinal);
}
