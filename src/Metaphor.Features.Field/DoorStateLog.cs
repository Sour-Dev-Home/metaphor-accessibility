using System.Globalization;
using Metaphor.Core;

namespace Metaphor.Features.Field;

/// <summary>The field reads, writing a compact line to <paramref name="log"/> (dev mode only) for each door in a read
/// whose state (<see cref="DoorState"/>, #2056) is new or has changed, so that one play session shows what the motion and
/// lock numbers mean. Changes nothing that is read. Forgets every door on another map.</summary>
/// <param name="inner">The reads to watch.</param>
/// <param name="log">The message log's field line.</param>
public sealed class DoorStateLog(IFieldReads inner, Action<string> log) : IFieldReads
{
    private readonly Lock gate = new();
    private readonly Dictionary<(string? Id, float X, float Z), DoorState> seen = [];
    private int? map;

    public bool InFreeRoam() => inner.InFreeRoam();

    public bool InputLocked() => inner.InputLocked();

    public FieldView? Read() => Noted(inner.Read());

    public FieldView? ReadArea() => Noted(inner.ReadArea());

    private FieldView? Noted(FieldView? view)
    {
        if (view is not null)
        {
            Note(view);
        }
        return view;
    }

    public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) => inner.ReadOptIn(around, lists);

    public int? MapId() => inner.MapId();

    public FieldPose? ReadPose() => inner.ReadPose();

    public string? PlayerLocks() => inner.PlayerLocks();

    private void Note(FieldView view)
    {
        lock (gate)
        {
            if (map != view.MapId)
            {
                map = view.MapId;
                seen.Clear();
            }
            foreach (var unit in view.Units)
            {
                // By id where it has one, so a door that shifts as it opens stays one door.
                var key = unit.Id is { } id ? (id, 0f, 0f) : ((string?)null, unit.X, unit.Z);
                if (unit.Door is not { } state || (seen.TryGetValue(key, out var was) && was == state))
                {
                    continue;
                }
                seen[key] = state;
                log(string.Create(CultureInfo.InvariantCulture,
                    $"door state map={map?.ToString(CultureInfo.InvariantCulture) ?? "?"} id={unit.Id ?? "?"} at=({unit.X:0.#},{unit.Y:0.#},{unit.Z:0.#}) {state.Log}"));
            }
        }
    }
}
