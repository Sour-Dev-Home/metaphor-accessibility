using System.Globalization;
using System.Text;
using System.Text.Json;
using Metaphor.Features.Field;
using static Metaphor.FieldGeometry.GeometryJson;

namespace Metaphor.FieldGeometry;

/// <summary>A stealth section (#2144): on <see cref="Maps"/>, the trigger volume <see cref="Starts"/> registers a script
/// the game runs when a field enemy discovers the player, and <see cref="Ends"/> unregister it. It lasts while every
/// <see cref="On"/> flag is set and no <see cref="Off"/> flag is.</summary>
public sealed record StealthSection(
    string Field, IReadOnlyList<int> Maps, string Starts, IReadOnlyList<string> Ends, IReadOnlyList<int> On,
    IReadOnlyList<int> Off)
{
    /// <summary>How many stuns end it: the value its start sets the sneak counter to (#2397); null when it sets none.
    /// </summary>
    public int? Count { get; init; }

    /// <summary>The enemies its start registers to be stunned (#2397); empty for a section ended by a volume.</summary>
    public IReadOnlyList<SneakEnemy> Enemies { get; init; } = [];
}

/// <summary>An enemy a stealth section's start registers to be stunned (#2397): its enemy table number, the spawn of the
/// section's field the placement table's row of that number names (null when the row is another field's), the
/// entry-script function its stun runs, and the flag that function's <c>DNG_G_EnemyBreak_Sneak</c> sets for it (null
/// when not read). That a table number is a placement table row's index rests on every number the three sections
/// register naming a row of their own field (docs/findings/dungeon-stages-ended-by-gimmicks-and-battles-static.md);
/// that the game reads it so is [NEEDS VERIFICATION].</summary>
public sealed record SneakEnemy(int Table, int? Spawn, string Stun, int? Flag);

/// <summary>Finds the released fields' stealth sections (#2144) in their collision scripts, on game build 548ddc95…
/// (Steam build 18330018; docs/findings/stealth-section-discover-script-static.md). A section starts at a trigger volume
/// whose function calls <see cref="Register"/> and ends at one that calls <see cref="Unregister"/>, each directly or one
/// level into a function of the script's own (map 145's <c>e_1</c> calls <c>EnemySetUp_ALL</c>); the shared
/// <c>DNG_</c> helpers are not followed, so the library every script carries finds nothing. Its window: the flags the
/// start sets that no end sets or clears, and the flags the ends set that the start doesn't.</summary>
public static class StealthSectionScan
{
    /// <summary>The JSON's format.</summary>
    public const int Format = 1;

    /// <summary>What writes the file, and the finding behind it.</summary>
    public const string Source =
        "tools/Metaphor.FieldGeometry --stealth, docs/findings/stealth-section-discover-script-static.md";

    /// <summary>The script call that names a function for the game to run when a field enemy discovers the player.</summary>
    public const string Register = "FldEntryEnemyDiscoverScript_Register";

    /// <summary>The script call that takes that function back.</summary>
    public const string Unregister = "FldEntryEnemyDiscoverScript_Unregister";

    // The shared dungeon helpers every field script carries a copy of; D7's and the sneak setups register too.
    private const string SharedPrefix = "DNG_";

    /// <summary>The stealth section of a field's world model entry <paramref name="world"/> (one element of a
    /// <c>data/fields/maps</c> file's <c>fields</c>), its collision script through <paramref name="read"/>; null when
    /// it has none, or none with a flag window.</summary>
    public static StealthSection? ForField(JsonElement world, Func<string, byte[]?> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        var field = world.GetProperty("field").GetString() ?? "";
        var (a, b) = (int.Parse(field[2..6], CultureInfo.InvariantCulture), int.Parse(field[7..], CultureInfo.InvariantCulture));
        if (read(FieldExits.ScriptPath(a, b)) is not { } bytes || SquirrelScript.Read(bytes) is not { } functions)
        {
            return null;
        }
        // The first function of a name is the field's own; a shared library copied in later doesn't replace it.
        var byName = new Dictionary<string, SquirrelFunction>(StringComparer.Ordinal);
        foreach (var f in functions.Where(f => f.Name is not null))
        {
            byName.TryAdd(f.Name!, f);
        }
        var volumes = world.GetProperty("volumes").EnumerateArray()
            .Select(v => v.GetProperty("function").GetString()).OfType<string>().Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Select(name => (Name: name, Calls: byName.TryGetValue(name, out var f) ? Reach(f, byName) : []))
            .ToList();
        var starts = volumes.Where(v => v.Calls.Any(c => c.Name == Register)).ToList();
        var ends = volumes.Where(v => v.Calls.Any(c => c.Name == Unregister) && !v.Calls.Any(c => c.Name == Register))
            .ToList();
        if (starts.Count != 1 || ends.Count == 0)
        {
            return null;
        }
        var endSets = ends.SelectMany(e => Numbers(e.Calls, "BitOn")).ToHashSet();
        var endClears = ends.SelectMany(e => Numbers(e.Calls, "BitOff")).ToHashSet();
        var startSets = Numbers(starts[0].Calls, "BitOn").ToHashSet();
        List<int> on = [.. startSets.Where(f => !endSets.Contains(f) && !endClears.Contains(f)).Order()];
        List<int> off = [.. endSets.Where(f => !startSets.Contains(f)).Order()];
        if (on.Count == 0 || off.Count == 0)
        {
            return null;
        }
        var maps = world.GetProperty("maps").EnumerateArray().Select(m => m.GetInt32()).ToList();
        return new(field, maps, starts[0].Name, [.. ends.Select(e => e.Name)], on, off);
    }

