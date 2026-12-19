using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Metaphor.FieldGeometry;

/// <summary>How one hand-made point or count compares with the world model: what it is, the field, whether it agrees,
/// and the detail (the nearest feature and its distance, or the two counts).</summary>
public sealed record ScoreLine(string What, string Field, bool Agrees, string Detail)
{
    /// <summary>The line the run prints.</summary>
    public override string ToString() => $"{(Agrees ? "agree" : "differ")} {What} {Field}: {Detail}";
}

/// <summary>The chapter score (#1869 item 4, docs/findings/world-model-chapter1-score-static.md): how far the world
/// model agrees with what people placed by hand. Each waypoint of <c>data/objectives/waypoints.json</c> (the F9 points
/// logged in game, and the drafts) agrees when a model feature (an object, door, volume or arrival) stands within
/// <see cref="Reach"/> of it across the ground; each chest, pickup, door or exit count an area description states
/// agrees when the model's count is the same (its exits are the volumes with a destination). Reads only the
/// repository's JSON.
/// </summary>
public static partial class ChapterScore
{
    /// <summary>How near across the ground a model feature must stand to explain a waypoint, in field units.</summary>
    public const float Reach = 300;

    /// <summary>A line for every waypoint of <paramref name="waypoints"/> (waypoints.json, all of it: its rows are the
    /// chapter's objectives so far), then one for each count the chapter's maps in <paramref name="descriptions"/>
    /// (area-descriptions.json) state, with <paramref name="read"/> a field's model file by name.</summary>
    public static IReadOnlyList<ScoreLine> Run(int chapter, string descriptions, string waypoints,
        Func<string, string?> read)
    {
        ArgumentNullException.ThrowIfNull(descriptions);
        ArgumentNullException.ThrowIfNull(waypoints);
        ArgumentNullException.ThrowIfNull(read);
        var places = new List<(string Field, string Text)>();
        using (var document = JsonDocument.Parse(descriptions))
        {
            foreach (var c in document.RootElement.GetProperty("chapters").EnumerateArray()
                .Where(c => c.GetProperty("chapter").GetInt32() == chapter))
            {
                places.AddRange(c.GetProperty("maps").EnumerateArray().Select(m =>
                    (m.GetProperty("field").GetString() ?? "", m.GetProperty("description").GetString() ?? "")));
            }
        }
        var cache = new Dictionary<string, Model?>(StringComparer.Ordinal);
        Model? Load(string name)
        {
            if (!cache.TryGetValue(name, out var model))
            {
                cache[name] = model = read(name) is { } json ? Model.Parse(json) : null;
            }
            return model;
        }

        var lines = new List<ScoreLine>();
        using (var document = JsonDocument.Parse(waypoints))
        {
            foreach (var w in document.RootElement.GetProperty("waypoints").EnumerateArray())
            {
                var field = w.GetProperty("field").GetString() ?? "";
                var draft = w.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True;
                var what = draft ? "draft" : "f9";
                var (x, z) = (w.GetProperty("x").GetSingle(), w.GetProperty("z").GetSingle());
                if (Load(field) is not { } model)
                {
                    lines.Add(new(what, field, false, "no model file"));
                    continue;
                }
                var nearest = model.Features.Select(f => (f.Label, Distance: MathF.Sqrt(
                    ((f.X - x) * (f.X - x)) + ((f.Z - z) * (f.Z - z))))).OrderBy(f => f.Distance).FirstOrDefault();
                lines.Add(nearest.Label is null
                    ? new(what, field, false, $"({Num(x)}, {Num(z)}) has no feature in the model")
                    : new(what, field, nearest.Distance <= Reach,
                        $"({Num(x)}, {Num(z)}) nearest {nearest.Label} at {Num(nearest.Distance)}"));
            }
        }
        foreach (var (field, text) in places)
        {
            var model = Load(field);
            var counts = Counts(text);
            // A description that states its chests apart ("Three chests, seven pickups") means the gather points by
            // its pickups; otherwise pickups are both.
            var chestsApart = counts.Any(c => c.Thing == "chests");
            foreach (var (thing, count) in counts)
            {
                var modelCount = model is null ? (int?)null : thing switch
                {
                    "chests" => model.Chests,
                    "pickups" => chestsApart ? model.Pickups - model.Chests : model.Pickups,
                    "exits" => model.Exits,
                    _ => model.Doors,
                };
                lines.Add(new(thing, field, modelCount == count,
                    $"described {Int(count)}, model {(modelCount is { } n ? Int(n) : "none")}"));
            }
        }
        return lines;
    }

