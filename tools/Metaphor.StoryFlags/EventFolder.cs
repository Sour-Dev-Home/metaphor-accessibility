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
            var callers = ScriptInventory.Kind(script) is "field/gimmick" or "field/npc" ? Callers(functions) : null;
            var registers = Registers(functions);
            events.AddRange(ScriptFolder.FromScript(script, functions, hits, ref unresolved, unknowns)
                .Select(n => StoryEvents.For(n, tables, callers) is var e && registers.TryGetValue(n.Function, out var battles)
                    ? e with { Registers = battles }
                    : e));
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

    /// <summary>The script call that registers an entry-script function as the battle a field's enemies start
    /// (<c>gimmick_0155_007</c>'s <c>s_3</c> registers <c>e_2</c>, game build 548ddc95, #2397).</summary>
    public const string RegisterBattle = "FldEntryEnemyCheckScript_Register";

    // By function, the battles it registers by name (RegisterBattle's first argument), each once.
    private static Dictionary<string, IReadOnlyList<string>> Registers(IReadOnlyList<SquirrelFunction> functions) =>
        functions
            .Where(f => f.Name is not null)
            .Select(f => (f.Name, Battles: ScriptCalls.Read(f).Named.Where(call => call.Name == RegisterBattle)
                .Select(call => call.First).OfType<string>().Distinct(StringComparer.Ordinal).ToList()))
            .Where(pair => pair.Battles.Count > 0)
            .GroupBy(pair => pair.Name!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.First().Battles, StringComparer.Ordinal);

    // By function, the functions of the same script that call it by name (ScriptCalls), each once.
    private static Dictionary<string, IReadOnlyList<string>> Callers(IReadOnlyList<SquirrelFunction> functions)
    {
        var defined = functions.Select(f => f.Name).OfType<string>().ToHashSet(StringComparer.Ordinal);
        return functions
            .Where(f => f.Name is not null)
            .SelectMany(f => ScriptCalls.Read(f).Named.Select(call => (Callee: call.Name, Caller: f.Name!)))
            .Where(pair => defined.Contains(pair.Callee) && pair.Callee != pair.Caller)
            .GroupBy(pair => pair.Callee, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)[.. g.Select(pair => pair.Caller).Distinct(StringComparer.Ordinal)],
                StringComparer.Ordinal);
    }

    /// <summary>The files under <paramref name="root"/> matching <paramref name="pattern"/>, in path order, but none
    /// in a <c>layout_old</c> folder: it holds older copies of some fields' tables (30 <c>.hittbl</c> differ from
    /// <c>layout</c>'s), which would replace the current ones, as they sort after them.</summary>
    private static IEnumerable<string> Current(string root, string pattern) =>
        Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories)
            .Where(f => !f.Replace('\\', '/').Contains("/layout_old/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

    /// <summary>The hit, door and NPC tables and the gimmick records under <paramref name="root"/>, by field (the file
    /// name, <c>f_0150_004</c>); <paramref name="counts"/> says how many of each read.</summary>
    public static TriggerTables Tables(string root, out IReadOnlyDictionary<string, int> counts)
    {
        var tables = new TriggerTables();
        var read = new Dictionary<string, int>(StringComparer.Ordinal) { [".hittbl"] = 0, [".doortbl"] = 0, [".npctbl"] = 0 };
        foreach (var file in Current(root, "f_*.*tbl"))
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
        // A .gmk is the layout shape LayoutRecords reads (docs/findings/world-model-objects-static.md); a gimmick
        // function named as a record of its field is linked to it (docs/findings/story-events-from-scripts-static.md).
        read[".gmk"] = 0;
        foreach (var file in Current(root, "f_*.gmk"))
        {
            var field = Path.GetFileNameWithoutExtension(file);
            if (StoryEvents.FieldOf(field) != field || LayoutRecords.Parse(File.ReadAllBytes(file), "GMK") is not { } records)
            {
                continue;
            }
            tables.Gimmicks[field] = records.Select(r => r.Name).ToHashSet(StringComparer.Ordinal);
            read[".gmk"]++;
        }
        // The quest people's talks, which no .npctbl names (QuestNpcTable): the rows linked to a field.
        read[QuestNpcTable.FileName] = QuestNpcTable.LinkFrom(root, tables);
        counts = read;
        return tables;
    }
}
