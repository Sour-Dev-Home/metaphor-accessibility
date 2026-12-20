using System.Numerics;
using System.Text.Json;

namespace Metaphor.FieldGeometry;

/// <summary>What the guidance report reads of one world model file: the parts a player is guided by or between.
/// </summary>
internal sealed record GuidanceField(
    string Name,
    IReadOnlyList<int> Maps,
    int Cells,
    IReadOnlyList<WalkArea> Areas,
    IReadOnlyList<(int From, int To, bool Crossable, bool Wall, float Rise, bool Hole)> Gaps,
    IReadOnlyList<(string Name, int Kind, int? Area, int? LandArea, Vector3 At)> Crossings,
    IReadOnlyList<(string Name, Vector3 At, int? Area, string? To, int? Moves)> Volumes,
    IReadOnlyList<(int Index, Vector3 At, int? Area)> Arrivals,
    IReadOnlyList<(string Name, Vector3? At, string? To)> Doors,
    IReadOnlyList<(string Kind, string Name, Vector3 At, int? Area)> Objects,
    IReadOnlyList<FieldMarker> Markers,
    IReadOnlyList<(int Id, int? Area, int? TopArea, string? Until, bool On)>? Ladders = null)
{
    /// <summary>The volumes and doors that lead to another field, by name, where and the field they lead to.</summary>
    public IEnumerable<(string Name, Vector3? At, string To)> Exits =>
        Volumes.Where(v => v.To is { } to && to != Name).Select(v => (v.Name, (Vector3?)v.At, v.To!))
            .Concat(Doors.Where(d => d.To is { } to && to != Name).Select(d => (d.Name, d.At, d.To!)));

    /// <summary>The game's objective markers: kind 4 (field missions) and 5 (dungeon rows)
    /// (docs/findings/objective-map-icon-points-static.md).</summary>
    public IEnumerable<FieldMarker> Objective => Markers.Where(m => m.Kind is 4 or 5);

    public static GuidanceField Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var f = document.RootElement.GetProperty("fields")[0];
        IEnumerable<JsonElement> All(string name) =>
            f.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray().ToList() : [];
        static Vector3 V(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
        static int? I(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;
        static bool B(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
        static string? To(JsonElement e) => e.TryGetProperty("to", out var to) && to.ValueKind == JsonValueKind.Object &&
            to.TryGetProperty("field", out var field) && field.ValueKind == JsonValueKind.String ? field.GetString() : null;
        return new(
            f.GetProperty("field").GetString() ?? "",
            [.. All("maps").Select(m => m.GetInt32())],
            f.TryGetProperty("nav", out var nav) ? nav.GetProperty("cells").GetInt32() : 0,
            [.. All("areas").Select(a => new WalkArea(a.GetProperty("id").GetInt32(), a.GetProperty("cells").GetInt32(),
                V(a.GetProperty("min")), V(a.GetProperty("max"))))],
            [.. All("gaps").Select(g => (g.GetProperty("from").GetInt32(), g.GetProperty("to").GetInt32(),
                B(g, "crossable"), B(g, "wall"), g.GetProperty("rise").GetSingle(),
                g.TryGetProperty("hole", out var hole) && hole.ValueKind == JsonValueKind.Object))],
            [.. All("crossings").Select(c => (c.GetProperty("name").GetString() ?? "", c.GetProperty("kind").GetInt32(),
                I(c, "area"), I(c, "landArea"), V(c.GetProperty("at"))))],
            [.. All("volumes").Select(v => (v.GetProperty("name").GetString() ?? "", V(v.GetProperty("at")), I(v, "area"), To(v), I(v, "moves")))],
            [.. All("arrivals").Select(a => (a.GetProperty("index").GetInt32(), V(a.GetProperty("at")), I(a, "area")))],
            [.. All("doors").Select(d => (d.GetProperty("name").GetString() ?? "",
                d.GetProperty("at").ValueKind == JsonValueKind.Array ? V(d.GetProperty("at")) : (Vector3?)null, To(d)))],
            [.. All("objects").Select(o => (o.GetProperty("kind").GetString() ?? "", o.GetProperty("name").GetString() ?? "",
                V(o.GetProperty("at")), I(o, "area")))],
            [.. All("markers").Select(m => new FieldMarker(m.GetProperty("kind").GetInt32(), m.GetProperty("index").GetInt32(),
                m.GetProperty("variant").GetInt32(), m.GetProperty("x").GetSingle(), m.GetProperty("z").GetSingle(),
                m.GetProperty("ground").GetBoolean(), [.. m.GetProperty("areas").EnumerateArray().Select(a => a.GetInt32())],
                m.GetProperty("levels").GetInt32(),
                m.TryGetProperty("floor", out var floor) && floor.ValueKind == JsonValueKind.Number ? floor.GetSingle() : null,
                m.TryGetProperty("floorTop", out var top) && top.ValueKind == JsonValueKind.Number ? top.GetSingle() : null,
                B(m, "lowest")))],
            [.. All("ladders").Select(l => (l.GetProperty("id").GetInt32(), I(l, "area"), I(l, "topArea"),
                l.TryGetProperty("until", out var until) && until.ValueKind == JsonValueKind.String ? until.GetString() : null,
                !l.TryGetProperty("on", out var on) || on.ValueKind != JsonValueKind.False))]);
    }
}
