using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Metaphor.FieldGeometry;

/// <summary>What the guidance report reads of one mechanism in <c>data/fields/mechanisms.json</c> (#2192): its kind,
/// name, where it stands and lands, the maps a lift stops at, what a lock waits for, and what opens a lock or a lift
/// (<see cref="MechanismGate.Opens"/>, null when unread).</summary>
internal sealed record GuidanceMechanism(string Kind, string Name, Vector3? At, int? Area, Vector3? Land, int? LandArea,
    IReadOnlyList<int> Maps, IReadOnlyList<int> Flags, IReadOnlyList<int> Items, IReadOnlyList<int> Quests, bool Side,
    IReadOnlyList<IReadOnlyList<string>>? Opens = null);

/// <summary>The mechanisms file as the guidance report uses it (docs/findings/dungeon-mechanisms-static.md): lifts and
/// action spot landings that join an island, and the lock in a door's script.</summary>
internal static class GuidanceMechanisms
{
    /// <summary>How far an action spot's landing may be from an area's bounds, at its height, to count as landing on
    /// it: the reach the mod finds a marker's ground in (a judgement, [NEEDS VERIFICATION]; map 158's in_1 lands 148
    /// from the chest ledge, docs/findings/dungeon-mechanisms-static.md).</summary>
    public const float LandingReach = FieldMarkers.GroundReach;

    /// <summary>How far above or below an area's bounds a landing may be: the navmesh's climb on every field.</summary>
    public const float LandingRise = 50;

    /// <summary>Each field's mechanisms and each needed flag's setters, from <paramref name="json"/>; empty when null.
    /// </summary>
    public static (IReadOnlyDictionary<string, IReadOnlyList<GuidanceMechanism>> Fields,
        IReadOnlyDictionary<int, IReadOnlyList<string>> Setters) Parse(string? json)
    {
        var fields = new Dictionary<string, IReadOnlyList<GuidanceMechanism>>(StringComparer.Ordinal);
        var setters = new Dictionary<int, IReadOnlyList<string>>();
        if (json is null)
        {
            return (fields, setters);
        }
        using var doc = JsonDocument.Parse(json);
        foreach (var f in doc.RootElement.GetProperty("fields").EnumerateArray())
        {
            fields[f.GetProperty("field").GetString() ?? ""] = [.. f.GetProperty("mechanisms").EnumerateArray().Select(One)];
        }
        if (doc.RootElement.TryGetProperty("setters", out var all))
        {
            foreach (var s in all.EnumerateObject())
            {
                setters[Hex(s.Name)] = [.. s.Value.EnumerateArray().Select(e => e.GetString() ?? "")];
            }
        }
        return (fields, setters);
    }

    /// <summary>What a door's lock waits for, for its door check: "its script locks it: …", or null when the door's
    /// script holds no lock.</summary>
    public static string? LockDetail(IEnumerable<GuidanceMechanism> mechanisms, string door,
        IReadOnlyDictionary<int, IReadOnlyList<string>> setters)
    {
        if (mechanisms.FirstOrDefault(m => m.Kind == DungeonMechanisms.Lock && m.Name == door) is not { } lockOn)
        {
            return null;
        }
        var parts = new List<string>();
        if (lockOn.Flags.Count > 0)
        {
            parts.Add("tests " + string.Join(", ", lockOn.Flags.Select(f => Inv($"0x{f:x}") +
                (setters.TryGetValue(f, out var by) && by.Count > 0 ? $" (set by {string.Join("; ", by)})" : " (no script sets it)"))));
        }
        if (lockOn.Items.Count > 0)
        {
            parts.Add("item " + string.Join(" ", lockOn.Items.Select(i => Inv($"{i}"))));
        }
        if (lockOn.Quests.Count > 0)
        {
            parts.Add("quests " + string.Join(" ", lockOn.Quests.Select(q => Inv($"{q}"))));
        }
        if (lockOn.Side)
        {
            parts.Add("asks which side the player is on");
        }
        return "its script locks it" + (parts.Count > 0 ? ": " + string.Join(", ", parts) : "") +
            (Opening(lockOn.Opens, "open") is { } opens ? "; " + opens : "");
    }

