using System.Numerics;
using System.Text.Json;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>Where the objective key leads in a side dungeon (#2421, #2422), while
/// <see cref="FieldFeature.ObjectiveSideDungeons"/> is on. A dungeon is an entrance and its floor, the maps of one side
/// group whose numbers share a tens digit (<c>f_0173_031</c> and <c>_032</c>). Its quests are those whose target is the
/// entrance in <c>data/quests/quests.json</c>; each floor's boss door names one of them (that file's <c>bossDoors</c>,
/// <see cref="ShippedBossQuests"/>, which <c>field-geometry --quests</c> reads from the doors' scripts, #2428; game build
/// 548ddc95…, docs/findings/side-dungeon-entrances-and-ends-static.md).
/// <list type="bullet">
/// <item>On the entrance, with one of its quests accepted (state 2, the state the boss door tests), the door or
/// walk-in volume into the floor.</item>
/// <item>On the floor, with the boss door's quest accepted, the boss door (<see cref="BossDoor"/>): the quest's end event
/// and battle start there, and the end room (<c>_X3</c>) is loaded by nothing the scripts or the travel map hold.</item>
/// <item>On a floor whose boss door's quest isn't accepted, or that has none, with a quest accepted whose end the floor's
/// scripts place (<c>quests.json</c>'s <c>floorEnds</c>, <see cref="ShippedFloorEnds"/>, #2434): the nearest of the
/// end's things to the player, such as the walk-in volume, the chest, a gather point or an enemy spawn.</item>
/// </list>
/// With no quest accepted, or its state unread, it names nothing and the guide goes on as before.</summary>
public sealed class SideDungeonGuide
{
    /// <summary>The floor's door whose script is <c>QuestDungeonBossDoor</c> on all 12 floors that have one.</summary>
    public const string BossDoor = "door_0002";

    /// <summary>The quest state the boss door's script tests before its battle: accepted.</summary>
    public const int AcceptedState = 2;

    private readonly Func<bool> isOn;
    private readonly Func<int, int, IReadOnlyList<FieldDoor>?> doors;
    private readonly Func<int, int, IReadOnlyList<FieldExit>?> exits;
    private readonly Func<int, (int A, int B)?> fieldOf;
    private readonly Func<int, int?> questState;
    private readonly Lazy<IReadOnlyDictionary<string, IReadOnlyList<int>>> quests;
    private readonly Lazy<IReadOnlyDictionary<string, int>> bossQuests;
    private readonly Lazy<IReadOnlyDictionary<string, IReadOnlyList<SideFloorEnd>>> floorEnds;

    /// <summary>A guide on while <paramref name="isOn"/> says so, with each field's placed doors and script exits, each
    /// map's field, each quest's state and <paramref name="quests"/>: each entrance field's quest ids, read on first
    /// use; each floor's boss-door quest is <paramref name="bossQuests"/>'s, and its other quests' ends
    /// <paramref name="floorEnds"/>' (none when null), also read on first use.</summary>
    public SideDungeonGuide(
        Func<bool> isOn, Func<int, int, IReadOnlyList<FieldDoor>?> doors, Func<int, int, IReadOnlyList<FieldExit>?> exits,
        Func<int, (int A, int B)?> fieldOf, Func<int, int?> questState,
        Func<IReadOnlyDictionary<string, IReadOnlyList<int>>> quests, Func<IReadOnlyDictionary<string, int>> bossQuests,
        Func<IReadOnlyDictionary<string, IReadOnlyList<SideFloorEnd>>>? floorEnds = null)
    {
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(bossQuests);
        this.bossQuests = new(bossQuests);
        this.floorEnds = new(floorEnds ?? (() => new Dictionary<string, IReadOnlyList<SideFloorEnd>>()));
        this.isOn = isOn ?? throw new ArgumentNullException(nameof(isOn));
        this.doors = doors ?? throw new ArgumentNullException(nameof(doors));
        this.exits = exits ?? throw new ArgumentNullException(nameof(exits));
        this.fieldOf = fieldOf ?? throw new ArgumentNullException(nameof(fieldOf));
        this.questState = questState ?? throw new ArgumentNullException(nameof(questState));
        this.quests = new(quests);
    }

    /// <summary>Whether its setting is on.</summary>
    public bool IsOn => isOn();

    /// <summary>Whether field <paramref name="file"/>'s dungeon has a quest accepted: true or false, or null when it is no
    /// side dungeon's, names no quest, or a state is unread.</summary>
    public bool? Accepted((int A, int B) file)
    {
        if (!SideDungeons.Holds(file.A) || Entrance(file) is not { } entrance ||
            !quests.Value.TryGetValue(entrance, out var ids))
        {
            return null;
        }
        var states = ids.Select(questState).ToList();
        return states.Contains(AcceptedState) ? true : states.Contains(null) ? null : false;
    }

    /// <summary>The quest each floor's boss door asks about (<c>QuestDungeonBossDoor</c>'s array holds one), by floor,
    /// from the built-in <c>quests.json</c>'s <c>bossDoors</c> (<see cref="BossQuestsByFloor"/>); none when it breaks the
    /// schema, with its problem handed to <paramref name="problem"/>. An entrance with a second quest (97, 98, 99, 120)
    /// leads in for it too, but the door fights only this one's battle.</summary>
    public static IReadOnlyDictionary<string, int> ShippedBossQuests(Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        using var stream = typeof(SideDungeonGuide).Assembly.GetManifestResourceStream(QuestGivers.Resource);
        if (stream is null)
        {
            problem($"{QuestGivers.FileName}: not built in");
            return new Dictionary<string, int>();
        }
        using var reader = new StreamReader(stream);
        try
        {
            return BossQuestsByFloor(reader.ReadToEnd());
        }
        catch (FormatException e)
        {
            problem(e.Message);
            return new Dictionary<string, int>();
        }
    }

    /// <summary>Each floor's boss-door quest in <paramref name="json"/>, a <c>quests.json</c>: the first quest of each
    /// <c>bossDoors</c> row whose door is <see cref="BossDoor"/>; throws a <see cref="FormatException"/> saying what
    /// breaks the schema.</summary>
    public static IReadOnlyDictionary<string, int> BossQuestsByFloor(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var found = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var row in document.RootElement.GetProperty("bossDoors").EnumerateArray())
            {
                if (row.GetProperty("door").GetString() == BossDoor && row.GetProperty("field").GetString() is { } field &&
                    row.GetProperty("quests").EnumerateArray().FirstOrDefault() is { ValueKind: JsonValueKind.Number } quest)
                {
                    found.TryAdd(field, quest.GetInt32());
                }
            }
            return found;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new FormatException($"{QuestGivers.FileName}: {e.Message}");
        }
    }

    /// <summary>Where to lead on map <paramref name="map"/>, field <paramref name="file"/>: on the entrance with one of
    /// its quests accepted, the way into the floor; on a floor with its boss door's quest accepted, that door, else the
    /// end of a quest accepted there nearest <paramref name="from"/> (the first when null); null for none, and on any
    /// other map of the dungeon (a floor never leads back out).</summary>
    public Vector3? Target(int map, (int A, int B) file, Vector3? from = null)
    {
        if (!IsOn || !SideDungeons.Holds(file.A))
        {
            return null;
        }
        var name = MapIconPoints.FieldName(file.A, file.B);
        var here = doors(file.A, file.B) ?? [];
        if (Entrance(file) != name)
        {
            if (bossQuests.Value.TryGetValue(name, out var quest) && questState(quest) == AcceptedState &&
                here.FirstOrDefault(door => door.Name == BossDoor && door.ToMap is null) is { Name: not null } boss)
            {
                return boss.At;
            }
            var ends = (floorEnds.Value.GetValueOrDefault(name) ?? []).Where(end => questState(end.Quest) == AcceptedState).ToList();
            return ends.Count == 0 ? null
                : from is { } at ? ends.MinBy(end => Vector3.DistanceSquared(end.At, at)).At
                : ends[0].At;
        }
        if (Accepted(file) != true)
        {
            return null;
        }
        // A door, else a volume, whose map is another of the dungeon's. An entrance's door_0002 with no map goes back
        // to the vehicle (f_0178_041), so it is never taken.
        bool Inward(int to) => to != map && fieldOf(to) is { } next && next != file && SameDungeon(next, file);
        if (here.FirstOrDefault(door => door.ToMap is { } to && Inward(to)) is { Name: not null } door)
        {
            return door.At;
        }
        return exits(file.A, file.B)?.FirstOrDefault(exit => Inward(exit.To.Map)) is { } exit
            ? new Vector3(exit.X, exit.Y, exit.Z)
            : null;
    }

    /// <summary>Each side-dungeon floor's quest ends in the built-in <c>quests.json</c>'s <c>floorEnds</c>
    /// (<see cref="FloorEndsByFloor"/>); none when it breaks the schema, with its problem handed to
    /// <paramref name="problem"/>.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<SideFloorEnd>> ShippedFloorEnds(Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        using var stream = typeof(SideDungeonGuide).Assembly.GetManifestResourceStream(QuestGivers.Resource);
        if (stream is null)
        {
            problem($"{QuestGivers.FileName}: not built in");
            return new Dictionary<string, IReadOnlyList<SideFloorEnd>>();
        }
        using var reader = new StreamReader(stream);
        try
        {
            return FloorEndsByFloor(reader.ReadToEnd());
        }
        catch (FormatException e)
        {
            problem(e.Message);
            return new Dictionary<string, IReadOnlyList<SideFloorEnd>>();
        }
    }

    /// <summary>Each floor's quest ends in <paramref name="json"/>, a <c>quests.json</c>: every thing of each
    /// <c>floorEnds</c> row, in the file's order (none when the file has no such list); throws a
    /// <see cref="FormatException"/> saying what breaks the schema.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<SideFloorEnd>> FloorEndsByFloor(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var found = new Dictionary<string, List<SideFloorEnd>>(StringComparer.Ordinal);
            if (document.RootElement.TryGetProperty("floorEnds", out var rows))
            {
                foreach (var row in rows.EnumerateArray())
                {
                    var field = row.GetProperty("field").GetString() ?? throw new FormatException("floorEnds: a row with no field");
                    var quest = row.GetProperty("quest").GetInt32();
                    foreach (var thing in row.GetProperty("things").EnumerateArray())
                    {
                        var at = thing.GetProperty("at");
                        (found.TryGetValue(field, out var ends) ? ends : found[field] = [])
                            .Add(new(quest, new(at[0].GetSingle(), at[1].GetSingle(), at[2].GetSingle())));
                    }
                }
            }
            return found.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<SideFloorEnd>)pair.Value, StringComparer.Ordinal);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException)
        {
            throw new FormatException($"{QuestGivers.FileName}: {e.Message}");
        }
    }

    /// <summary>Each side-dungeon entrance's quest and bounty ids in the built-in <c>quests.json</c>; none when it breaks
    /// the schema, with its problem handed to <paramref name="problem"/>.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<int>> ShippedQuests(Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        using var stream = typeof(SideDungeonGuide).Assembly.GetManifestResourceStream(QuestGivers.Resource);
        if (stream is null)
        {
            problem($"{QuestGivers.FileName}: not built in");
            return new Dictionary<string, IReadOnlyList<int>>();
        }
        using var reader = new StreamReader(stream);
        try
        {
            return QuestsByEntrance(reader.ReadToEnd());
        }
        catch (FormatException e)
        {
            problem(e.Message);
            return new Dictionary<string, IReadOnlyList<int>>();
        }
    }

    /// <summary>Each side-dungeon entrance's quest and bounty ids in <paramref name="json"/>, a
    /// <c>quests.json</c>: by the target's field; throws a <see cref="FormatException"/> saying what breaks the
    /// schema.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<int>> QuestsByEntrance(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var found = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            foreach (var quest in document.RootElement.GetProperty("quests").EnumerateArray())
            {
                if (quest.GetProperty("target") is { ValueKind: JsonValueKind.Object } target &&
                    target.TryGetProperty("field", out var field) && field.GetString() is { } name &&
                    MapIconPoints.FileOf(name) is { } file && SideDungeons.Holds(file.A))
                {
                    (found.TryGetValue(name, out var ids) ? ids : found[name] = []).Add(quest.GetProperty("id").GetInt32());
                }
            }
            return found.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<int>)pair.Value, StringComparer.Ordinal);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new FormatException($"{QuestGivers.FileName}: {e.Message}");
        }
    }

    // The dungeon's entrance field: the one of its maps that some quest targets.
    private string? Entrance((int A, int B) file) => quests.Value.Keys.FirstOrDefault(name =>
        MapIconPoints.FileOf(name) is { } entrance && SameDungeon(entrance, file));

    private static bool SameDungeon((int A, int B) one, (int A, int B) other) =>
        one.A == other.A && one.B / 10 == other.B / 10;
}

/// <summary>A thing that ends <paramref name="Quest"/> on a side-dungeon floor, at <paramref name="At"/> (#2434).</summary>
public readonly record struct SideFloorEnd(int Quest, Vector3 At);