    /// <summary>The stealth sections of <paramref name="worlds"/>, the fields with none left out: a trigger volume's,
    /// else one registered on entry (<see cref="StealthSectionEntryScan"/>, #2384).</summary>
    public static IReadOnlyList<StealthSection> Build(IEnumerable<JsonElement> worlds, Func<string, byte[]?> read)
    {
        ArgumentNullException.ThrowIfNull(worlds);
        return [.. worlds.Select(w => ForField(w, read) ??
            StealthSectionEntryScan.ForField(w, read, StealthSectionEntryScan.Sources)).OfType<StealthSection>()];
    }

    /// <summary>The sections as our JSON, a line each.</summary>
    public static string Write(IReadOnlyList<StealthSection> sections)
    {
        ArgumentNullException.ThrowIfNull(sections);
        static string Flags(IEnumerable<int> flags) => "[" + string.Join(", ", flags.Select(f => Flag(f))) + "]";
        var text = new StringBuilder();
        text.Append("{\n  \"format\": ").Append(Int(Format)).Append(",\n  \"build\": ").Append(Str(GeometryJson.Build))
            .Append(",\n  \"source\": ").Append(Str(Source)).Append(",\n  \"sections\": [");
        for (var i = 0; i < sections.Count; i++)
        {
            var s = sections[i];
            text.Append(i == 0 ? "\n" : ",\n").Append("    {\"field\": ").Append(Str(s.Field)).Append(", \"maps\": [")
                .AppendJoin(", ", s.Maps.Select(Int)).Append("], \"starts\": ").Append(Str(s.Starts))
                .Append(", \"ends\": [").AppendJoin(", ", s.Ends.Select(Str)).Append("], \"on\": ").Append(Flags(s.On))
                .Append(", \"off\": ").Append(Flags(s.Off));
            if (s.Enemies.Count > 0)
            {
                text.Append(", \"count\": ").Append(s.Count is { } count ? Int(count) : "null").Append(", \"enemies\": [")
                    .AppendJoin(", ", s.Enemies.Select(e => "{\"table\": " + Int(e.Table) + ", \"spawn\": " +
                        (e.Spawn is { } spawn ? Int(spawn) : "null") + ", \"stun\": " + Str(e.Stun) + ", \"flag\": " +
                        (e.Flag is { } flag ? Flag(flag) : "null") + "}"))
                    .Append(']');
            }
            text.Append('}');
        }
        text.Append(sections.Count == 0 ? "]" : "\n  ]").Append("\n}\n");
        return text.ToString();
    }

    // A function's calls, then those of each of the script's own functions it calls, one level down.
    private static List<ScriptCall> Reach(SquirrelFunction function, Dictionary<string, SquirrelFunction> byName)
    {
        var calls = ScriptCallArgs.Read(function).ToList();
        foreach (var call in calls.ToList())
        {
            if (call.Name != function.Name && !call.Name.StartsWith(SharedPrefix, StringComparison.Ordinal) &&
                byName.TryGetValue(call.Name, out var local))
            {
                calls.AddRange(ScriptCallArgs.Read(local));
            }
        }
        return calls;
    }

    private static IEnumerable<int> Numbers(IEnumerable<ScriptCall> calls, string name) =>
        calls.Where(c => c.Name == name).Select(c => c.Number(0)).OfType<long>().Select(n => (int)n);
}
