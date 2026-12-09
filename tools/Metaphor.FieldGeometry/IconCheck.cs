using System.Globalization;
using System.Text.Json;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>One minimap icon point of a field in world <c>x, z</c>, with the nearest model feature across the ground
/// (null when the field has none).</summary>
public sealed record IconLine(string Field, int Kind, int Index, float X, float Z, string? Nearest, float Distance)
{
    /// <summary>Whether a feature stands within <see cref="IconCheck.Reach"/>.</summary>
    public bool Near => Nearest is not null && Distance <= IconCheck.Reach;

    /// <inheritdoc/>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"{(Near ? "near" : "far")} {Field} kind {Kind} #{Index} ({X:0.#}, {Z:0.#}): ") +
        (Nearest is null ? "no feature" : string.Create(CultureInfo.InvariantCulture, $"nearest {Nearest} at {Distance:0.#}"));
}

/// <summary>The world model's minimap check (#1869 check (b), docs/findings/world-model-minimap-icons-static.md): each
/// field's icon points (<c>mip_*.dat</c>, <see cref="MapIconPoints"/>) converted to world <c>x, z</c> with its map's
/// minimap frame (<see cref="MiniMapFrames"/>, docs/findings/minimap-data-converts-map-points-to-world.md), each
/// against the nearest model feature: an object other than a prop or enemy spawn, a door, a volume or an arrival.
/// On game build 548ddc95… (Steam build 18330018).</summary>
public static class IconCheck
{
    /// <summary>How near across the ground a feature must stand to explain an icon: the chapter score's reach.</summary>
    public const float Reach = ChapterScore.Reach;

    /// <summary>A line per icon of field <paramref name="field"/>, whose model file is <paramref name="json"/>.</summary>
    public static IReadOnlyList<IconLine> Compare(string field, string json,
        IEnumerable<(int Kind, int Index, float X, float Z)> icons)
    {
        ArgumentNullException.ThrowIfNull(icons);
        var features = ChapterScore.Model.Parse(json).Features
            .Where(f => !f.Label.StartsWith(PlacedObjects.Prop + " ", StringComparison.Ordinal) &&
                !f.Label.StartsWith(PlacedObjects.Enemy + " ", StringComparison.Ordinal)).ToList();
        return [.. icons.Select(i =>
        {
            var nearest = features.Select(f => (f.Label, Distance: MathF.Sqrt(
                ((f.X - i.X) * (f.X - i.X)) + ((f.Z - i.Z) * (f.Z - i.Z))))).OrderBy(f => f.Distance).FirstOrDefault();
            return new IconLine(field, i.Kind, i.Index, i.X, i.Z, nearest.Label, nearest.Label is null ? 0 : nearest.Distance);
        })];
    }

    /// <summary>The count lines: per icon kind, how many stand near a feature.</summary>
    public static IEnumerable<string> Counts(IEnumerable<IconLine> lines) =>
        lines.GroupBy(l => l.Kind).OrderBy(g => g.Key).Select(kind => string.Create(CultureInfo.InvariantCulture,
            $"icons kind {kind.Key}: {kind.Count(l => l.Near)} of {kind.Count()} near a feature"));

    /// <summary>The <c>--check-icons</c> run: every field with icon points, a minimap frame and a model file under
    /// <paramref name="root"/> (only the released ones with <paramref name="released"/>), read from the archive with
    /// <paramref name="read"/>; a line per icon, then <see cref="Counts"/> and how many fields were compared and skipped. 0 done, 1 when the tables can't be read.
    /// A map with several floors uses its first floor's frame: the icon points carry no height.</summary>
    public static int Run(Func<string, byte[]?> read, string root, bool released, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (read(MapIconPoints.ExistingPath) is not { } existing || MapIconPoints.ParseExisting(existing) is not { } variants ||
            read(MiniMapFrames.SetDataPath) is not { } setData || read(MiniMapFrames.DataPath) is not { } data ||
            MiniMapFrames.Parse(setData, data) is not { } frames)
        {
            error.WriteLine("check-icons: the icon point list or the minimap tables can't be read");
            return 1;
        }
        var only = released ? WorldCheckRun.Released(root).ToHashSet(StringComparer.Ordinal) : null;
        var lines = new List<IconLine>();
        var (compared, skipped) = (0, 0);
        foreach (var ((a, b), list) in variants.OrderBy(v => v.Key))
        {
            var field = MapIconPoints.FieldName(a, b);
            if (only is not null && !only.Contains(field))
            {
                continue;
            }
            var file = Path.Combine(root, WorldModel.Folder, WorldModel.FileName(field));
            var json = File.Exists(file) ? File.ReadAllText(file) : null;
            if (json is null ||
                MapsOf(json).Select(m => frames.FrameFor(m, null)).FirstOrDefault(f => f is not null) is not { } frame)
            {
                skipped++;
                continue;
            }
            var icons = list.SelectMany(v => read(MapIconPoints.ArchivePath(a, b, v)) is { } bytes &&
                    MapIconPoints.Parse(bytes) is { } points ? points : [])
                .Select(p =>
                {
                    var (x, z) = frame.ToWorld(p.X, p.Y);
                    return (p.Kind, p.Index, x, z);
                });
            lines.AddRange(Compare(field, json, icons));
            compared++;
        }
        foreach (var line in lines)
        {
            output.WriteLine(line);
        }
        foreach (var count in Counts(lines))
        {
            output.WriteLine(count);
        }
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"icons: {compared} fields compared, {skipped} with icons skipped (no model file or no minimap frame)"));
        return 0;
    }

    private static List<int> MapsOf(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("fields")[0].TryGetProperty("maps", out var maps)
            ? [.. maps.EnumerateArray().Select(m => m.GetInt32())]
            : [];
    }
}
