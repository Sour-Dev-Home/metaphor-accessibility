using System.Globalization;
using System.Text.Json;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Field;

/// <summary>Which quests each travel destination holds now (#2242): <c>data/quests/quests.json</c>'s givers, turn-ins
/// and target fields joined to <c>data/travel/</c>'s destinations, with each quest's state. On game build 548ddc95…
/// (Steam build 18330018; docs/findings/travel-map-quests-static.md). The game's own rule for the panel's quest rows
/// isn't read, so that the two agree is [NEEDS VERIFICATION].
/// <para>In state 2 a quest is under way at its target's field; in state 3 it is handed in where its turn-in script's
/// person stands; in state 0 or 1, with its flags passing (<see cref="QuestPeople"/>), it is taken at its giver or the
/// bounty clerk. A field counts for a city's destination by its number (<see cref="DestinationField"/>).</para>
/// </summary>
public sealed class TravelQuests : ITravelQuests
{
    private const string ResourcePrefix = "Metaphor.Features.Field.travel.";

    private static readonly string[] Regions = ["grand", "martyra", "brilhaven", "virga", "altavely", "intercity"];

    private readonly Lazy<Data> data;
    private readonly Func<int, int?> state;
    private readonly Func<int, bool?> flag;

    public TravelQuests(Func<Data> load, Func<int, int?> state, Func<int, bool?> flag)
    {
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(flag);
        data = new(load);
        this.state = state;
        this.flag = flag;
    }

    /// <summary>The city destination's field a field counts for: <c>f_000N_…</c> and its interiors <c>f_001N_…</c>,
    /// N 1 to 5, are <c>f_000N_001</c>'s; any other field is its own. The world model's exits show it for cities 1, 2
    /// and 5; for 3 and 4 it is read from the numbering [NEEDS VERIFICATION].</summary>
    public static string DestinationField(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return field is ['f', '_', '0', '0', '0' or '1', var city and >= '1' and <= '5', '_', ..]
            ? $"f_000{city}_001"
            : field;
    }

    public IReadOnlyList<TravelQuest> At(string nameLabel)
    {
        ArgumentNullException.ThrowIfNull(nameLabel);
        var loaded = data.Value;
        if (!loaded.Destinations.TryGetValue(nameLabel, out var fields))
        {
            return [];
        }
        var found = new List<TravelQuest>();
        foreach (var quest in loaded.Quests)
        {
            var (at, what) = state(quest.Offer.Quest) switch
            {
                0 or 1 when QuestPeople.Open(quest.Offer, state, flag) => (quest.Takes, TravelQuestState.Take),
                2 => (quest.Target, TravelQuestState.InProgress),
                3 => (quest.HandsIn, TravelQuestState.HandIn),
                _ => ([], default(TravelQuestState)),
            };
            if (at.Overlaps(fields))
            {
                found.Add(new(quest.Offer.Quest, what));
            }
        }
        return [.. found.OrderBy(quest => quest.State).ThenBy(quest => quest.Quest)];
    }

    /// <summary>The files built into the assembly; empty when one is missing or breaks its schema, with the problem
    /// handed to <paramref name="problem"/>.</summary>
    public static Data Shipped(Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        try
        {
            return Parse(Resource(QuestGivers.Resource),
                [.. Regions.Select(region => Resource(ResourcePrefix + region + ".json"))]);
        }
        catch (FormatException e)
        {
            problem("travel quests: " + e.Message);
            return new([], new Dictionary<string, IReadOnlySet<string>>());
        }
    }

    /// <summary><paramref name="quests"/> (a <c>quests.json</c>) over <paramref name="regions"/> (the travel files,
    /// the intercity map's last: its rows count only for a name no region's map holds); throws a
    /// <see cref="FormatException"/> saying what breaks a schema.</summary>
    public static Data Parse(string quests, IReadOnlyList<string> regions)
    {
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(regions);
        try
        {
            var destinations = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            var intercity = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            foreach (var json in regions)
            {
                using var region = JsonDocument.Parse(json);
                var into = region.RootElement.GetProperty("region").GetString() == "Intercity" ? intercity : destinations;
                foreach (var row in region.RootElement.GetProperty("destinations").EnumerateArray())
                {
                    // An unused row has no name or field.
                    if (Text(row, "name") is { } name && Text(row, "field") is { } field)
                    {
                        if (!into.TryGetValue(name, out var fields))
                        {
                            into[name] = fields = new(StringComparer.Ordinal);
                        }
                        fields.Add(field);
                    }
                }
            }
            foreach (var (name, fields) in intercity)
            {
                destinations.TryAdd(name, fields);
            }
            using var document = JsonDocument.Parse(quests);
            var root = document.RootElement;
            var clerks = root.GetProperty("clerks").EnumerateArray()
                .Select(clerk => DestinationField(clerk.GetProperty("field").GetString() ?? "")).ToList();
            return new(
                [.. root.GetProperty("quests").EnumerateArray().Select(quest => Read(quest, clerks))],
                destinations.ToDictionary(pair => pair.Key, pair => (IReadOnlySet<string>)pair.Value, StringComparer.Ordinal));
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new FormatException(e.Message);
        }
    }

    private static Entry Read(JsonElement element, IReadOnlyList<string> clerks)
    {
        var quest = QuestPeople.Read(element);
        var takes = quest.People.Where(person => quest.Accepts.Contains(person.Script))
            .Select(person => DestinationField(person.Field)).ToHashSet(StringComparer.Ordinal);
        var handsIn = new HashSet<string>(StringComparer.Ordinal);
        if (quest.Accepts.Contains(QuestPeople.ClerkScript))
        {
            takes.UnionWith(clerks);
        }
        foreach (var script in quest.TurnIns)
        {
            if (script == QuestPeople.ClerkScript)
            {
                handsIn.UnionWith(clerks);
            }
            else if (ScriptField(script) is { } field)
            {
                handsIn.Add(DestinationField(field));
            }
            handsIn.UnionWith(quest.People.Where(person => person.Script == script)
                .Select(person => DestinationField(person.Field)));
        }
        var target = element.GetProperty("target").GetProperty("field").GetString();
        return new(quest.Offer, takes,
            target is null ? [] : new HashSet<string>([DestinationField(target)], StringComparer.Ordinal), handsIn);
    }

    private static string? Text(JsonElement row, string key) =>
        row.TryGetProperty(key, out var value) ? value.GetString() : null;

    // The field a field script is named for: "init/fini_0156_003" runs on f_0156_003.
    private static string? ScriptField(string script) =>
        script.Split('/') is ["init" or "door", var name] && name.Split('_') is [_, var area, var floor, ..] &&
        int.TryParse(area, NumberStyles.None, CultureInfo.InvariantCulture, out _)
            ? $"f_{area}_{floor}"
            : null;

    private static string Resource(string name)
    {
        using var stream = typeof(TravelQuests).Assembly.GetManifestResourceStream(name)
            ?? throw new FormatException($"{name}: not built in");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Each quest's places, and the fields each destination name stands for.</summary>
    public sealed class Data
    {
        internal Data(IReadOnlyList<Entry> quests, IReadOnlyDictionary<string, IReadOnlySet<string>> destinations)
        {
            Quests = quests;
            Destinations = destinations;
        }

        internal IReadOnlyList<Entry> Quests { get; }

        internal IReadOnlyDictionary<string, IReadOnlySet<string>> Destinations { get; }
    }

    internal sealed record Entry(
        QuestPeople.Offer Offer, HashSet<string> Takes, HashSet<string> Target, HashSet<string> HandsIn);
}
