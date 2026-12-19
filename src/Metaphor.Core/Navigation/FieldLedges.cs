using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Metaphor.Core.Navigation;

/// <summary>One ledge of a field's edges file (#2197, #2218): a run of walkable cell sides with a drop past them,
/// <paramref name="Points"/> on those sides (at least 100 apart, so every side of the run lies within 100 of one) and
/// <paramref name="Out"/>, the way off it across the ground (x, z), and its <paramref name="Band"/> (#2215). Positions
/// only.</summary>
public sealed record LedgeLine(IReadOnlyList<Vector3> Points, Vector2 Out, LedgeBand Band = LedgeBand.Fall);

/// <summary>How far a ledge drops, by the edges file's band (docs/findings/field-edges-and-heights-static.md): the
/// bands the mod reads, as the tool names them. The bands are the tool's own, for speech.</summary>
public enum LedgeBand
{
    /// <summary><c>fall</c>: a drop of more than 100, up to 300.</summary>
    Fall,

    /// <summary><c>high</c>: a drop of more than 300.</summary>
    High,

    /// <summary><c>open</c>: no floor found below.</summary>
    Open,
}

/// <summary>The fall, high and open ledges of the released fields (#2218), from <c>data/fields/edges/</c>
/// (<c>tools/Metaphor.FieldGeometry --edges</c>, docs/findings/field-edges-and-heights-static.md), and the walk graph
/// with a margin along them blocked. Step ledges (a drop up to 100) are left out: the issue's bands are fall, high and
/// open. Generated data of positions only. On game build 548ddc95… (Steam build 18330018).</summary>
public static class FieldLedges
{
    /// <summary>What the embedded files' names start with: one per released field.</summary>
    public const string ResourcePrefix = "Metaphor.Core.edges.";

    /// <summary>How far, in game units across the ground, cells are kept off a ledge's cell sides: the cells are
    /// already eroded by the agent's radius, so this is a step back on top of that. Three 20-unit cells; the mod's own
    /// choice, to tune by ear [NEEDS VERIFICATION by ear].</summary>
    public const float Margin = 60;

    /// <summary>How far, in game units across the ground, from an intended way down or across (a crossing's spot or
    /// landing, a crossable gap's or hole's ends), and from the walkable cell a route snaps it to, the margin is not
    /// laid, so the route still reaches it. About a crossing volume's reach plus the margin; the mod's own choice.
    /// </summary>
    public const float IntendedReach = 200;

    /// <summary>How far apart a ledge's points are at most from the sides between them: the tool's spacing
    /// (<c>FieldEdges.PointSpacing</c>).</summary>
    public const float PointSpacing = 100;

    private static readonly string[] Bands = ["fall", "high", "open"];

    private static readonly int[] OffsetX = [-1, 0, 1, 0];
    private static readonly int[] OffsetZ = [0, 1, 0, -1];

    private static readonly Lazy<IReadOnlyDictionary<string, IReadOnlyList<LedgeLine>>> Shipped = new(Embedded);

    /// <summary>The fall, high and open ledges of file <c>f_AAAA_BBB</c>, or none for a field the data doesn't cover.
    /// Read on the first call.</summary>
    public static IReadOnlyList<LedgeLine> For(int a, int b) =>
        Shipped.Value.TryGetValue(string.Create(CultureInfo.InvariantCulture, $"f_{a:D4}_{b:D3}"), out var ledges)
            ? ledges
            : [];

    /// <summary>The places of file <c>f_AAAA_BBB</c>'s intended ways over a break, from <paramref name="links"/> (as
    /// <see cref="FieldLinks.ForCrossings"/>): each crossing's spot and landing (every drop, jump and dash jump of
    /// <c>data/fields/mechanisms.json</c> is one), and each crossable gap's and hole's ends.</summary>
    public static IReadOnlyList<Vector3> Intended(FieldLinks? links) => links is null
        ? []
        : [.. links.Crossings.SelectMany(c => new[] { c.At, c.Land }),
            .. links.Gaps.Concat(links.Holes).SelectMany(g => new[] { g.Start, g.End })];

