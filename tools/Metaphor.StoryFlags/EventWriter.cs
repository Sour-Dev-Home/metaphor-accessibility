using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Metaphor.StoryFlags;

/// <summary>Writes story events (#1870) as <c>story-events.json</c>, for out/ only: besides ids it holds the
/// <c>Flags.dat</c> names of the flags it uses, which are the game's.</summary>
public static class EventWriter
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>The events and unknown setters, with counts by trigger and the names of the flags they use.</summary>
    public static string Json(EventFolderResult result, IReadOnlyDictionary<int, string> flagNames)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(flagNames);
        var used = result.Events.SelectMany(e => e.Node.Needs.Concat(e.Node.NeedsOff).Concat(e.Node.Sets).Concat(e.Node.Clears))
            .ToHashSet();
        var data = new
        {
            generatedBy = "tools/Metaphor.StoryFlags --events",
            counts = new
            {
                scripts = result.Files,
                unreadable = result.Unreadable,
                tables = result.Tables,
                events = result.Events.Count,
                byTrigger = ByTrigger(result),
                unknownSetters = result.Unknowns.Count,
                unknownCallSites = result.Unknowns.Sum(u => u.Scripts),
            },
            flags = used.Order().Where(flagNames.ContainsKey).ToDictionary(Hex, f => flagNames[f]),
            events = result.Events.Select(e => new
            {
                id = e.Node.Id,
                trigger = e.Trigger,
                field = e.Place?.Field,
                @object = e.Place?.Kind,
                key = e.Place?.Key,
                names = e.Place?.Names,
                calledBy = e.Place?.CalledBy,
                registers = e.Registers.Count > 0 ? e.Registers : null,
                when = e.Node.When,
                needs = e.Node.Needs.Select(Hex),
                needsOff = e.Node.NeedsOff.Select(Hex),
                sets = e.Node.Sets.Select(Hex),
                clears = e.Node.Clears.Select(Hex),
                scenes = e.Node.Scenes,
                calendar = e.Node.Calendar,
                calendarAlways = e.Node.CalendarAlways,
                loads = e.Node.Loads.Select(load => new { map = load.Map, position = load.Position }),
                branches = e.Node.Branches.Select(b => new
                {
                    sets = b.Sets.Select(Hex),
                    clears = b.Clears.Select(Hex),
                    scenes = b.Scenes,
                    calendar = b.Calendar,
                }),
                afterChoice = e.Node.AfterChoice,
                entryFields = EntryFields(e.Node),
            }),
            unknownSetters = result.Unknowns.Select(u => new
            {
                script = u.Script,
                function = u.Function,
                at = u.Call.At,
                call = u.Call.Call,
                parameter = u.Call.Parameter,
                via = u.Call.Via,
                scripts = u.Scripts,
            }),
        };
        return JsonSerializer.Serialize(data, Options) + "\n";
    }

    /// <summary>The fields whose entry script (<c>script/init/fini_*.cnut</c>) holds a shared block (#2349: row 73's
    /// <c>*:init</c> is the <c>init</c> of seven fields' entry scripts): where it runs on arrival, though its id names
    /// none. Empty for a block of one script.</summary>
    public static IReadOnlyList<string> EntryFields(StoryNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return [.. node.SharedBy.Where(script => ScriptInventory.Kind(script) == "field/init")
            .Select(StoryEvents.FieldOf).OfType<string>().Distinct().Order(StringComparer.Ordinal)];
    }

    /// <summary>The events by trigger, most first, then by name.</summary>
    public static IReadOnlyDictionary<string, int> ByTrigger(EventFolderResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Events.GroupBy(e => e.Trigger, StringComparer.Ordinal)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
    }

    /// <summary>One line: the events, by trigger, and the unknown setters.</summary>
    public static string Summary(EventFolderResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"scripts {result.Files}, unreadable {result.Unreadable}; events {result.Events.Count} (");
        sb.AppendJoin(", ", ByTrigger(result).Select(p => $"{p.Key} {p.Value}"));
        sb.Append(CultureInfo.InvariantCulture,
            $"); unknown setters {result.Unknowns.Count} distinct, {result.Unknowns.Sum(u => u.Scripts)} call sites");
        return sb.ToString();
    }

    private static string Hex(int flag) => string.Create(CultureInfo.InvariantCulture, $"0x{flag:x}");
}
