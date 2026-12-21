using System.Text;
using System.Text.Json;
using Metaphor.Core.Navigation;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>The <c>--demo-levels</c> stage (#2408): the "try it blind" demo's levels, simplified outlines traced from
/// the hero maps by <see cref="DemoLevelExport"/>, written to the demo's <c>levels/</c> folder. Reads each map's
/// <c>.NAV</c> from the archive and its entry in <c>data/fields/maps/</c>; writes positions and plain names only. On
/// game build 548ddc95… (Steam build 18330018).</summary>
public static class DemoLevelsRun
{
    /// <summary>Where the levels go, from the repository root.</summary>
    public const string Folder = "tools/Metaphor.GuidanceDemo/levels";

    /// <summary>The usage line.</summary>
    public const string Usage = "usage: field-geometry --demo-levels <cpk> [--out-dir <folder>], from the repository root";

    /// <summary>What made the levels, as each file says.</summary>
    public const string Source =
        "tools/Metaphor.FieldGeometry --demo-levels, from the map's .NAV and its data/fields/maps entry";

    /// <summary>The levels: map 187's cistern and its ladders (#2369), map 215's deck, a stealth map (#2384), and map
    /// 223's jump path with its auto-jumps and jump-off spots (#2387). Starts and targets are the maps' own arrival
    /// points, doors and chests (<c>data/fields/maps/</c>), with plain names.</summary>
    public static IReadOnlyList<DemoLevelSpec> Levels { get; } =
    [
        new("cistern.json",
            "Cistern: a simplified outline traced from map 187's walk graph. A long upper walkway, ladders down to " +
            "the lower channel and up again to a far landing.",
            187, "f_0155_005", 200, 0.3f, [[0], [3], [1]], new(6348, -642, -805.4f), 0,
            [
                new("door", FieldKind.Door, "Door", new(6954, 745, 16550)),
                new("chest", FieldKind.Chest, "Chest", new(5490.5f, -1464, 7961.3f)),
            ]),
        new("ships-deck.json",
            "Ship's deck: a simplified outline traced from map 215's walk graph, a stealth map. The upper deck runs " +
            "the ship's length; a ladder goes down to the lower deck.",
            215, "f_0156_005", 80, 0.1f, [[2, 8, 3], [0]], new(-229.3f, 0, 0), Math.PI / 2,
            [
                new("door", FieldKind.Door, "Door", new(11177.1f, -382.7f, -3001.7f)),
                new("far-door", FieldKind.Door, "Far door", new(14677.1f, 0, -248.3f)),
            ]),
        new("jump-path.json",
            "Jump path: a simplified outline traced from map 223's walk graph. Platforms climb one above the next; " +
            "stepping on a jump spot leaps to the next platform, and some edges drop off the path.",
            223, "f_0156_013", 250, 0.4f, [[9], [6], [3], [1], [4], [5], [17], [2], [7], [16]],
            new(-26835, 1334, -33399), 0,
            [
                new("exit", FieldKind.Door, "Exit", new(-26023.2f, 10476.7f, 16948.1f)),
            ]),
    ];

    /// <summary>Writes every level; 0 done, 1 a map's <c>.NAV</c> or world model entry is missing.</summary>
    public static int Run(Func<string, byte[]?> read, string root, string outDir, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        var target = Path.Combine(root, outDir);
        Directory.CreateDirectory(target);
        foreach (var spec in Levels)
        {
            var a = int.Parse(spec.Field.AsSpan(2, 4), System.Globalization.CultureInfo.InvariantCulture);
            var b = int.Parse(spec.Field.AsSpan(7, 3), System.Globalization.CultureInfo.InvariantCulture);
            var world = Path.Combine(root, "data", "fields", "maps", spec.Field + ".json");
            if (read(FieldGeometryBuilder.NavPath(a, b)) is not { } nav || NavMeshFile.Parse(nav) is not { } file ||
                !File.Exists(world))
            {
                error.WriteLine($"{spec.File}: no .NAV or world model entry for {spec.Field}");
                return 1;
            }
            var graph = new WalkGraph(file);
            var areas = AreaGraph.Build(graph);
            using var document = JsonDocument.Parse(File.ReadAllText(world));
            var field = document.RootElement.GetProperty("fields").EnumerateArray()
                .First(f => f.GetProperty("field").GetString() == spec.Field);
            var json = DemoLevelExport.Build(spec, graph, areas.AreaOf, field);
            File.WriteAllText(Path.Combine(target, spec.File), json, new UTF8Encoding(false));
            output.WriteLine($"{spec.File}: {Encoding.UTF8.GetByteCount(json)} bytes, {spec.Floors.Count} floors");
        }
        return 0;
    }
}
