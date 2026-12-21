using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.Features.Field;
using static Metaphor.FieldGeometry.GeometryJson;

namespace Metaphor.FieldGeometry;

/// <summary>A quest person (a <c>QuestNpcLayout.bin</c> row): the field its map names, its name, script and talks,
/// whether it is the giver (its NpcID is the quest's), where the world model places that name on that field, its
/// calendar gates, and whether the game's test can ever place it (<see cref="QuestNpc.Spawns"/>).</summary>
public sealed record QuestPerson(int? Map, string? Field, string Name, string Script, IReadOnlyList<string> Talks,
    bool Giver, IReadOnlyList<Vector3> At, IReadOnlyList<string> Slots, string Weekdays, string Weather, bool Spawns = true);

/// <summary>A target to defeat: its <c>EnemyID</c> row, how many, and the <c>Encount.TBL</c> rows naming it.</summary>
public sealed record QuestEnemy(int Id, int Count, IReadOnlyList<int> Encounters);

/// <summary>A travel destination (<c>data/travel</c>): its region file, its row and its script.</summary>
public sealed record QuestTravel(string Region, int Id, string Script);

/// <summary>One quest as the data file holds it.</summary>
public sealed record Quest(QuestRecord Record, string Kind, string Objective, int? Chapter, string? ChapterFrom,
    BountyRow? Counter, int? Appears, int? Leaves, IReadOnlyList<(int? On, int? Off)> Hidden, IReadOnlyList<QuestPerson> People,
    string? Destination, IReadOnlyList<QuestTravel> Travel, string Proof, IReadOnlyList<QuestSite> Sites,
    IReadOnlyList<QuestEnemy> Enemies, QuestLoop? Loop = null, IReadOnlyList<QuestPlace>? Places = null, string? Unplaced = null);

/// <summary>The inputs <see cref="Quests.Build"/> joins: each map id's field, each field's world model entry, each
/// enemy's encounters, each story flag's chapter, the travel destinations (<c>data/travel</c>) with their maps
/// and fields, and the tables a target with no place is placed from (#2426).</summary>
public sealed record QuestJoins(Func<int, string?> FieldOf, Func<string, JsonElement?> World,
    Func<int, IReadOnlyList<int>> EncountersOf, Func<int, int?> ChapterOf,
    IReadOnlyList<(QuestTravel Travel, int Map, string Field)> Destinations, QuestPlaceTables? Tables = null);

/// <summary>Quests and bounties (#2194, docs/findings/quests-and-bounties-static.md): per quest the giver, when it opens,
/// its deadline, its target (destination map, the fields whose scripts read it, the people and enemies there) and its
/// rewards, joined from <c>QuestID.bin</c>, <c>BountyCounter.bin</c>, <c>QuestNpcLayout.bin</c>, the fields' scripts,
/// the enemy tables and the world model. On game build 548ddc95… (Steam build 18330018).</summary>
public static class Quests
{
    /// <summary>The data file's format.</summary>
    public const int Format = 1;

    /// <summary>What wrote it.</summary>
    public const string Source = "tools/Metaphor.FieldGeometry --quests, docs/findings/quests-and-bounties-static.md";

    /// <summary>Values read from the data only, not from the game's code or a session. The appear and leave flags, the
    /// hiding pairs, the calendar gates and <c>spawns</c> are proven from <c>0x55d5e0</c> and <c>0x55ce20</c> (#2249). A
    /// start or end step whose script gives its quest number (<c>by: script</c>, #2427) still rests on two readings no
    /// session has confirmed: that a talk's <c>this</c> is its script's top-level object, and that the engine calls a
    /// helper with no number the script doesn't pass; so <c>starts</c> and <c>ends</c> stay listed until a by-ear check
    /// (#2437). <c>handsIn</c> stands for a negative count taking the item, <c>flags</c> for the ending's flags being
    /// the quest's own. Writing adds <c>by</c> when a step's <c>by</c> is <c>table</c>.</summary>
    public static IReadOnlyList<string> Unverified { get; } =
        ["chapter", "giver", "virtue", "enemies", "at", "starts", "ends", "handsIn", "flags", "places"];

    private const int BountyType = 4;

