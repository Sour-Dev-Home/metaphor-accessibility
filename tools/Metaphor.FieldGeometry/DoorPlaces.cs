using System.Numerics;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>Where a field's doors stand: the scene entry whose instance number equals a <c>.doortbl</c> row's id, in the
/// field's <c>.layout</c> or the prefabs it places (and theirs), with the prefabs' offsets added. Two checks hold the
/// join on game build 548ddc95… (Steam build 18330018): a runtime door's logged position and label match its row's
/// entry exactly, in the fort and in Grand Trad (docs/findings/field-door-positions-static.md). An id held by no entry,
/// or by more than one, has no position. A side dungeon's map with no scene layout of its own (<see cref="SceneOf"/>)
/// takes its group's base scene.</summary>
public static class DoorPlaces
{
    /// <summary>How deep prefabs placing prefabs are followed.</summary>
    public const int MaxDepth = 4;

    private const string Layout = "COMMON/field/source/layout/";

    /// <summary>The field's scene layout.</summary>
    public static string ScenePath(int a, int b) => $"{Layout}{MapIconPoints.FieldName(a, b)}.layout";

    /// <summary>The scene layout field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s doors stand in: its own; or, for a side dungeon's
    /// map with none (<see cref="SideDungeons.Holds"/>), <c>f_&lt;a&gt;_00&lt;b mod 10&gt;</c>'s, the group's base scene
    /// whose entrance or end room it varies (#2421). On game build 548ddc95… the 8 side-dungeon entrances with no scene
    /// find their door there, 305 to 500 units from the arrival point the floor's way back lands on, and the scenes'
    /// prefabs are an entrance's and a boss room's (docs/findings/side-dungeon-entrances-and-ends-static.md). That the
    /// game loads that scene for the map is [NEEDS VERIFICATION: by ear]. Main-story maps keep their own or none.</summary>
    public static string SceneOf(int a, int b, Func<string, byte[]?> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        var own = ScenePath(a, b);
        return SideDungeons.Holds(a) && b % 10 != b && read(own) is null && read(ScenePath(a, b % 10)) is not null
            ? ScenePath(a, b % 10)
            : own;
    }

    /// <summary>A prefab's scene layout, by the file name a scene gives.</summary>
    public static string PrefabPath(string name) => $"{Layout}prefabs/{name}";

    /// <summary>Each instance number held by exactly one entry, and its position, for field <c>f_&lt;a&gt;_&lt;b&gt;</c>.
    /// </summary>
    public static IReadOnlyDictionary<int, Vector3> Find(int a, int b, Func<string, byte[]?> read) =>
        Entries(a, b, read).ToDictionary(p => p.Key, p => p.Value.At);

    /// <summary>Each instance number held by exactly one entry, and that entry with its prefabs' offsets added, for field
    /// <c>f_&lt;a&gt;_&lt;b&gt;</c>.</summary>
    public static IReadOnlyDictionary<int, SceneEntry> Entries(int a, int b, Func<string, byte[]?> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        var seen = new Dictionary<int, SceneEntry?>();
        Walk(SceneOf(a, b, read), Vector3.Zero, 0, read, seen);
        return seen.Where(p => p.Value is not null).ToDictionary(p => p.Key, p => p.Value!.Value);
    }

    // offset is null inside a turned or scaled scene: its ids are still counted, so a duplicate there makes the id
    // ambiguous, but they get no place.
    private static void Walk(string path, Vector3? offset, int depth, Func<string, byte[]?> read,
        Dictionary<int, SceneEntry?> seen)
    {
        if (depth > MaxDepth || read(path) is not { } bytes || LayoutScene.Parse(bytes) is not { } scene)
        {
            return;
        }
        var here = scene.Placed ? offset : null;
        foreach (var entry in scene.Entries.Where(e => e.Instance > 0))
        {
            // A second entry with the same number makes the id ambiguous: null, never the first one's place.
            seen[entry.Instance] = seen.ContainsKey(entry.Instance) || here is not { } shift
                ? null
                : entry with { At = entry.At + shift };
        }
        foreach (var prefab in scene.Prefabs)
        {
            if (prefab.Name.Length > 0 && !prefab.Name.Contains('/', StringComparison.Ordinal))
            {
                Walk(PrefabPath(prefab.Name), here + prefab.Offset, depth + 1, read, seen);
            }
        }
    }
}