    // What opens a lock or runs a lift, in words ("its script never opens it", "it opens with 0x2b30, or with 0x2b32"),
    // or null when unread or nothing is needed.
    private static string? Opening(IReadOnlyList<IReadOnlyList<string>>? opens, string verb) => opens switch
    {
        null => null,
        [] => $"its script never {verb}s it",
        [[]] => null,
        _ => $"it {verb}s with " + string.Join(", or with ", opens.Select(set => string.Join(" and ", set))),
    };

    /// <summary>The mechanisms that join the group of <paramref name="inGroup"/> areas: a lift standing on it, and an
    /// action spot whose landing is within <see cref="LandingReach"/> of one of its areas but on none of them, from off
    /// it (a spot from or onto it is already listed).</summary>
    public static IEnumerable<string> Joins(IEnumerable<GuidanceMechanism> mechanisms, IReadOnlyList<WalkArea> areas,
        Func<int?, bool> inGroup)
    {
        foreach (var m in mechanisms)
        {
            if (m.Kind == DungeonMechanisms.Lift && inGroup(m.Area))
            {
                yield return $"lift {m.Name} to maps {string.Join(" ", m.Maps.Select(n => Inv($"{n}")))}" +
                    (Opening(m.Opens, "run") is { } opens ? $" ({opens})" : "");
            }
            else if (m.Land is { } land && !inGroup(m.Area) && !inGroup(m.LandArea) &&
                areas.Where(a => inGroup(a.Id)).Select(a => Distance(a, land)).Where(d => d <= LandingReach).Order()
                    .Cast<float?>().FirstOrDefault() is { } near)
            {
                // Its own landing area, where it has one, is named: the join is a lead, not a proven way on (map 158's
                // in_1 lands on area 46, 148 from the chest ledge).
                yield return Inv($"action spot {m.Name} ({m.Kind}, lands {(m.LandArea is { } on ? Inv($"on area {on}, ") : "")}{near:0} from it)");
            }
        }
    }

    // How far a point is from an area's bounds across the ground, or infinity when it is out of their height.
    private static float Distance(WalkArea a, Vector3 p)
    {
        if (p.Y < a.Min.Y - LandingRise || p.Y > a.Max.Y + LandingRise)
        {
            return float.PositiveInfinity;
        }
        var dx = Math.Max(Math.Max(a.Min.X - p.X, 0), p.X - a.Max.X);
        var dz = Math.Max(Math.Max(a.Min.Z - p.Z, 0), p.Z - a.Max.Z);
        return MathF.Sqrt((dx * dx) + (dz * dz));
    }

    private static GuidanceMechanism One(JsonElement m)
    {
        static Vector3? Vec(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array
            ? new(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle())
            : null;
        static int? Int(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;
        static IReadOnlyList<int> Ints(JsonElement e, string name) => e.TryGetProperty(name, out var v)
            ? [.. v.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? Hex(x.GetString()!) : x.GetInt32())]
            : [];
        var needs = m.TryGetProperty("needs", out var n) ? n : default;
        return new(m.GetProperty("kind").GetString() ?? "", m.GetProperty("name").GetString() ?? "", Vec(m, "at"),
            Int(m, "area"), Vec(m, "land"), Int(m, "landArea"), Ints(m, "maps"),
            needs.ValueKind == JsonValueKind.Object ? Ints(needs, "flags") : [],
            needs.ValueKind == JsonValueKind.Object ? Ints(needs, "items") : [],
            needs.ValueKind == JsonValueKind.Object ? Ints(needs, "quests") : [],
            needs.ValueKind == JsonValueKind.Object && needs.GetProperty("side").GetBoolean(),
            m.TryGetProperty("opensWith", out var o) && o.ValueKind == JsonValueKind.Array
                ? [.. o.EnumerateArray().Select(set => (IReadOnlyList<string>)[.. set.EnumerateArray().Select(x => x.GetString() ?? "")])]
                : null);
    }

    private static int Hex(string text) => int.Parse(text.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