    /// <summary>The quests, joined.</summary>
    public static IReadOnlyList<Quest> Build(IReadOnlyList<QuestRecord> records, IReadOnlyList<BountyRow> counter,
        IReadOnlyList<QuestNpc> people, IReadOnlyList<QuestSite> sites, QuestJoins joins, QuestScripts? scripts = null,
        QuestPlaces? places = null)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(counter);
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(joins);
        // The travel map's fields: where a destination script reads a quest, which names a way there, not a place.
        var travelMaps = sites.Where(s => TravelTo(s, joins) is not null).Select(s => s.Field).ToHashSet(StringComparer.Ordinal);
        var quests = new List<Quest>();
        foreach (var r in records)
        {
            var row = counter.Where(c => c.Quest == r.Id).Cast<BountyRow?>().FirstOrDefault();
            var rows = people.Where(p => p.Quest == r.Id).ToList();
            var persons = rows.Select(p => Person(p, r.Npc, joins)).ToList();
            var givers = rows.Where(p => r.Npc is { } npc && p.NpcId == npc).ToList();
            var from = givers.Count > 0 ? givers : rows;
            var appears = from.Select(p => p.Appears).FirstOrDefault(a => a is not null);
            var leaves = from.Select(p => p.Leaves).FirstOrDefault(a => a is not null);
            var hidden = from.Select(p => p.Hidden ?? []).FirstOrDefault(p => p.Count > 0) ?? [];
            var (chapter, chapterFrom) =
                row?.Flag is { } listed && joins.ChapterOf(listed) is { } c ? (c, "counter")
                : appears is { } a && joins.ChapterOf(a) is { } ca ? (ca, "appears")
                : hidden.Count > 0 && (hidden[0].On ?? hidden[0].Off) is { } first && joins.ChapterOf(first) is { } cp ? (cp, "hidden")
                : ((int?)null, (string?)null);
            var destination = r.Map is { } map ? joins.FieldOf(map) : null;
            var travel = joins.Destinations.Where(d => d.Map == r.Map && d.Travel.Script.Contains("_GoTo_", StringComparison.Ordinal))
                .Select(d => d.Travel).ToList();
            var mine = sites.Where(s => s.Quest == r.Id).ToList();
            // Proven: a field's own script reads the quest, a quest person stands on a field the giver doesn't (only
            // when a giver row is found), or the travel destination whose script reads the quest is the table's
            // destination field.
            var giverFields = persons.Where(p => p.Giver).Select(p => p.Field).ToHashSet(StringComparer.Ordinal);
            var proven = mine.Any(s => !travelMaps.Contains(s.Field)) ||
                (givers.Count > 0 && persons.Any(p => !p.Giver && p.Field is not null && !giverFields.Contains(p.Field))) ||
                mine.Any(s => TravelTo(s, joins) is { } to && to == destination);
            var peopleScripts = rows.Where(p => p.Script.Length > 0).Select(p => "npc/" + p.Script).ToList();
            // A target its sites and people don't place is placed from the scripts that name it (#2426).
            var placed = mine.Any(s => s.At is not null && TravelTo(s, joins) is null) || persons.Any(p => !p.Giver && p.At.Count > 0);
            var (found, unplaced) = placed || places is null || joins.Tables is not { } tables
                ? ([], null)
                : places.For(r.Id, r.Needs?.Id, peopleScripts, destination, joins.World, tables with { TravelMaps = travelMaps });
            quests.Add(new(r, r.Type == BountyType ? "bounty" : "quest", Objective(r), chapter, chapterFrom, row, appears,
                leaves, hidden, persons, destination, travel, proven ? "proven" : "guessed", mine,
                [.. r.Targets.Select(t => new QuestEnemy(t.Id, t.Count, joins.EncountersOf(t.Id)))],
                scripts?.For(r.Id, peopleScripts, row is { } counted ? QuestScripts.ClerkFunction(counted.Row) : null),
                found, unplaced));
        }
        return quests;
    }

    /// <summary>What the quest asks, as <c>0x3c9a80</c> picks it from the type, the count at <c>+0x1e</c> and the
    /// needed item: <c>defeat</c> (the targets), <c>item</c> (the needed item), <c>count</c>, <c>none</c> (nothing
    /// to defeat, bring or count in the row) or <c>other</c>.</summary>
    public static string Objective(QuestRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var item = record.Needs is not null;
        var defeat = record.Targets.Count > 0 ? "defeat" : "none";
        return record.Type switch
        {
            0 => defeat,
            1 => "item",
            2 => record.Counted != 0 ? "count" : item ? "item" : "none",
            3 or 4 or 6 => item ? "item" : defeat,
            _ => "other",
        };
    }

    private static QuestPerson Person(QuestNpc row, int? npc, QuestJoins joins)
    {
        var field = row.Map is { } map ? joins.FieldOf(map) : null;
        IReadOnlyList<Vector3> at = field is not null && row.Npc.Length > 0 && joins.World(field) is { } world &&
            world.TryGetProperty("objects", out var objects)
            ? [.. objects.EnumerateArray().Where(o => o.GetProperty("kind").GetString() == "npc" &&
                o.GetProperty("name").GetString() == row.Npc && o.GetProperty("at").ValueKind == JsonValueKind.Array)
                .Select(o => QuestSites.Vec(o.GetProperty("at")))]
            : [];
        return new(row.Map, field, row.Npc, row.Script, row.Talks, npc is { } n && row.NpcId == n, at,
            row.Slots ?? [], row.Weekdays, row.Weather, row.Spawns);
    }

    /// <summary>The field a travel-map site's destination script leads to: the site's function less <c>_Inner</c>
    /// is a destination's script (<c>Grand_GoTo_D3_Inner</c> for <c>Grand_GoTo_D3</c>); null for any other site.</summary>
    public static string? TravelTo(QuestSite site, QuestJoins joins)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(joins);
        const string Inner = "_Inner";
        return site.Function.EndsWith(Inner, StringComparison.Ordinal)
            ? joins.Destinations.Where(d => d.Travel.Script == site.Function[..^Inner.Length]).Select(d => d.Field).FirstOrDefault()
            : null;
    }

    /// <summary>The quests as our JSON: a header, then a line per quest.</summary>
    public static string Write(IReadOnlyList<Quest> quests, QuestJoins joins) => Write(quests, joins, ([], [], [], []));

    /// <summary>The data file's JSON with the talk volumes, rides and boss doors (#2428) and the rides' boardings
    /// (#2440) after the quests, then <paramref name="tail"/>: more members, each starting with a comma (#2434, #2435).
    /// </summary>
    public static string Write(IReadOnlyList<Quest> quests, QuestJoins joins,
        (IReadOnlyList<TalkVolume> Talks, IReadOnlyList<Landing> Landings, IReadOnlyList<BossDoor> BossDoors,
            IReadOnlyList<RideBoarding> Boardings) links, string tail = "")
    {
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(joins);
        var text = new StringBuilder();
        text.Append("{\n  \"format\": ").Append(Int(Format)).Append(",\n  \"build\": ").Append(Str(GeometryJson.Build))
            .Append(",\n  \"source\": ").Append(Str(Source)).Append(",\n  \"unverified\": [")
            .AppendJoin(", ", Unverified.Concat(quests.Any(TiedByTable) ? ["by"] : []).Select(Str)).Append("],\n  \"quests\": [");
        for (var i = 0; i < quests.Count; i++)
        {
            text.Append(i == 0 ? "\n    " : ",\n    ").Append(Line(quests[i], joins));
        }
        return text.Append("\n  ]").Append(QuestReachLinks.Write(links.Talks, links.Landings, links.BossDoors, links.Boardings)).Append(tail)
            .Append("\n}\n").ToString();
    }

    // Whether a start or end step of the quest is tied to it by the people table or the clerk's row only.
    private static bool TiedByTable(Quest q) => q.Loop is { } l &&
        l.Accepts.Concat(l.Ready).Concat(l.TurnIns).Any(s => s.By == QuestScripts.ByTable);

    private static string Line(Quest q, QuestJoins joins)
    {
        var r = q.Record;
        var line = new StringBuilder();
        line.Append("{\"id\": ").Append(Int(r.Id)).Append(", \"kind\": ").Append(Str(q.Kind))
            .Append(", \"type\": ").Append(Int(r.Type)).Append(", \"objective\": ").Append(Str(q.Objective))
            .Append(", \"chapter\": ").Append(Opt(q.Chapter)).Append(", \"chapterFrom\": ").Append(OptStr(q.ChapterFrom))
            .Append(", \"opens\": {\"counter\": ").Append(q.Counter is { } c ? Int(c.Row) : "null")
            .Append(", \"listedBy\": ").Append(Flag(q.Counter?.Flag)).Append(", \"appears\": ").Append(Flag(q.Appears))
            .Append(", \"leaves\": ").Append(Flag(q.Leaves)).Append(", \"hidden\": [")
            .AppendJoin(", ", q.Hidden.Select(p => $"[{Flag(p.On)}, {Flag(p.Off)}]")).Append("]}")
            .Append(", \"deadline\": ").Append(r.Month is { } m && r.Day is { } d ? $"{{\"month\": {Int(m)}, \"day\": {Int(d)}}}" : "null")
            .Append(", \"limitDays\": ").Append(Opt(r.LimitDays))
            .Append(", \"giver\": {\"npc\": ").Append(Opt(r.Npc)).Append(", \"follower\": ").Append(Opt(r.Follower))
            .Append(", \"people\": [").AppendJoin(", ", q.People.Where(p => p.Giver).Select(Person)).Append("]}")
            .Append(", \"target\": {\"proof\": ").Append(Str(q.Proof)).Append(", \"map\": ").Append(Opt(r.Map))
            .Append(", \"field\": ").Append(OptStr(q.Destination))
            .Append(", \"travel\": [").AppendJoin(", ", q.Travel.Select(t => $"{{\"region\": {Str(t.Region)}, \"id\": {Int(t.Id)}}}")).Append(']')
            .Append(", \"sites\": [").AppendJoin(", ", q.Sites.Select(s => Site(s, joins))).Append(']')
            .Append(", \"people\": [").AppendJoin(", ", q.People.Where(p => !p.Giver).Select(Person)).Append(']')
            .Append(", \"enemies\": [").AppendJoin(", ", q.Enemies.Select(EnemyJson)).Append(']')
            .Append(", \"needs\": ").Append(r.Needs is { } n ? Item(n) : "null")
            .Append(", \"places\": [").AppendJoin(", ", (q.Places ?? []).Select(Place)).Append(']')
            .Append(", \"unplaced\": ").Append(OptStr(q.Unplaced)).Append('}')
            .Append(", \"rewards\": {\"money\": ").Append(r.Money.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Append(", \"items\": [").AppendJoin(", ", r.Rewards.Select(Item)).Append(']')
            .Append(", \"virtue\": ").Append(r.Virtue is { } v ? $"{{\"type\": {Int(v)}, \"points\": {Opt(r.VirtuePoints)}}}" : "null")
            .Append('}').Append(Loop(q.Loop ?? QuestLoop.None)).Append('}');
        return line.ToString();
    }

    // What starts and ends the quest in the scripts (#2241).
    private static string Loop(QuestLoop l)
    {
        static string Steps(IEnumerable<QuestStep> steps) => "[" + string.Join(", ", steps.Select(s =>
            $"{{\"script\": {Str(s.Script)}, \"function\": {Str(s.Function)}, \"call\": {Str(s.Call)}, \"copies\": {Int(s.Copies)}, \"by\": {Str(s.By)}}}")) + "]";
        return $", \"starts\": {{\"accept\": {Steps(l.Accepts)}}}, \"ends\": {{\"ready\": {Steps(l.Ready)}, \"turnIn\": {Steps(l.TurnIns)}, " +
            $"\"handsIn\": [{string.Join(", ", l.HandsIn.Select(h => $"{{\"id\": {Str(QuestSites.Hex(h.Item))}, \"count\": {Int(h.Count)}, \"script\": {Str(h.Script)}, \"function\": {Str(h.Function)}}}"))}], " +
            $"\"battles\": [{string.Join(", ", l.Battles.Select(b => $"{{\"encounter\": {Int(b.Encounter)}, \"script\": {Str(b.Script)}, \"function\": {Str(b.Function)}}}"))}], " +
            $"\"flags\": [{string.Join(", ", l.Flags.Select(Str))}]}}";
    }

    private static string Item(QuestItem item) => $"{{\"id\": {Str(QuestSites.Hex(item.Id))}, \"count\": {Int(item.Count)}}}";

    private static string Person(QuestPerson p) =>
        $"{{\"map\": {Opt(p.Map)}, \"field\": {OptStr(p.Field)}, \"name\": {Str(p.Name)}, \"script\": {Str(p.Script)}, " +
        $"\"talks\": [{string.Join(", ", p.Talks.Select(Str))}], \"at\": [{string.Join(", ", p.At.Select(Vec))}], " +
        $"\"slots\": [{string.Join(", ", p.Slots.Select(Str))}], \"weekdays\": {Str(p.Weekdays)}, \"weather\": {Str(p.Weather)}, " +
        $"\"spawns\": {(p.Spawns ? "true" : "false")}}}";

    private static string Site(QuestSite s, QuestJoins joins) =>
        $"{{\"field\": {Str(s.Field)}, \"script\": {Str(s.Script)}, \"function\": {Str(s.Function)}, " +
        $"\"call\": {Str(s.Call)}, \"at\": {(s.At is { } at ? Vec(at) : "null")}, \"to\": {OptStr(TravelTo(s, joins))}}}";

    private static string Place(QuestPlace p) =>
        $"{{\"field\": {Str(p.Field)}, \"at\": {Vec(p.At)}, \"evidence\": {Str(p.Evidence)}, \"from\": {Str(p.From)}}}";

    private static string EnemyJson(QuestEnemy e) =>
        $"{{\"id\": {Int(e.Id)}, \"count\": {Int(e.Count)}, \"encounters\": [{string.Join(", ", e.Encounters.Select(Int))}]}}";
}
