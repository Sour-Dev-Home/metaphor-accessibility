using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Metaphor.FieldGeometry;

/// <summary>Where one end of a quest (its giver or its target) is, as the walk data sees it: the field, a
/// <see cref="GuidanceQuests"/> status, what decided it, whether the field is in the mod's released list, and for a
/// target placed from its scripts (#2426) the kind of evidence (<see cref="QuestPlaces"/>).</summary>
public sealed record QuestEnd(string? Field, string Status, string Detail, bool Released, string? Evidence = null);

/// <summary>One quest's loop as the walk data sees it (#2241): its giver, the travel destination to its target, its
/// target, and who it is turned in to.</summary>
public sealed record QuestReach(int Quest, string Kind, int? Chapter, bool Dungeon, QuestEnd Giver, string? Travel,
    bool? TravelReleased, QuestEnd Target, string TurnIn);

/// <summary>The guidance report's quest check (#2241, docs/findings/side-quests-static.md): whether each quest's giver
/// and target, from <c>data/quests/quests.json</c>, stand where the walk data reaches. A place is reached when its field
/// has a world model file with a navmesh, the field is reached by exits (volumes and doors) from a travel destination's
/// or a fast-travel point's field (<c>data/travel</c>) or a lift's maps, and the place stands on the main floor's group of walkable areas, or on another group
/// something may join (<see cref="GuidanceIslands.Joins"/>, or a person's ride onto an arrival there). A giver also
/// stands at each talk volume for their NpcID (#2428, <see cref="QuestReachLinks"/>). A person's area is the world model's for that name; any
/// other place's, and a person's the world model puts on no area (a clerk behind a counter is talked to across it), is
/// the smallest area box holding it with the waypoint check's margins (a judgement). The best of a quest end's places
/// counts. A flag is a place to look, not a proven fault.</summary>
internal static class GuidanceQuests
{
    /// <summary>On the main floor.</summary>
    public const string Reachable = "reachable";

    /// <summary>On another group of areas that something may join.</summary>
    public const string Joined = "joined";

    /// <summary>On another group of areas with nothing found to join it.</summary>
    public const string Island = "island";

    /// <summary>Not over any walkable area.</summary>
    public const string OffGround = "off-ground";

    /// <summary>On a field no exit leads to from a travel destination.</summary>
    public const string CutOff = "cut-off";

    /// <summary>On a field whose file has no navmesh.</summary>
    public const string NoGround = "no-ground";

    /// <summary>On a field with no world model file.</summary>
    public const string NoFile = "no-file";

    /// <summary>On a known field with no position in the files.</summary>
    public const string Unplaced = "unplaced";

    /// <summary>The target is placed only by the field's arrival point (evidence <c>arrival</c>, #2426): where the player
    /// lands, not where the thing is, so it counts as neither placed nor reachable. Listed apart, with its own count.</summary>
    public const string ArrivalOnly = "arrival-only";

    /// <summary>A field or event script starts the quest, with no person to talk to.</summary>
    public const string Scripted = "script";

    /// <summary>A follower gives the quest: no place of its own.</summary>
    public const string Follower = "follower";

    /// <summary>Nothing in the files names a place.</summary>
    public const string None = "none";

    /// <summary>The statuses that mean the walk data can't reach the place, flagged in the report.</summary>
    public static IReadOnlySet<string> Flagged { get; } =
        new HashSet<string>(StringComparer.Ordinal) { Island, OffGround, CutOff, NoGround, NoFile, Unplaced };

    // Best first: a quest end with several places counts by the best.
    internal static readonly string[] Order = [Reachable, Joined, Island, OffGround, CutOff, NoGround, NoFile, Unplaced, ArrivalOnly, Scripted, Follower, None];

