using System.Text.Json;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>Where a stealth section registered outside a trigger volume starts and ends (#2384): the script and the
/// function that registers its discover scripts, and the function that ends it, in that script's copy.</summary>
public sealed record StealthEntrySource(string Field, string Script, string Start, string End);

/// <summary>Finds the stealth sections a field registers on map entry or from a talk rather than from a trigger volume
/// (#2384), on game build 548ddc95… (Steam build 18330018; docs/findings/stealth-section-discover-script-static.md).
/// Dungeon 7 (<c>f_0156</c>) does this through the shared <c>DNG_</c> helpers, so its start and end functions come from
/// the finding as <see cref="Sources"/>; its flags are read from the scripts. The start must still reach
/// <see cref="StealthSectionScan.Register"/> within <see cref="Depth"/> calls. Its window: the flags the start sets
/// that the end clears, and the flags the end sets that no other function of the script sets.</summary>
public static class StealthSectionEntryScan
{
    /// <summary>How many calls deep the start may reach the registration: map 212's NPC talk calls
    /// <c>DNG_G_D7_NPC_TALKEDEVENT</c>, which calls <c>DNG_G_EnemySetUp_Sneak</c>, which registers.</summary>
    public const int Depth = 2;

    /// <summary>The shared helper a sneak section's start registers each enemy with:
    /// <c>DNG_G_EnemySetUp_Sneak(Hakken&lt;n&gt;, Break&lt;n&gt;, &lt;enemy table no&gt;)</c>.</summary>
    public const string SetUp = "DNG_G_EnemySetUp_Sneak";

    /// <summary>The shared helper an enemy's stun runs: <c>DNG_G_EnemyBreak_Sneak(&lt;table no&gt;, &lt;flag&gt;, ...)</c>,
    /// which counts <see cref="Counter"/> down.</summary>
    public const string Break = "DNG_G_EnemyBreak_Sneak";

    /// <summary>The counter a sneak section's start sets to its enemies' number.</summary>
    public const int Counter = 0xeb;

    /// <summary>Dungeon 7's three sneak sections: an NPC's talk on map 212 starts the first, the entry scene on maps 215
    /// and 217 the others; <c>DNG_G_EnemyBreak_Sneak</c> calls the map's <c>DNG_G_D7_&lt;n&gt;_EN_END</c> when the last
    /// enemy is stunned.</summary>
    public static IReadOnlyList<StealthEntrySource> Sources { get; } =
    [
        new("f_0156_002", "npc/npc_D07_02_01_2", "talk01", "DNG_G_D7_2_EN_END"),
        new("f_0156_005", "init/fini_0156_005", "pre_fadein_init", "DNG_G_D7_5_EN_END"),
        new("f_0156_007", "init/fini_0156_007", "pre_fadein_init", "DNG_G_D7_7_EN_END"),
    ];

    /// <summary>The entry-registered section of the world model entry <paramref name="world"/>, its script through
    /// <paramref name="read"/>, from <paramref name="sources"/>; null when the field has no source, or its scripts no
    /// longer bear one out.</summary>
    public static StealthSection? ForField(JsonElement world, Func<string, byte[]?> read,
        IEnumerable<StealthEntrySource> sources)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(sources);
        var field = world.GetProperty("field").GetString() ?? "";
        if (sources.FirstOrDefault(s => s.Field == field) is not { } source ||
            read(ScriptDumpRun.ScriptPath(source.Script)) is not { } bytes ||
            SquirrelScript.Read(bytes) is not { } functions)
        {
            return null;
        }
        var byName = new Dictionary<string, SquirrelFunction>(StringComparer.Ordinal);
        foreach (var f in functions.Where(f => f.Name is not null))
        {
            byName.TryAdd(f.Name!, f);
        }
        if (!byName.TryGetValue(source.Start, out var start) || !byName.TryGetValue(source.End, out var end))
        {
            return null;
        }
        var startCalls = Reach(start, byName);
        if (!startCalls.Any(c => c.Name == StealthSectionScan.Register))
        {
            return null;
        }
        var endCalls = ScriptCallArgs.Read(end).ToList();
        var startSets = Numbers(startCalls, "BitOn").ToHashSet();
        var otherSets = byName.Values.Where(f => f != end).SelectMany(f => Numbers(ScriptCallArgs.Read(f), "BitOn"))
            .ToHashSet();
        List<int> on = [.. Numbers(endCalls, "BitOff").Where(startSets.Contains).Distinct().Order()];
        List<int> off = [.. Numbers(endCalls, "BitOn").Where(f => !otherSets.Contains(f)).Distinct().Order()];
        if (on.Count == 0 || off.Count == 0)
        {
            return null;
        }
        var maps = world.GetProperty("maps").EnumerateArray().Select(m => m.GetInt32()).ToList();
        return new(field, maps, source.Script + " " + source.Start, [source.End], on, off)
        {
            Count = startCalls.Where(c => c.Name == "CounterSet" && c.Number(0) == Counter).Select(c => c.Number(1))
                .OfType<long>().Select(n => (int?)n).FirstOrDefault(),
            Enemies = Enemies(field, startCalls, read),
        };
    }

    // The enemies the start registers (#2397), each with its spawn by the placement table and its stun's flag by the
    // field's entry script.
    private static List<SneakEnemy> Enemies(string field, List<ScriptCall> startCalls, Func<string, byte[]?> read)
    {
        var rows = read(EnemyPlacementTable.Path) is { } table ? EnemyPlacementTable.Parse(table) : null;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);
        if (read(ScriptDumpRun.ScriptPath("entry/entry_" + field[2..])) is { } bytes && SquirrelScript.Read(bytes) is { } functions)
        {
            foreach (var f in functions.Where(f => f.Name is not null))
            {
                if (ScriptCallArgs.Read(f).Where(c => c.Name == Break).Select(c => c.Number(1)).FirstOrDefault() is { } flag)
                {
                    flags.TryAdd(f.Name!, (int)flag);
                }
            }
        }
        return [.. startCalls.Where(c => c.Name == SetUp && c.Text(1) is not null && c.Number(2) is not null)
            .Select(c => (Stun: c.Text(1)!, Table: (int)c.Number(2)!.Value))
            .DistinctBy(e => e.Table)
            .Select(e => new SneakEnemy(e.Table,
                rows is not null && e.Table >= 0 && e.Table < rows.Count && rows[e.Table].Field == field ? rows[e.Table].Spawn : null,
                e.Stun, flags.TryGetValue(e.Stun, out var flag) ? flag : null))];
    }

    // A function's calls, then those of each function of the script it calls, down to Depth calls deep.
    private static List<ScriptCall> Reach(SquirrelFunction start, Dictionary<string, SquirrelFunction> byName)
    {
        var calls = new List<ScriptCall>();
        var seen = new HashSet<string>(StringComparer.Ordinal) { start.Name ?? "" };
        var level = new List<SquirrelFunction> { start };
        for (var depth = 0; depth <= Depth && level.Count > 0; depth++)
        {
            var next = new List<SquirrelFunction>();
            foreach (var call in level.SelectMany(ScriptCallArgs.Read))
            {
                calls.Add(call);
                if (byName.TryGetValue(call.Name, out var callee) && seen.Add(call.Name))
                {
                    next.Add(callee);
                }
            }
            level = next;
        }
        return calls;
    }

    private static IEnumerable<int> Numbers(IEnumerable<ScriptCall> calls, string name) =>
        calls.Where(c => c.Name == name).Select(c => c.Number(0)).OfType<long>().Select(n => (int)n);
}