    /// <summary>The <c>--chapter-score &lt;n&gt;</c> run from the repository <paramref name="root"/>: each line, then a
    /// total per kind of line; 0 done, 2 a usage error.</summary>
    public static int RunFiles(IReadOnlyList<string> args, string root, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (args is not [var number] ||
            !int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var chapter))
        {
            error.WriteLine("usage: field-geometry --chapter-score <chapter>, from the repository root " +
                "(every waypoint is scored, as waypoints.json names no chapter)");
            return 2;
        }
        var folder = Path.Combine(root, WorldModel.Folder);
        var lines = Run(chapter, File.ReadAllText(Path.Combine(root, "data", "fields", "area-descriptions.json")),
            File.ReadAllText(Path.Combine(root, "data", "objectives", "waypoints.json")),
            name => File.Exists(Path.Combine(folder, WorldModel.FileName(name)))
                ? File.ReadAllText(Path.Combine(folder, WorldModel.FileName(name)))
                : null);
        foreach (var line in lines)
        {
            output.WriteLine(line);
        }
        foreach (var kind in lines.GroupBy(l => l.What).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"score {kind.Key}: {kind.Count(l => l.Agrees)} of {kind.Count()}"));
        }
        return 0;
    }

    /// <summary>The chest, pickup, door and exit counts <paramref name="text"/> states: "Eight pickups", "one pickup",
    /// "Three chests", "No doors or pickups", "Nothing to pick up", "One door", "Eight crossing points", "The only
    /// exit". A thing it doesn't count
    /// isn't listed.</summary>
    public static IReadOnlyList<(string Thing, int Count)> Counts(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var found = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (Match m in CountWords().Matches(text))
        {
            if (Number(m.Groups["n"].Value) is { } n)
            {
                var word = m.Groups["t"].Value;
                var thing = word.StartsWith("door", StringComparison.OrdinalIgnoreCase) ? "doors"
                    : word.StartsWith("pickup", StringComparison.OrdinalIgnoreCase) ? "pickups"
                    : word.StartsWith("chest", StringComparison.OrdinalIgnoreCase) ? "chests"
                    : "exits";
                found.TryAdd(thing, n);
            }
        }
        foreach (Match m in NoneOf().Matches(text))
        {
            foreach (var thing in Things.Where(t => m.Value.Contains(t[..^1], StringComparison.OrdinalIgnoreCase)))
            {
                found.TryAdd(thing, 0);
            }
        }
        if (OnlyExit().IsMatch(text))
        {
            found.TryAdd("exits", 1);
        }
        if (text.Contains("Nothing to pick up", StringComparison.OrdinalIgnoreCase))
        {
            found.TryAdd("pickups", 0);
        }
        return [.. found.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => (f.Key, f.Value))];
    }

    private static readonly string[] Words = ["zero", "one", "two", "three", "four", "five", "six", "seven", "eight",
        "nine", "ten"];

    private static readonly string[] Things = ["chests", "doors", "exits", "pickups"];

    private static int? Number(string word) =>
        Array.IndexOf(Words, word.ToLowerInvariant()) is var at and >= 0 ? at
        : int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n
        : null;

    // Not after a hyphen or a letter, so "Twenty-two pickups" isn't read as two.
    [GeneratedRegex(@"(?<![-\w])(?<n>one|two|three|four|five|six|seven|eight|nine|ten|\d+)\s+(?<t>pickups?|chests?|doors?|exits?|crossing\s+points?)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex CountWords();

    [GeneratedRegex(@"\bNo\s+(?:[a-z]+,\s+)*(?:chests|doors|pickups|exits)(?:\s+or\s+(?:chests|doors|pickups|exits))?",
        RegexOptions.IgnoreCase)]
    private static partial Regex NoneOf();

    // "The only exit", not "not the only exit" or "the only exits".
    [GeneratedRegex(@"(?<!\bnot\s)\bthe\s+only\s+exit\b", RegexOptions.IgnoreCase)]
    private static partial Regex OnlyExit();

    private static string Num(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

    // A field file's features with a place, and its pickup (chests included), chest, door and exit counts.
    internal sealed record Model(IReadOnlyList<(string Label, float X, float Z)> Features, int Pickups, int Chests,
        int Doors, int Exits)
    {
        public static Model Parse(string json)
        {
            using var document = JsonDocument.Parse(json);
            var f = document.RootElement.GetProperty("fields")[0];
            var features = new List<(string, float, float)>();
            void Add(string list, Func<JsonElement, string> label)
            {
                if (!f.TryGetProperty(list, out var items))
                {
                    return;
                }
                foreach (var item in items.EnumerateArray())
                {
                    if (item.TryGetProperty("at", out var at) && at.ValueKind == JsonValueKind.Array)
                    {
                        features.Add((label(item), at[0].GetSingle(), at[2].GetSingle()));
                    }
                }
            }
            Add("objects", o => $"{o.GetProperty("kind").GetString()} {o.GetProperty("name").GetString()}");
            Add("doors", d => $"door {d.GetProperty("name").GetString()}");
            Add("volumes", v => $"volume {v.GetProperty("name").GetString()}");
            Add("arrivals", a => $"arrival {a.GetProperty("index").GetInt32()}");
            var objects = f.TryGetProperty("objects", out var o) ? o.EnumerateArray().ToList() : [];
            var pickups = objects.Count(x => x.GetProperty("kind").GetString() is PlacedObjects.Gather or PlacedObjects.Chest);
            var chests = objects.Count(x => x.GetProperty("kind").GetString() is PlacedObjects.Chest);
            var doors = f.TryGetProperty("doors", out var d) ? d.GetArrayLength() : 0;
            var exits = f.TryGetProperty("volumes", out var v)
                ? v.EnumerateArray().Count(x => x.TryGetProperty("to", out var to) && to.ValueKind == JsonValueKind.Object)
                : 0;
            return new(features, pickups, chests, doors, exits);
        }
    }
}