    /// <summary>Each quest in <paramref name="questsJson"/> (none when null), over the parsed fields, the dungeon
    /// mechanisms, the travel files (<paramref name="travel"/>, each file's text by its name, which is the region the
    /// quests file names), the released
    /// fields' list and the world model files' text (<paramref name="models"/>, for a clerk found by its script).</summary>
    public static IReadOnlyList<QuestReach> Find(string? questsJson, IReadOnlyDictionary<string, GuidanceField> fields,
        IReadOnlyDictionary<string, IReadOnlyList<GuidanceMechanism>> mechanisms, IReadOnlyDictionary<string, string> travel, string? released,
        IReadOnlyDictionary<string, string> models)
    {
        if (questsJson is null)
        {
            return [];
        }
        var releasedFields = (released ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(l => !l.StartsWith('#')).ToHashSet(StringComparer.Ordinal);
        var (destinations, points) = Destinations(travel);
        var reached = Reached(fields, mechanisms, destinations.Values.Select(d => d.Field).Concat(points));
        var dungeons = GuidanceChains.DungeonPrefixes(fields.Values);
        using var doc = JsonDocument.Parse(questsJson);
        // #2428: the talk volumes a person behind a counter is spoken to through, and people's rides into a field.
        var talks = Array(doc.RootElement, "talks").Select(t => (Field: t.GetProperty("field").GetString()!,
            Volume: t.GetProperty("volume").GetString()!, Npc: t.GetProperty("npc").GetInt32())).ToList();
        var landings = Array(doc.RootElement, "landings").Select(l => new QuestLanding(l.GetProperty("field").GetString()!,
            l.GetProperty("position").GetInt32(), $"{l.GetProperty("script").GetString()} {l.GetProperty("function").GetString()}")).ToList();
        var found = new List<QuestReach>();
        foreach (var q in doc.RootElement.GetProperty("quests").EnumerateArray())
        {
            var id = q.GetProperty("id").GetInt32();
            var giver = q.GetProperty("giver");
            var target = q.GetProperty("target");
            QuestEnd At(string field, Vector3? at, string? name, string what) =>
                Place(field, at, name, what, fields, mechanisms, reached, releasedFields, landings);
            // The giver: the giver rows and the talk volumes for its NpcID on their fields (#2428), else the people
            // whose script accepts it (the bounty clerk), else a follower.
            var giverPeople = Array(giver, "people");
            var giverEnds = giverPeople.SelectMany(p => People(p, At)).ToList();
            if (giver.GetProperty("npc").ValueKind == JsonValueKind.Number)
            {
                giverEnds.AddRange(TalkVolumes(giver.GetProperty("npc").GetInt32(), giverPeople, talks, fields, At));
            }
            var accepts = (q.TryGetProperty("starts", out var starts) ? Array(starts, "accept") : []).Select(s => s.GetProperty("script").GetString() ?? "").ToList();
            if (giverEnds.Count == 0)
            {
                var scripts = accepts.Where(s => s.StartsWith("npc/", StringComparison.Ordinal)).Select(s => s[4..]).ToHashSet(StringComparer.Ordinal);
                giverEnds.AddRange(ScriptedPeople(models, scripts).Select(p => At(p.Field, p.At, p.Name, $"person {p.Name}")));
            }
            var giverEnd = giverEnds.Count > 0 ? Best(giverEnds)
                : giver.GetProperty("follower").ValueKind == JsonValueKind.Number ? new(null, Follower, "a follower gives it", false)
                : accepts.FirstOrDefault(s => !s.StartsWith("npc/", StringComparison.Ordinal)) is { } script
                    ? new(FieldOfScript(script), Scripted, $"script {script}", FieldOfScript(script) is { } sf && releasedFields.Contains(sf))
                : new(null, None, "no giver in the files", false);
            // The target: the proven sites with a place, the target people and the places found from its scripts
            // (#2426), else the fields that name it.
            var sites = Array(target, "sites").Where(s => s.GetProperty("to").ValueKind == JsonValueKind.Null).ToList();
            var targetEnds = sites.Where(s => s.GetProperty("at").ValueKind == JsonValueKind.Array)
                .Select(s => At(s.GetProperty("field").GetString()!, Vec(s.GetProperty("at")), null,
                    $"site {s.GetProperty("script").GetString()} {s.GetProperty("function").GetString()}"))
                .Concat(Array(target, "people").SelectMany(p => People(p, At)))
                .Concat(Array(target, "places").Select(p => FoundPlace(p, At)))
                .ToList();
            if (targetEnds.Count == 0)
            {
                var named = sites.Select(s => s.GetProperty("field").GetString()!).Distinct(StringComparer.Ordinal).ToList();
                if (named.Count == 0 && target.GetProperty("field").GetString() is { } destination)
                {
                    named.Add(destination);
                }
                targetEnds.AddRange(named.Select(f => At(f, null, null, sites.Count > 0 ? "its scripts' field" : "its destination")));
            }
            var targetEnd = targetEnds.Count > 0 ? Best(targetEnds) : new(null, None, "no target place in the files", false);
            var travelRow = Array(target, "travel").Select(t => (t.GetProperty("region").GetString()!, t.GetProperty("id").GetInt32()))
                .Cast<(string, int)?>().FirstOrDefault();
            found.Add(new(id, q.GetProperty("kind").GetString()!,
                q.GetProperty("chapter").ValueKind == JsonValueKind.Number ? q.GetProperty("chapter").GetInt32() : null,
                targetEnd.Field is { } tf && IsDungeon(tf, dungeons),
                giverEnd, travelRow is { } t1 ? Inv($"{t1.Item1} {t1.Item2}") : null,
                travelRow is { } t2 && destinations.TryGetValue(t2, out var d) ? d.Released : null,
                targetEnd, q.TryGetProperty("ends", out var ends) ? TurnIn(ends) : "unknown"));
        }
        return found;
    }

    /// <summary>The report's lines: one per quest end the walk data can't reach, in the quest's chapter.</summary>
    public static IEnumerable<GuidanceLine> Lines(IReadOnlyList<QuestReach> quests, IReadOnlyDictionary<string, GuidanceField> fields)
    {
        foreach (var q in quests)
        {
            foreach (var (end, which) in new[] { (q.Giver, "giver"), (q.Target, "target") })
            {
                if (end.Field is { } field && Flagged.Contains(end.Status))
                {
                    yield return new(field, fields.TryGetValue(field, out var f) ? f.Maps : [], q.Chapter, GuidanceReport.QuestReach,
                        Inv($"{q.Kind} {q.Quest} {which}: {end.Status}, {end.Detail}"));
                }
            }
        }
    }

    /// <summary>Whether <paramref name="field"/> is a dungeon's: its number has a dungeon marker (kind 5) on some floor,
    /// or is <c>f_0150</c> to <c>f_0199</c>, where the travel files' dungeon destinations go (<c>Grand_GoTo_D1</c> to
    /// <c>D5</c>, the fort, the mine); a judgement from the numbering <c>[NEEDS VERIFICATION]</c>.</summary>
    public static bool IsDungeon(string field, IReadOnlySet<string> dungeonPrefixes)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(dungeonPrefixes);
        return dungeonPrefixes.Contains(GuidanceReport.Prefix(field)) ||
            (field.Length >= 6 && int.TryParse(field.AsSpan(2, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is >= 150 and <= 199);
    }

    // The place's status: its field's file, ground and way in, then its area's group.
    private static QuestEnd Place(string field, Vector3? at, string? name, string what, IReadOnlyDictionary<string, GuidanceField> fields,
        IReadOnlyDictionary<string, IReadOnlyList<GuidanceMechanism>> mechanisms, HashSet<string> reached, HashSet<string> released,
        IReadOnlyList<QuestLanding> landings)
    {
        var isReleased = released.Contains(field);
        QuestEnd End(string status, string detail) => new(field, status, $"{what}: {detail}", isReleased);
        if (!fields.TryGetValue(field, out var f))
        {
            return End(NoFile, "no world model file");
        }
        if (f.Cells == 0 || f.Areas.Count == 0)
        {
            return End(NoGround, "no navmesh");
        }
        if (!reached.Contains(field))
        {
            return End(CutOff, "no exit leads here from a travel destination's or fast-travel point's field");
        }
        if (at is not { } p)
        {
            return End(Unplaced, "no position in the files");
        }
        var area = (name is null ? null : f.Objects.Where(o => o.Name == name && Vector3.DistanceSquared(o.At, p) < 1).Select(o => o.Area).FirstOrDefault())
            ?? f.Arrivals.Where(x => Vector3.DistanceSquared(x.At, p) < 1).Select(x => x.Area).FirstOrDefault()
            ?? AreaAt(f, p);
        var where = Inv($"at ({p.X:0}, {p.Z:0})");
        if (area is not { } a)
        {
            return End(OffGround, $"{where}, over no walkable area");
        }
        if (!f.Areas.Any(x => x.Id == a))
        {
            return End(OffGround, Inv($"{where}, on area {a}, which the field's file doesn't hold"));
        }
        if (GuidanceIslands.Group(f) is not { } walk || walk.Of(a) is not { } group || group == walk.Main)
        {
            return End(Reachable, $"{where}, area {a}");
        }
        var joins = GuidanceIslands.Joins(f, mechanisms.GetValueOrDefault(field) ?? [], walk, group);
        // A person's ride that lands on an arrival in this group (#2428: the ferry's jump_club onto map 10's club).
        joins.AddRange(landings.Where(l => l.Field == field)
            .Select(l => (l, Arrival: f.Arrivals.FirstOrDefault(x => x.Index == l.Position)))
            .Where(x => x.Arrival.Area is { } landed && walk.Of(landed) == group)
            .Select(x => Inv($"ride {x.l.From} (arrival {x.l.Position})")));
        var cells = walk.Groups[group].Sum(id => f.Areas.First(x => x.Id == id).Cells);
        var detail = Inv($"{where}, areas {string.Join(" ", walk.Groups[group])} ({cells} cells) off the main floor");
        return joins.Count > 0 ? End(Joined, $"{detail}; joined by {string.Join(", ", joins)}") : End(Island, $"{detail}; joined by none found");
    }

    // The smallest area box holding the point, with the waypoint check's margins.
    private static int? AreaAt(GuidanceField f, Vector3 p) => f.Areas
        .Where(a => p.X >= a.Min.X - GuidanceReport.BoxAcross && p.X <= a.Max.X + GuidanceReport.BoxAcross &&
            p.Z >= a.Min.Z - GuidanceReport.BoxAcross && p.Z <= a.Max.Z + GuidanceReport.BoxAcross &&
            p.Y >= a.Min.Y - GuidanceReport.BoxUp && p.Y <= a.Max.Y + GuidanceReport.BoxUp)
        .OrderBy(a => (a.Max.X - a.Min.X) * (a.Max.Z - a.Min.Z)).ThenBy(a => a.Id)
        .Select(a => (int?)a.Id).FirstOrDefault();

    // A target place found from the quest's scripts (#2426), with its kind of evidence.
    // The talk volumes on the giver people's fields that talk to its NpcID (#2428: a person behind a counter), each an
    // end at the volume, where the player stands to talk.
    private static IEnumerable<QuestEnd> TalkVolumes(int npc, List<JsonElement> people,
        IReadOnlyList<(string Field, string Volume, int Npc)> talks, IReadOnlyDictionary<string, GuidanceField> fields,
        Func<string, Vector3?, string?, string, QuestEnd> at)
    {
        var onFields = people.Select(p => p.GetProperty("field").GetString()).OfType<string>().ToHashSet(StringComparer.Ordinal);
        foreach (var (field, volume, _) in talks.Where(t => t.Npc == npc && onFields.Contains(t.Field)))
        {
            if (fields.TryGetValue(field, out var f) && f.Volumes.FirstOrDefault(v => v.Name == volume) is { Name: not null } v)
            {
                yield return at(field, v.At, volume, $"talk volume {volume} for NpcID {npc}");
            }
        }
    }

    private static QuestEnd FoundPlace(JsonElement place, Func<string, Vector3?, string?, string, QuestEnd> at)
    {
        var evidence = place.GetProperty("evidence").GetString();
        var from = place.GetProperty("from").GetString();
        var end = at(place.GetProperty("field").GetString()!, Vec(place.GetProperty("at")), null,
            evidence == QuestPlaces.Arrival ? from! : $"{evidence} {from}");
        return evidence == QuestPlaces.Arrival && end.Status is Reachable or Joined
            ? end with { Status = ArrivalOnly, Evidence = evidence }
            : end with { Evidence = evidence };
    }

    // A quest person's ends: one per position, or one unplaced on their field.
    private static IEnumerable<QuestEnd> People(JsonElement person, Func<string, Vector3?, string?, string, QuestEnd> at)
    {
        if (person.GetProperty("field").GetString() is not { } field)
        {
            yield break;
        }
        var name = person.GetProperty("name").GetString()!;
        var positions = person.GetProperty("at").EnumerateArray().Select(Vec).ToList();
        if (positions.Count == 0)
        {
            yield return at(field, null, name, $"person {name}");
        }
        foreach (var p in positions)
        {
            yield return at(field, p, name, $"person {name}");
        }
    }

    // The world model's people whose talk script is one of the scripts, on every field.
    private static IEnumerable<(string Field, string Name, Vector3 At)> ScriptedPeople(IReadOnlyDictionary<string, string> models,
        HashSet<string> scripts)
    {
        if (scripts.Count == 0)
        {
            yield break;
        }
        foreach (var (field, json) in models.OrderBy(m => m.Key, StringComparer.Ordinal))
        {
            if (!scripts.Any(s => json.Contains($"\"script\": \"{s}\"", StringComparison.Ordinal)))
            {
                continue;
            }
            using var doc = JsonDocument.Parse(json);
            var f = doc.RootElement.GetProperty("fields")[0];
            foreach (var o in Array(f, "objects").Where(o => o.TryGetProperty("script", out var s) && s.ValueKind == JsonValueKind.String &&
                scripts.Contains(s.GetString()!) && o.GetProperty("at").ValueKind == JsonValueKind.Array))
            {
                yield return (field, o.GetProperty("name").GetString()!, Vec(o.GetProperty("at")));
            }
        }
    }

    // The field a field script is named for (init/fini_0001_002 is f_0001_002's), else null.
    private static string? FieldOfScript(string script)
    {
        var name = script[(script.LastIndexOf('/') + 1)..];
        var under = name.IndexOf('_', StringComparison.Ordinal);
        return under > 0 && name.Length >= under + 9 && name[under + 5] == '_' &&
            int.TryParse(name.AsSpan(under + 1, 4), NumberStyles.None, CultureInfo.InvariantCulture, out _) &&
            int.TryParse(name.AsSpan(under + 6, 3), NumberStyles.None, CultureInfo.InvariantCulture, out _)
            ? string.Concat("f_", name.AsSpan(under + 1, 8)) : null;
    }

    // Who the quest is turned in to: the clerk, a person (their talk), a field or event script, or nothing found.
    private static string TurnIn(JsonElement ends)
    {
        var steps = Array(ends, "turnIn").Concat(Array(ends, "ready")).Select(s => s.GetProperty("script").GetString() ?? "").ToList();
        return steps.Contains(QuestScripts.ClerkScript) ? "clerk"
            : steps.Any(s => s.StartsWith("npc/", StringComparison.Ordinal)) ? "person"
            : steps.Count > 0 ? "script"
            : "unknown";
    }

    // Each travel destination by region and row, with its field and whether the travel file marks it released; and the
    // fast-travel points' fields (a file with "points").
    private static (Dictionary<(string Region, int Id), (string Field, bool Released)> Destinations, List<string> Points) Destinations(
        IReadOnlyDictionary<string, string> travel)
    {
        var found = new Dictionary<(string, int), (string, bool)>();
        var points = new List<string>();
        foreach (var (r, json) in travel.OrderBy(t => t.Key, StringComparer.Ordinal))
        {
            using var doc = JsonDocument.Parse(json);
            points.AddRange(Array(doc.RootElement, "points").Select(p => p.TryGetProperty("field", out var f) ? f.GetString() : null).OfType<string>());
            foreach (var d in Array(doc.RootElement, "destinations"))
            {
                if (d.TryGetProperty("field", out var field) && field.GetString() is { } f)
                {
                    found.TryAdd((r, d.GetProperty("id").GetInt32()), (f,
                        d.TryGetProperty("released", out var rel) && rel.ValueKind == JsonValueKind.True));
                }
            }
        }
        return (found, points);
    }

    // Every field an exit chain reaches from the starting fields, the starts included: through volumes and doors, and
    // through a lift that loads other maps (#2428: map 169's, docs/findings/map-169-lift-changes-maps-static.md).
    private static HashSet<string> Reached(IReadOnlyDictionary<string, GuidanceField> fields,
        IReadOnlyDictionary<string, IReadOnlyList<GuidanceMechanism>> mechanisms, IEnumerable<string> starts)
    {
        var fieldOfMap = new Dictionary<int, string>();
        foreach (var f in fields.Values.OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            foreach (var map in f.Maps)
            {
                fieldOfMap.TryAdd(map, f.Name);
            }
        }
        var seen = new HashSet<string>(starts, StringComparer.Ordinal);
        var queue = new Queue<string>(seen.Order(StringComparer.Ordinal));
        while (queue.Count > 0)
        {
            if (!fields.TryGetValue(queue.Dequeue(), out var f))
            {
                continue;
            }
            var lifts = (mechanisms.GetValueOrDefault(f.Name) ?? []).Where(m => m.Kind == DungeonMechanisms.Lift)
                .SelectMany(m => m.Maps).Select(m => fieldOfMap.GetValueOrDefault(m)).OfType<string>();
            foreach (var to in f.Exits.Select(e => e.To).Concat(lifts).Where(seen.Add))
            {
                queue.Enqueue(to);
            }
        }
        return seen;
    }

    private static QuestEnd Best(IEnumerable<QuestEnd> ends) =>
        ends.OrderBy(e => System.Array.IndexOf(Order, e.Status)).ThenBy(e => e.Field, StringComparer.Ordinal).First();

    private static List<JsonElement> Array(JsonElement e, string name) =>
        e.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array ? [.. list.EnumerateArray()] : [];

    private static Vector3 Vec(JsonElement a) => new(a[0].GetSingle(), a[1].GetSingle(), a[2].GetSingle());

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}

/// <summary>A person's ride into <paramref name="Field"/> at arrival <paramref name="Position"/>, and the script function
/// it is (#2428).</summary>
internal sealed record QuestLanding(string Field, int Position, string From);