    /// <summary>The field named in <paramref name="json"/> (one <c>data/fields/edges/</c> file) and its ledges of the
    /// fall, high and open bands; a ledge missing its points or its way out is left out.</summary>
    public static (string? Field, IReadOnlyList<LedgeLine> Ledges) Parse(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var field = root.TryGetProperty("field", out var name) && name.ValueKind == JsonValueKind.String
            ? name.GetString()
            : null;
        var ledges = new List<LedgeLine>();
        if (!root.TryGetProperty("ledges", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            return (field, ledges);
        }
        foreach (var ledge in list.EnumerateArray())
        {
            if (ledge.ValueKind != JsonValueKind.Object ||
                !ledge.TryGetProperty("band", out var band) || band.ValueKind != JsonValueKind.String ||
                !Bands.Contains(band.GetString()) || Numbers(ledge, "out", 2) is not [var outX, var outZ] ||
                !ledge.TryGetProperty("points", out var points) || points.ValueKind != JsonValueKind.Array)
            {
                continue;
            }
            var at = points.EnumerateArray().Select(p => Numbers(p, 3)).OfType<float[]>()
                .Select(p => new Vector3(p[0], p[1], p[2])).ToList();
            if (at.Count > 0)
            {
                ledges.Add(new(at, new(outX, outZ), (LedgeBand)Array.IndexOf(Bands, band.GetString())));
            }
        }
        return (field, ledges);
    }

    /// <summary><paramref name="graph"/> with every cell within <paramref name="margin"/> across the ground of one of
    /// <paramref name="ledges"/>' cell sides not walkable, but for those within <see cref="IntendedReach"/> of an
    /// <paramref name="intended"/> place; <paramref name="graph"/> itself when no cell is. A ledge's sides are the
    /// graph's unlinked cell sides within <see cref="PointSpacing"/> of one of its points, on its floor, facing
    /// along its way out (a side square across a straight run's way out, such as a wall at its end, is not one; with a
    /// slanting way out both sides of a corner count, and with none every side does); the margin spreads over linked
    /// cells only, so a floor above or below keeps its cells.</summary>
    public static WalkGraph Blocking(
        WalkGraph graph, IReadOnlyList<LedgeLine> ledges, IReadOnlyList<Vector3> intended, float margin = Margin)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(ledges);
        ArgumentNullException.ThrowIfNull(intended);
        if (ledges.Count == 0 || margin <= 0)
        {
            return graph;
        }
        var file = graph.File;
        var half = file.CellSize / 2;
        var vertical = file.WalkableHeight > 0 ? file.WalkableHeight : graph.Climb;
        var reachCells = (int)MathF.Ceiling(PointSpacing / file.CellSize);
        // Each cell's nearest ledge side so far, as the distance across the ground from that side's middle.
        var best = new Dictionary<NavCell, float>();
        var queue = new Queue<(NavCell Cell, Vector2 From)>();
        foreach (var ledge in ledges)
        {
            foreach (var point in ledge.Points)
            {
                foreach (var cell in graph.CellsNear(point, vertical, reachCells))
                {
                    var centre = graph.Centre(cell);
                    for (var way = 0; way < OffsetX.Length; way++)
                    {
                        var side = new Vector2(centre.X + (OffsetX[way] * half), centre.Z + (OffsetZ[way] * half));
                        if ((ledge.Out != Vector2.Zero && (OffsetX[way] * ledge.Out.X) + (OffsetZ[way] * ledge.Out.Y) <= 0) ||
                            Vector2.Distance(side, new(point.X, point.Z)) > PointSpacing ||
                            graph.Neighbour(cell, way) is not null)
                        {
                            continue;
                        }
                        Reach(cell, side, half);
                    }
                }
            }
        }
        while (queue.Count > 0)
        {
            var (cell, from) = queue.Dequeue();
            foreach (var (_, next) in graph.Neighbours(cell))
            {
                var at = graph.Centre(next);
                Reach(next, from, Vector2.Distance(new(at.X, at.Z), from));
            }
        }
        // An intended place past the cells' edge is reached from the cell the planner snaps it to (as ActionCrossings
        // does, up to SnapCells away), which may be further from it than IntendedReach: that cell's surroundings stay.
        var anchors = intended.Concat(intended
            .Select(p => graph.NearestCell(p, vertical, ActionCrossings.SnapCells)).OfType<NavCell>().Select(graph.Centre))
            .ToList();
        var blocked = best.Keys.Where(cell => !Near(graph.Centre(cell))).ToHashSet();
        return blocked.Count == 0 ? graph : graph.Without(blocked.Contains);

        void Reach(NavCell cell, Vector2 from, float distance)
        {
            if (distance <= margin && (!best.TryGetValue(cell, out var known) || distance < known))
            {
                best[cell] = distance;
                queue.Enqueue((cell, from));
            }
        }

        bool Near(Vector3 centre) => anchors.Any(p =>
            MathF.Abs(p.Y - centre.Y) <= vertical &&
            Vector2.DistanceSquared(new(p.X, p.Z), new(centre.X, centre.Z)) <= IntendedReach * IntendedReach);
    }

    private static Dictionary<string, IReadOnlyList<LedgeLine>> Embedded()
    {
        var assembly = typeof(FieldLedges).Assembly;
        var fields = new Dictionary<string, IReadOnlyList<LedgeLine>>(StringComparer.Ordinal);
        foreach (var resource in assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            using var stream = assembly.GetManifestResourceStream(resource);
            if (stream is not null && Parse(stream) is { Field: { } field } read)
            {
                fields[field] = read.Ledges;
            }
        }
        return fields;
    }

    private static float[]? Numbers(JsonElement element, string name, int count) =>
        element.TryGetProperty(name, out var value) ? Numbers(value, count) : null;

    private static float[]? Numbers(JsonElement value, int count) =>
        value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == count &&
        value.EnumerateArray().All(n => n.ValueKind == JsonValueKind.Number && float.IsFinite(n.GetSingle()))
            ? [.. value.EnumerateArray().Select(n => n.GetSingle())]
            : null;
}
