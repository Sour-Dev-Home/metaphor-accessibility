using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Metaphor.StoryFlags;

/// <summary>The world model's people (#1869): each map number's field, and each field's <c>npc</c> objects' position
/// and walkable area by record name (the first record of a name, as the world model keeps it).</summary>
public sealed class WorldPeople
{
    private readonly Dictionary<int, string> fields = [];
    private readonly Dictionary<(string Field, string Name), (double[] At, int? Area)> people = [];

    /// <summary>Reads <c>index.json</c>'s text and the field files' texts of <c>data/fields/maps</c>.</summary>
    public static WorldPeople Parse(string index, IEnumerable<string> fieldFiles)
    {
        ArgumentNullException.ThrowIfNull(fieldFiles);
        var world = new WorldPeople();
        using (var d = JsonDocument.Parse(index))
        {
            foreach (var m in d.RootElement.GetProperty("maps").EnumerateArray())
            {
                if (m.GetProperty("field").GetString() is { } field)
                {
                    world.fields[m.GetProperty("map").GetInt32()] = field;
                }
            }
        }
        foreach (var text in fieldFiles)
        {
            using var d = JsonDocument.Parse(text);
            if (!d.RootElement.TryGetProperty("fields", out var list))
            {
                continue;
            }
            foreach (var f in list.EnumerateArray())
            {
                var field = f.GetProperty("field").GetString()!;
                if (!f.TryGetProperty("objects", out var objects))
                {
                    continue;
                }
                foreach (var o in objects.EnumerateArray().Where(o => o.GetProperty("kind").GetString() == "npc"))
                {
                    var area = o.TryGetProperty("area", out var a) && a.ValueKind == JsonValueKind.Number ? a.GetInt32() : (int?)null;
                    world.people.TryAdd((field, o.GetProperty("name").GetString()!),
                        ([.. o.GetProperty("at").EnumerateArray().Select(e => e.GetDouble())], area));
                }
            }
        }
        return world;
    }

    /// <summary>The field a map number names, or null.</summary>
    public string? Field(int map) => fields.GetValueOrDefault(map);

    /// <summary>The position and walkable area of a field's <c>npc</c> record of that name, or null.</summary>
    public (double[] At, int? Area)? Person(string? field, string name) =>
        field is not null && people.TryGetValue((field, name), out var p) ? p : null;
}

/// <summary>A people table row placed: its row, position, chapters, the conditions that limit it, each listed as
/// proven or guessed, and whether talking to them opens a shop (<see cref="ShopScripts"/>).</summary>
public sealed record PlacedPerson(PersonRow Row, double[]? At, int? Area, int[]? Chapters, IReadOnlyList<string> Proven, IReadOnlyList<string> Guessed,
    bool Shop = false);

/// <summary>A follower layout record placed: its record, field, position, chapters, and proven and guessed
/// conditions.</summary>
public sealed record PlacedFollower(FollowerRow Row, string? Field, double[]? At, int? Area, int[]? Chapters, IReadOnlyList<string> Proven, IReadOnlyList<string> Guessed);

/// <summary>Everyone placed.</summary>
public sealed record Placements(IReadOnlyList<PlacedPerson> People, IReadOnlyList<PlacedFollower> Followers);

/// <summary>The <c>--people</c> run (#2191): joins the people tables and the follower layout with the world model's
/// positions and writes <c>data/people/placements.json</c>; with <c>--check</c>, whether it is current. Needs the
/// extracted files, so it runs locally, never in CI.</summary>
public static class PeopleRun
{
    /// <summary>The placements' folder, from the repository root.</summary>
    public const string Folder = "data/people";

    /// <summary>The placements file.</summary>
    public const string File = "placements.json";

    /// <summary>The file's format.</summary>
    public const int Format = 1;

    /// <summary>The follower layout under the extracted folder.</summary>
    public const string FollowerLayout = "COMMON/init/data/FollowerLayout.bin";

    private const string Source = "tools/Metaphor.StoryFlags --people, docs/findings/people-placements-static.md";

    // Story flags (0x1166 on) are numbered in story order; a flag past this isn't read as a chapter.
    private const int StoryFlagsEnd = 0x1300;

