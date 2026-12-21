using System.Globalization;
using System.Text;
using System.Text.Json;
using Metaphor.Core.Battle;
using Metaphor.Core.Navigation;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>Writes, or with <c>--check</c> compares, the quests and bounties (#2194) at <see cref="DataPath"/>, from the
/// archive's tables and scripts, the world model's files and the chapter list.</summary>
public static class QuestsRun
{
    /// <summary>Where the file goes, from the repository root.</summary>
    public const string DataPath = "data/quests/quests.json";

    /// <summary>The chapter list: each chapter's objective rows.</summary>
    public const string ChaptersPath = "data/objectives/chapters.json";

    /// <summary>The objective rows: each row's starting flag.</summary>
    public const string RowsPath = "data/objectives/row-setters.json";

    /// <summary>The people's placements, for where each ride's person is talked to (#2440).</summary>
    public const string PlacementsPath = "data/people/placements.json";

    /// <summary>The travel network's files, one per region.</summary>
    public const string TravelFolder = "data/travel";

    /// <summary>The usage line.</summary>
    public const string Usage = "usage: field-geometry --quests <cpk> [--check]";

    private const string ClerkPath = "COMMON/field/source/script/npc/" + QuestTurnIns.ClerkScript + ".cnut";

    private const string Regenerate = "dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --quests base.cpk";

    /// <summary>Runs from <paramref name="root"/> with archive reads through <paramref name="read"/> and the archive's
    /// script paths <paramref name="scripts"/>; 0 written or current, 1 stale or a table or file couldn't be read, 2 a
    /// usage error.</summary>
    public static int Run(IReadOnlyList<string> args, Func<string, byte[]?> read, IReadOnlyCollection<string> scripts, string root,
        TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        var check = args.Count == 1 && args[0] == "--check";
        if (args.Count > 1 || (args.Count == 1 && !check))
        {
            error.WriteLine(Usage);
            return 2;
        }
        if (!File.Exists(Path.Combine(root, ChaptersPath)) || !File.Exists(Path.Combine(root, RowsPath)) ||
            !File.Exists(Path.Combine(root, PlacementsPath)) || !File.Exists(Path.Combine(root, WorldCheckRun.ReleasedList)))
        {
            error.WriteLine($"run from the repository root: {ChaptersPath}, {RowsPath}, {PlacementsPath} and {WorldCheckRun.ReleasedList} are needed");
            return 1;
        }
        if (read(QuestTable.Path) is not { } questBytes || QuestTable.Parse(questBytes) is not { } records ||
            read(BountyCounterTable.Path) is not { } counterBytes || BountyCounterTable.Parse(counterBytes) is not { } counter ||
            read(QuestNpcLayout.Path) is not { } peopleBytes || QuestNpcLayout.Parse(peopleBytes) is not { } people ||
            read(NavMapFiles.ArchivePath) is not { } mapBytes || NavMapFiles.Parse(mapBytes) is not { } maps ||
            read(EncounterTable.Path) is not { } encounterBytes || EncounterTable.Parse(encounterBytes) is not { } encounters ||
            read(EnemyPlacementTable.Path) is not { } placementBytes || EnemyPlacementTable.Parse(placementBytes) is not { } placements ||
            read(ChestTable.Path) is not { } chestBytes || ChestTable.Parse(chestBytes) is not { } chests)
        {
            error.WriteLine("a quest, bounty, quest people, map, enemy, enemy placement or chest table couldn't be read from the archive");
            return 1;
        }
        var worlds = new Dictionary<string, JsonElement?>(StringComparer.Ordinal);
        JsonElement? World(string field)
        {
            if (!worlds.TryGetValue(field, out var world))
            {
                var path = Path.Combine(root, DungeonMechanismsRun.MapsFolder, field + ".json");
                world = File.Exists(path) ? Entry(File.ReadAllText(path), field) : null;
                worlds[field] = world;
            }
            return world;
        }
        string? FieldOf(int map) => maps.FileOf(map) is { } f ? MapIconPoints.FieldName(f.A, f.B) : null;
        var chapterOf = Chapters(File.ReadAllText(Path.Combine(root, ChaptersPath)), File.ReadAllText(Path.Combine(root, RowsPath)));
        var sites = QuestSites.Find(scripts, read, World);
        var joins = new QuestJoins(FieldOf, World,
            enemy => [.. encounters.Where(e => e.Enemies.Contains(enemy)).Select(e => e.Id)],
            flag => chapterOf.TryGetValue(flag, out var c) ? c : null, Travel(Path.Combine(root, TravelFolder)),
            new QuestPlaceTables(WorldFields(Path.Combine(root, DungeonMechanismsRun.MapsFolder)), placements, chests));
        var quests = Quests.Build(records, counter, people, sites, joins, QuestScripts.Read(scripts, read), QuestPlaces.Read(scripts, read));
        // What joins the quests' people beyond the navmesh, and the boss doors (#2428): talk volumes for the givers'
        // NpcIDs, rides into the fields their ends stand on and, for the objective key's ferries (#2440), into the
        // released fields, with where each ride's person is talked to.
        var ends = quests.SelectMany(q => q.People.Select(p => p.Field).Concat((q.Places ?? []).Select(p => p.Field))
            .Concat(q.Sites.Select(s => s.Field)).Append(q.Destination)).OfType<string>().ToHashSet(StringComparer.Ordinal);
        ends.UnionWith(WorldCheckRun.Released(root));
        var links = QuestReachLinks.Read(scripts, read, World, FieldOf,
            quests.Select(q => q.Record.Npc).OfType<int>().ToHashSet(), ends);
        // A talk volume whose centre is off the walk data is boarded at the walkable ground inside it (#2440).
        var graphs = new Dictionary<string, WalkGraph?>(StringComparer.Ordinal);
        WalkGraph? Graph(string field)
        {
            if (!graphs.TryGetValue(field, out var graph))
            {
                graph = MapIconPoints.FileOf(field) is { } file && read(FieldGeometryBuilder.NavPath(file.A, file.B)) is { } nav &&
                    NavMeshFile.Parse(nav) is { } mesh ? new WalkGraph(mesh) : null;
                graphs[field] = graph;
            }
            return graph;
        }
        var boardings = QuestReachLinks.Boardings(File.ReadAllText(Path.Combine(root, PlacementsPath)), World, links.Landings,
            (field, box) => Graph(field) is { } graph ? QuestReachLinks.StandingPoint(graph, box) : null);
        // Where quests with no boss door of their own end on their floors (#2434), and the turn-ins the report calls
        // don't give, with the bounty clerks (#2435).
        var floorEnds = QuestFloorEnds.Read(scripts, read, World, Floors(quests, WorldFields(Path.Combine(root, DungeonMechanismsRun.MapsFolder))),
            placements, chests);
        var clerkScript = read(ClerkPath) is { } clerkBytes ? SquirrelScript.Read(clerkBytes) : null;
        var tail = QuestFloorEnds.Write(floorEnds) + QuestTurnIns.Write(QuestTurnIns.Read(scripts, read, quests),
            QuestTurnIns.Clerks(File.ReadAllText(Path.Combine(root, PlacementsPath)), clerkScript));
        var json = Quests.Write(quests, joins, (links.Talks, links.Landings, links.BossDoors, boardings), tail);
        var dataPath = Path.Combine(root, DataPath);
        if (check)
        {
            if (!File.Exists(dataPath) || File.ReadAllText(dataPath).ReplaceLineEndings("\n") != json)
            {
                error.WriteLine($"{DataPath} is stale: run `{Regenerate}`");
                return 1;
            }
            output.WriteLine($"{DataPath} is current");
            return 0;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(dataPath)!);
        File.WriteAllText(dataPath, json, new UTF8Encoding(false));
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"wrote {DataPath}: {quests.Count} quests, {quests.Count(q => q.Kind == "bounty")} bounties, " +
            $"{quests.Count(q => q.Proof == "proven")} targets proven, {quests.Count(q => q.Chapter is not null)} with a chapter, " +
            $"{quests.Count(q => q.Loop?.Accepts.Count > 0)} with an accept, {quests.Count(q => q.Loop is { } l && (l.Ready.Count > 0 || l.TurnIns.Count > 0))} with an end, " +
            $"{quests.Count(q => q.Places?.Count > 0)} targets placed from their scripts ({quests.Count(q => q.Places is { Count: > 0 } p && p.All(x => x.Evidence == QuestPlaces.Arrival))} by an arrival only), " +
            $"{quests.Count(q => q.Unplaced is not null)} left unplaced"));
        return 0;
    }

    /// <summary>Each objective row's starting flag mapped to the chapter holding that row, from the chapter list's and
    /// the row file's JSON.</summary>
    public static IReadOnlyDictionary<int, int> Chapters(string chaptersJson, string rowsJson)
    {
        using var chapters = JsonDocument.Parse(chaptersJson);
        using var rows = JsonDocument.Parse(rowsJson);
        var byRow = new Dictionary<int, int>();
        foreach (var c in chapters.RootElement.GetProperty("chapters").EnumerateArray())
        {
            var range = c.GetProperty("rows");
            for (var r = range[0].GetInt32(); r <= range[1].GetInt32(); r++)
            {
                byRow[r] = c.GetProperty("chapter").GetInt32();
            }
        }
        var byFlag = new Dictionary<int, int>();
        foreach (var row in rows.RootElement.GetProperty("rows").EnumerateArray())
        {
            if (row.GetProperty("starts").GetString() is { } starts && byRow.TryGetValue(row.GetProperty("row").GetInt32(), out var chapter))
            {
                byFlag.TryAdd(int.Parse(starts[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture), chapter);
            }
        }
        return byFlag;
    }

    /// <summary>Every travel destination with a script, map and field in the region files under
    /// <paramref name="folder"/> (none when it is missing), in file and row order.</summary>
    public static IReadOnlyList<(QuestTravel Travel, int Map, string Field)> Travel(string folder)
    {
        var destinations = new List<(QuestTravel, int, string)>();
        if (!Directory.Exists(folder))
        {
            return destinations;
        }
        foreach (var file in Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            if (!doc.RootElement.TryGetProperty("destinations", out var list))
            {
                continue;
            }
            var region = Path.GetFileNameWithoutExtension(file);
            foreach (var d in list.EnumerateArray())
            {
                if (d.TryGetProperty("script", out var script) && script.GetString() is { } name &&
                    d.TryGetProperty("field", out var field) && field.GetString() is { } f)
                {
                    destinations.Add((new(region, d.GetProperty("id").GetInt32(), name), d.GetProperty("map").GetInt32(), f));
                }
            }
        }
        return destinations;
    }

    /// <summary>Each side-dungeon floor among <paramref name="fields"/> with the quests whose target is its dungeon's
    /// entrance: a floor is another field of the entrance's group whose number shares its tens (f_0178_041's is
    /// f_0178_042), as <see cref="SideDungeonGuide"/> takes a dungeon.</summary>
    public static IReadOnlyDictionary<string, IReadOnlySet<int>> Floors(IReadOnlyList<Quest> quests, IReadOnlyList<string> fields)
    {
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(fields);
        var floors = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
        foreach (var q in quests)
        {
            if (q.Destination is not { } entrance || MapIconPoints.FileOf(entrance) is not { } at || !SideDungeons.Holds(at.A))
            {
                continue;
            }
            foreach (var floor in fields.Where(f => f != entrance && MapIconPoints.FileOf(f) is { } other && other.A == at.A && other.B / 10 == at.B / 10))
            {
                (floors.TryGetValue(floor, out var ids) ? ids : floors[floor] = []).Add(q.Record.Id);
            }
        }
        return floors.ToDictionary(pair => pair.Key, pair => (IReadOnlySet<int>)pair.Value, StringComparer.Ordinal);
    }

    // The fields with a world model file in the folder, by name.
    private static IReadOnlyList<string> WorldFields(string folder) => Directory.Exists(folder)
        ? [.. Directory.EnumerateFiles(folder, "f_*.json").Select(f => Path.GetFileNameWithoutExtension(f)!).Order(StringComparer.Ordinal)]
        : [];

    // The world model file's entry for the field.
    private static JsonElement? Entry(string json, string field)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("fields").EnumerateArray()
            .Where(f => f.GetProperty("field").GetString() == field).Select(f => (JsonElement?)f.Clone()).FirstOrDefault();
    }
}
