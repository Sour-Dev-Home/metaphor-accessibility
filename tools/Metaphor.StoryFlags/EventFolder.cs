using Metaphor.FieldGeometry;
using Metaphor.Features.Field;

namespace Metaphor.StoryFlags;

/// <summary>What reading a folder for events gave: the events, the unknown setters (one per distinct call site, with
/// how many scripts hold it), the scripts read and skipped, and the tables that linked triggers.</summary>
public sealed record EventFolderResult(
    IReadOnlyList<StoryEvent> Events, IReadOnlyList<UnknownSetter> Unknowns, int Files, int Unreadable,
    IReadOnlyDictionary<string, int> Tables);

/// <summary>Reads every script and trigger table under a folder (extracted with Metaphor.CpkExtract) into story events
/// (#1870).</summary>
public static class EventFolder
{
    /// <summary>The events of every script under <paramref name="root"/>; see <see cref="Build"/>.</summary>
    public static EventFolderResult Read(string root)
    {
        var tables = Tables(root, out var counts);
        var scripts = new List<(string, IReadOnlyList<SquirrelFunction>?)>();
        foreach (var file in Directory.EnumerateFiles(root, "*.cnut", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            scripts.Add((Path.GetRelativePath(root, file).Replace('\\', '/'), SquirrelScript.Read(File.ReadAllBytes(file))));
        }
        return Build(scripts, tables) with { Tables = counts };
    }

    /// <summary>Each script's nodes (<see cref="ScriptFolder.FromScript"/>, with its field's hit table) as events
    /// (<see cref="StoryEvents.For"/>). Events of a function no table links (no object) that are the same in several
    /// scripts are one, as <see cref="ScriptFolder.Shared"/> merges them; unknown setters the same in several scripts
    /// are one, with the count.</summary>
    public static EventFolderResult Build(IReadOnlyList<(string Path, IReadOnlyList<SquirrelFunction>? Functions)> scripts,
        TriggerTables tables)
    {
        ArgumentNullException.ThrowIfNull(scripts);
        ArgumentNullException.ThrowIfNull(tables);
        var events = new List<StoryEvent>();
        var unknowns = new List<UnknownSetter>();
        int unreadable = 0, unresolved = 0;
        foreach (var (script, functions) in scripts)
        {
            if (functions is null)
            {
                unreadable++;
                continue;
            }
            var hits = ScriptInventory.Kind(script) == "field/collision" && StoryEvents.FieldOf(script) is { } field &&
                tables.Hits.TryGetValue(field, out var rows) ? rows : null;
            events.AddRange(ScriptFolder.FromScript(script, functions, hits, ref unresolved, unknowns)
                .Select(n => StoryEvents.For(n, tables)));
        }
        var placed = events.Where(e => e.Place?.Kind is not null).ToList();
        foreach (var group in events.Where(e => e.Place?.Kind is null).GroupBy(e => e.Trigger, StringComparer.Ordinal))
        {
            placed.AddRange(ScriptFolder.Shared([.. group.Select(e => e.Node)]).Select(n =>
                new StoryEvent(n, group.Key, n.Script == "*" || StoryEvents.FieldOf(n.Script) is not { } f ? null : new(f))));
        }
        var distinct = unknowns
            .GroupBy(u => (u.Function, u.Call, u.Code))
            .Select(g => g.First() with { Scripts = g.Select(u => u.Script).Distinct().Count() })
            .ToList();
        return new(placed, distinct, scripts.Count, unreadable, new Dictionary<string, int>());
    }

    /// <summary>The hit, door and NPC tables under <paramref name="root"/>, by field (the file name,
    /// <c>f_0150_004</c>); <paramref name="counts"/> says how many of each read.</summary>
    public static TriggerTables Tables(string root, out IReadOnlyDictionary<string, int> counts)
    {
        var tables = new TriggerTables();
        var read = new Dictionary<string, int>(StringComparer.Ordinal) { [".hittbl"] = 0, [".doortbl"] = 0, [".npctbl"] = 0 };
        foreach (var file in Directory.EnumerateFiles(root, "f_*.*tbl", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var field = Path.GetFileNameWithoutExtension(file);
            if (StoryEvents.FieldOf(field) != field)
            {
                continue;
            }
            var extension = Path.GetExtension(file);
            switch (extension)
            {
                case ".hittbl" when FieldExits.ParseTable(File.ReadAllBytes(file)) is { } hits:
                    tables.Hits[field] = hits;
                    break;
                case ".doortbl" when DoorTable.Parse(File.ReadAllBytes(file)) is { } doors:
                    tables.Doors[field] = doors.Select(d => d.Name).ToHashSet(StringComparer.Ordinal);
                    break;
                case ".npctbl" when NpcTable.Parse(File.ReadAllBytes(file)) is { } talks:
                    foreach (var talk in talks)
                    {
                        if (!tables.Talks.TryGetValue(talk.Script, out var list))
                        {
                            tables.Talks[talk.Script] = list = [];
                        }
                        list.Add((field, talk));
                    }
                    break;
                default:
                    continue;
            }
            read[extension]++;
        }
        counts = read;
        return tables;
    }
}