    /// <summary>Writes (or with <c>--check</c> compares) the placements; 0 done or current, 1 stale, 2 a usage error
    /// or a missing folder.</summary>
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        string? root = null;
        string outDir = Folder, maps = "data/fields/maps", chapters = "data/objectives/chapters.json";
        var check = false;
        for (var i = 1; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--check":
                    check = true;
                    break;
                case "--out" when i + 1 < args.Count:
                    outDir = args[++i];
                    break;
                case "--maps" when i + 1 < args.Count:
                    maps = args[++i];
                    break;
                case "--chapters" when i + 1 < args.Count:
                    chapters = args[++i];
                    break;
                case var a when a.StartsWith("--", StringComparison.Ordinal) || root is not null:
                    error.WriteLine(StoryFlagsCommand.Usage);
                    return 2;
                default:
                    root = args[i];
                    break;
            }
        }
        if (root is null)
        {
            error.WriteLine(StoryFlagsCommand.Usage);
            return 2;
        }
        var layout = Path.Combine(root, FollowerLayout);
        if (!Directory.Exists(Path.Combine(root, CalendarSchedule.PeopleFolder)) || !System.IO.File.Exists(layout))
        {
            error.WriteLine($"no extracted people tables or follower layout under {Path.GetFileName(Path.GetFullPath(root))}");
            return 2;
        }
        if (!System.IO.File.Exists(Path.Combine(maps, "index.json")) || !System.IO.File.Exists(chapters))
        {
            error.WriteLine("no world model index or chapter list; run from the repository root or pass --maps and --chapters");
            return 2;
        }
        var people = Directory.EnumerateFiles(Path.Combine(root, CalendarSchedule.PeopleFolder), "*.npctbl")
            .Order(StringComparer.Ordinal)
            .SelectMany(f => PeopleTable.Rows(Path.GetFileNameWithoutExtension(f), System.IO.File.ReadAllBytes(f)) ?? []).ToList();
        var followers = PeopleTable.Followers(System.IO.File.ReadAllBytes(layout));
        if (followers is null)
        {
            error.WriteLine("FollowerLayout.bin isn't in the expected shape");
            return 2;
        }
        var world = WorldPeople.Parse(System.IO.File.ReadAllText(Path.Combine(maps, "index.json")),
            Directory.EnumerateFiles(maps, "f_*.json").Order(StringComparer.Ordinal).Select(System.IO.File.ReadAllText));
        var shops = ShopScripts.Read(root);
        var placed = Place(people, followers, world, ChapterStarts(System.IO.File.ReadAllText(chapters)), shops);
        var text = Json(placed);
        output.WriteLine($"people rows {placed.People.Count}, {placed.People.Count(p => p.At is not null)} placed; " +
            $"follower records {placed.Followers.Count}, {placed.Followers.Count(f => f.At is not null)} placed; " +
            $"shop scripts {shops.Count}, shopkeeper rows {placed.People.Count(p => p.Shop)}");
        if (check)
        {
            if (Stale(outDir, text))
            {
                error.WriteLine($"stale: {File}; rerun without --check");
                return 1;
            }
            output.WriteLine("current");
            return 0;
        }
        Directory.CreateDirectory(outDir);
        System.IO.File.WriteAllText(Path.Combine(outDir, File), text, new UTF8Encoding(false));
        output.WriteLine($"wrote {File}");
        return 0;
    }

    /// <summary>Whether <see cref="File"/> under <paramref name="outDir"/> is missing or differs from
    /// <paramref name="text"/>, line ends aside.</summary>
    public static bool Stale(string outDir, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var path = Path.Combine(outDir, File);
        return !System.IO.File.Exists(path) || System.IO.File.ReadAllText(path).ReplaceLineEndings("\n") != text.ReplaceLineEndings("\n");
    }

    /// <summary>The chapters' first flags, from <c>data/objectives/chapters.json</c>'s text.</summary>
    public static IReadOnlyList<int> ChapterStarts(string chapters)
    {
        using var d = JsonDocument.Parse(chapters);
        return [.. d.RootElement.GetProperty("chapters").EnumerateArray()
            .Select(c => int.Parse(c.GetProperty("starts").GetString()![2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture))];
    }

    /// <summary>Places every row and record by the world model, with <paramref name="starts"/> the chapters' first
    /// flags in chapter order, and marks the rows <paramref name="shops"/> (<see cref="ShopScripts.Read"/>) says open a
    /// shop.</summary>
    public static Placements Place(IReadOnlyList<PersonRow> people, IReadOnlyList<FollowerRow> followers, WorldPeople world, IReadOnlyList<int> starts,
        IReadOnlyDictionary<string, IReadOnlySet<string>>? shops = null)
    {
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(followers);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(starts);
        var placedPeople = people.Select(p =>
        {
            var spot = world.Person(p.Field, p.Name);
            var chapters = Chapters(p.From is { } f ? [f] : [], p.Until is { } u ? [u] : [], starts);
            List<string> proven = [], guessed = [];
            Add(proven, "at", spot is not null);
            Add(proven, "slots", p.DayNight != "11");
            Add(proven, "weekdays", p.Weekdays != "11111");
            Add(proven, "weather", p.Weather != "1111");
            Add(proven, "hidden", p.Hidden.Count > 0);
            Add(proven, "days", p.Days is not null);
            Add(proven, "hiddenDays", p.HiddenDays.Count > 0);
            // 0x5a3450 tests the holiday mode against 0x72ac80, whose value IsCalendarHoliday (0x90b050) returns
            // (docs/findings/people-placements-static.md, #2249). The from and until pair goes through a jump into
            // .text1, so it stays guessed, as do the chapters taken from it.
            Add(proven, "holiday", p.Holiday != 0);
            Add(guessed, "from", p.From is not null);
            Add(guessed, "until", p.Until is not null);
            Add(guessed, "chapters", chapters is not null);
            return new PlacedPerson(p, spot?.At, spot?.Area, chapters, proven, guessed, shops is not null && ShopScripts.Opens(p, shops));
        }).ToList();
        var placedFollowers = followers.Select(f =>
        {
            var field = world.Field(f.Map);
            var spot = world.Person(field, f.Name);
            var chapters = Chapters(f.From, f.Until, starts);
            List<string> proven = [], guessed = [];
            Add(proven, "map", field is not null);
            Add(proven, "at", spot is not null);
            Add(guessed, "from", f.From.Count > 0);
            Add(guessed, "until", f.Until.Count > 0);
            Add(guessed, "slots", f.Slots.Count != CalendarSlots.Names.Count);
            Add(guessed, "weekdays", f.Weekdays != "11111");
            Add(guessed, "chapters", chapters is not null);
            return new PlacedFollower(f, field, spot?.At, spot?.Area, chapters, proven, guessed);
        }).ToList();
        return new(placedPeople, placedFollowers);
    }

    /// <summary>The placements file's text: format, build, source, then a line per person and per follower record.</summary>
    public static string Json(Placements placed)
    {
        ArgumentNullException.ThrowIfNull(placed);
        var text = new StringBuilder("{\n");
        text.Append("  \"format\": ").Append(Int(Format)).Append(",\n");
        text.Append("  \"build\": ").Append(Str(RowWriter.Build)).Append(",\n");
        text.Append("  \"source\": ").Append(Str(Source)).Append(",\n");
        Lines(text, "people", placed.People, p =>
            $"{{\"field\": {Str(p.Row.Field)}, \"row\": {Int(p.Row.Row)}, \"name\": {Str(p.Row.Name)}, " +
            $"\"messages\": {Str(p.Row.Script)}, \"talkScript\": {Str(p.Row.Code)}, \"function\": {Str(p.Row.Function)}, " +
            $"\"at\": {Vec(p.At)}, \"area\": {Num(p.Area)}, " +
            $"\"from\": {Hex(p.Row.From)}, \"until\": {Hex(p.Row.Until)}, \"chapters\": {Ints(p.Chapters)}, " +
            $"\"slots\": {Strs(p.Row.Slots)}, \"weekdays\": {Str(p.Row.Weekdays)}, \"weather\": {Str(p.Row.Weather)}, " +
            $"\"hidden\": {Pairs(p.Row.Hidden, Hex)}, \"days\": {(p.Row.Days is { } d ? Pairs([d], Num)[1..^1] : "null")}, " +
            $"\"hiddenDays\": {Pairs(p.Row.HiddenDays, Num)}, \"holiday\": {Int(p.Row.Holiday)}, \"shop\": {(p.Shop ? "true" : "false")}, " +
            $"\"proven\": {Strs(p.Proven)}, \"guessed\": {Strs(p.Guessed)}}}");
        text.Append(",\n");
        Lines(text, "followers", placed.Followers, f =>
            $"{{\"group\": {Int(f.Row.Group)}, \"index\": {Int(f.Row.Index)}, \"npc\": {Int(f.Row.Npc)}, \"map\": {Int(f.Row.Map)}, " +
            $"\"field\": {(f.Field is { } fd ? Str(fd) : "null")}, \"name\": {Str(f.Row.Name)}, \"script\": {Str(f.Row.Script)}, " +
            $"\"function\": {Str(f.Row.Function)}, \"at\": {Vec(f.At)}, \"area\": {Num(f.Area)}, " +
            $"\"from\": {Strs(f.Row.From.Select(x => Hex(x)[1..^1]))}, \"until\": {Strs(f.Row.Until.Select(x => Hex(x)[1..^1]))}, " +
            $"\"chapters\": {Ints(f.Chapters)}, \"slots\": {Strs(f.Row.Slots)}, \"weekdays\": {Str(f.Row.Weekdays)}, " +
            $"\"extra\": {Str(f.Row.Extra)}, \"unread\": {Str(f.Row.Unread)}, " +
            $"\"proven\": {Strs(f.Proven)}, \"guessed\": {Strs(f.Guessed)}}}");
        text.Append("\n}\n");
        return text.ToString();
    }

    // The chapters a person may stand in, by the story order of their flags: from the chapter of the latest "from"
    // flag to the chapter of the earliest "until" flag; null when no flag is a story flag.
    private static int[]? Chapters(IReadOnlyList<int> from, IReadOnlyList<int> until, IReadOnlyList<int> starts)
    {
        int? Of(int flag) => flag >= starts[0] && flag < StoryFlagsEnd ? starts.Count(s => s <= flag) : null;
        var first = from.Select(Of).Where(c => c is not null).Max();
        var last = until.Select(Of).Where(c => c is not null).Min();
        return first is null && last is null ? null : [first ?? 1, last ?? starts.Count];
    }

    private static void Add(List<string> list, string name, bool when)
    {
        if (when)
        {
            list.Add(name);
        }
    }

    private static void Lines<T>(StringBuilder text, string key, IReadOnlyList<T> items, Func<T, string> line)
    {
        text.Append("  \"").Append(key).Append("\": [");
        for (var i = 0; i < items.Count; i++)
        {
            text.Append(i == 0 ? "\n    " : ",\n    ").Append(line(items[i]));
        }
        text.Append(items.Count == 0 ? "]" : "\n  ]");
    }

    private static string Pairs(IEnumerable<(int? A, int? B)> pairs, Func<int?, string> value) =>
        "[" + string.Join(", ", pairs.Select(p => $"[{value(p.A)}, {value(p.B)}]")) + "]";

    private static string Vec(double[]? v) =>
        v is null ? "null" : "[" + string.Join(", ", v.Select(x => x.ToString("0.0##", CultureInfo.InvariantCulture))) + "]";

    private static string Ints(int[]? v) => v is null ? "null" : "[" + string.Join(", ", v.Select(Int)) + "]";

    private static string Str(string s) => JsonSerializer.Serialize(s);

    private static string Strs(IEnumerable<string> items) => "[" + string.Join(", ", items.Select(Str)) + "]";

    private static string Int(int i) => i.ToString(CultureInfo.InvariantCulture);

    private static string Num(int? i) => i is { } v ? Int(v) : "null";

    private static string Hex(int? flag) => flag is { } f ? Str($"0x{f.ToString("x", CultureInfo.InvariantCulture)}") : "null";
}
