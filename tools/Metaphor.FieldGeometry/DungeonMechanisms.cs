using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.Features.Field;
using static Metaphor.FieldGeometry.GeometryJson;

namespace Metaphor.FieldGeometry;

/// <summary>What a mechanism waits for, as its script tests it: story flags read with <c>BitGet</c> (on or off isn't
/// read), bag items with <c>GetBagItem</c>, quests with <c>Quest_GetStatus</c>, and whether it asks which side of the
/// door the player is on (<paramref name="Side"/>: <c>DNG_G_LockedDoorAccess</c> or <c>FldDoorIsPlayerInFront</c>).
/// </summary>
public sealed record MechanismNeeds(IReadOnlyList<int> Flags, IReadOnlyList<int> Items, IReadOnlyList<int> Quests,
    bool Side);

/// <summary>One mechanism of a field: its <paramref name="Kind"/> (<see cref="DungeonMechanisms.Kinds"/>), the thing
/// it is (<paramref name="Source"/>: <c>.hit</c>, <c>door</c>, <c>.gmk</c>, <c>.obj</c>, <c>chest</c>, <c>gather</c>,
/// <c>.act</c>), where it stands and on which walkable area, the script function the game runs for it, what that
/// function waits for, the flags it sets, the gimmicks it changes (<paramref name="Targets"/>), the maps a lift stops
/// at, and for an action spot its landing, the landing's area and the flag it waits for; the flags it turns off
/// (<paramref name="Clears"/>), and for a lock or a lift what opens it (<see cref="MechanismGate.Opens"/>, null when
/// unread).</summary>
public sealed record Mechanism(string Kind, string Source, string Name, Vector3? At, int? Area, string? Script,
    string? Function, MechanismNeeds Needs, IReadOnlyList<int> Sets, IReadOnlyList<string> Targets,
    IReadOnlyList<int> Maps, Vector3? Land = null, int? LandArea = null, int? Flag = null,
    IReadOnlyList<int>? Clears = null, IReadOnlyList<IReadOnlyList<string>>? Opens = null);

/// <summary>A field's mechanisms.</summary>
public sealed record FieldMechanisms(string Field, IReadOnlyList<int> Maps, IReadOnlyList<Mechanism> Mechanisms);

/// <summary>Dungeon mechanisms (#2192): each released field's lifts, locked doors, switches, walk-in triggers that
/// change gimmicks, and action spots (jumps up, drops, dash jumps), read from its scripts by the shared <c>DNG_G_</c>
/// helpers they call and from the world model's action spots. On game build 548ddc95… (Steam build 18330018;
/// docs/findings/dungeon-mechanisms-static.md).</summary>
public static class DungeonMechanisms
{
    /// <summary>The file's format version.</summary>
    public const int Format = 1;

    /// <summary>What the file is made by and from.</summary>
    public const string Source = "tools/Metaphor.FieldGeometry --mechanisms, docs/findings/dungeon-mechanisms-static.md";

    /// <summary>The values the finding hasn't settled.</summary>
    public static IReadOnlyList<string> Unverified { get; } = ["needs", "targets", "switch", "trigger", "warp"];

    /// <summary>A lift's ride: the party rides a gimmick to another map (docs/findings/map-169-lift-changes-maps-static.md).
    /// </summary>
    public const string Lift = "lift";

    /// <summary>A door or slide-door warp to another place.</summary>
    public const string Warp = "warp";

    /// <summary>A door whose script locks or unlocks it.</summary>
    public const string Lock = "lock";

    /// <summary>A door whose script calls <c>SeqCallCalendar</c>: the calendar moves on through it. Map 574's
    /// <c>door_0002</c> ends the dungeon (#2345, docs/findings/ladders-join-the-warship-decks-static.md).</summary>
    public const string End = "end";

    /// <summary>A thing the player uses that changes gimmicks.</summary>
    public const string Switch = "switch";

    /// <summary>A volume the player walks into that changes gimmicks.</summary>
    public const string Trigger = "trigger";

    /// <summary>Action spot kinds 1, 2, 3 (docs/findings/field-action-spots-join-areas-static.md) and 6, the jump the
    /// game starts on entry (docs/findings/field-action-spot-kind-6-jumps-on-entry-static.md); any other kind is
    /// <c>spot</c>.</summary>
    public const string JumpUp = "jump-up", Drop = "drop", DashJump = "dash-jump", AutoJump = "auto-jump", Spot = "spot";

    /// <summary>Every kind, in the order a field lists them.</summary>
    public static IReadOnlyList<string> Kinds { get; } = [Lift, Warp, Lock, End, Switch, Trigger, JumpUp, Drop, DashJump, AutoJump, Spot];

    // The shared helpers, by what calling one makes a function (docs/findings/dungeon-mechanisms-static.md).
    private static readonly HashSet<string> LiftHelpers = new(StringComparer.Ordinal) { "DNG_G_D4elevater" };

    private static readonly HashSet<string> WarpHelpers = new(StringComparer.Ordinal)
    {
        "DNG_G_SlideDoorWarp_ele", "DNG_G_SlideDoorWarp_ele_D8", "DNG_G_SlideDoorWarp_mayadoor", "DNG_G_StairsWarp_D8",
    };

    private static readonly HashSet<string> LockCalls = new(StringComparer.Ordinal)
    {
        "DNG_G_Doorlocked", "DNG_G_LockedDoorAccess", "DNG_G_Doorscanner", "DNG_G_Doorscanner2", "FldDoorSetLockState",
    };

    private const string EndCall = "SeqCallCalendar";

    private static readonly HashSet<string> SideCalls = new(StringComparer.Ordinal)
    {
        "DNG_G_LockedDoorAccess", "FldDoorIsPlayerInFront",
    };

    // Calls whose first argument names the gimmick or object they change.
    private static readonly HashSet<string> TargetCalls = new(StringComparer.Ordinal)
    {
        "DNG_G_AnimChange", "DNG_G_AnimChangeAndTime", "DNG_G_AnimChangeloop", "FldGmcGetUidByLayoutName",
        "FldObjGetUidByLayoutName",
    };

    // The script folders whose functions take a placed thing's name, and the things each serves.
    private static readonly (string Folder, string Source)[] Folders =
    [
        ("collision", ".hit"), ("door", "door"), ("gimmick", ".gmk"), ("obj", ".obj"), ("tbox", "chest"), ("gather", "gather"),
    ];

    /// <summary>A field's mechanisms from its world model entry <paramref name="world"/> (one element of a
    /// <c>data/fields/maps</c> file's <c>fields</c>) and its scripts through <paramref name="read"/> (null for a file
    /// the archive hasn't). A lift's <see cref="Mechanism.Maps"/> are filled by <see cref="Build"/>.</summary>
    public static FieldMechanisms ForField(JsonElement world, Func<string, byte[]?> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        var field = world.GetProperty("field").GetString() ?? "";
        var (a, b) = (int.Parse(field[2..6], CultureInfo.InvariantCulture), int.Parse(field[7..], CultureInfo.InvariantCulture));
        var maps = world.GetProperty("maps").EnumerateArray().Select(m => m.GetInt32()).ToList();
        var things = Things(world).ToList();
        var found = new List<Mechanism>();
        foreach (var (folder, source) in Folders)
        {
            var script = folder == "collision" ? FieldExits.ScriptPath(a, b) : ScriptPath(folder, a, b);
            if (read(script) is not { } bytes || SquirrelScript.Read(bytes) is not { } functions)
            {
                continue;
            }
            // The first function of a name is the field's own; a shared library copied in later doesn't replace it.
            var byName = new Dictionary<string, SquirrelFunction>(StringComparer.Ordinal);
            foreach (var f in functions.Where(f => f.Name is not null))
            {
                byName.TryAdd(f.Name!, f);
            }
            var link = folder == "collision" ? "collision/" + MapIconPoints.FieldName(a, b) : ScriptName(folder, a, b);
            foreach (var thing in things.Where(t => t.Source == source && t.Function is not null))
            {
                if (byName.TryGetValue(thing.Function!, out var function) &&
                    Classify(thing, link, function, byName) is { } mechanism)
                {
                    found.Add(mechanism);
                }
            }
        }
        found.AddRange(Spots(world));
        var ordered = found.OrderBy(m => Kinds.ToList().IndexOf(m.Kind)).ThenBy(m => m.Name, StringComparer.Ordinal)
            .ThenBy(m => m.Source, StringComparer.Ordinal).ToList();
        return new(field, maps, ordered);
    }

    /// <summary>The mechanisms of <paramref name="worlds"/>, the fields with none left out; each lift lists the maps of
    /// every field among them whose lift calls the same helper, as the four of map 169's finding share one.</summary>
    public static IReadOnlyList<FieldMechanisms> Build(IEnumerable<JsonElement> worlds, Func<string, byte[]?> read)
    {
        ArgumentNullException.ThrowIfNull(worlds);
        var fields = worlds.Select(w => ForField(w, read)).Where(f => f.Mechanisms.Count > 0).ToList();
        var stops = fields.SelectMany(f => f.Mechanisms.Where(m => m.Kind == Lift).Select(m => (m.Maps[0], f.Maps)))
            .GroupBy(s => s.Item1).ToDictionary(g => g.Key, g => g.SelectMany(s => s.Maps).Distinct().Order().ToList());
        return [.. fields.Select(f => f with
        {
            Mechanisms = [.. f.Mechanisms.Select(m => m.Kind == Lift ? m with { Maps = stops[m.Maps[0]] } : m)],
        })];
    }

    // A function's mechanism, or null when it is none. A lift carries its helper's index in Maps until Build.
    private static Mechanism? Classify((string Source, string Name, string? Function, Vector3? At, int? Area) thing,
        string script, SquirrelFunction function, Dictionary<string, SquirrelFunction> byName)
    {
        var calls = ScriptCallArgs.Read(function).ToList();
        // One level into the script's own lower-case functions (b2 calls barrier, e_3 calls check_player); the
        // shared helpers (DNG_G_, upper case, _wait) are read only by name.
        var followed = false;
        foreach (var call in calls.ToList())
        {
            if (call.Name != function.Name && call.Name.Length > 0 && char.IsLower(call.Name[0]) &&
                byName.TryGetValue(call.Name, out var local))
            {
                calls.AddRange(ScriptCallArgs.Read(local));
                followed = true;
            }
        }
        var names = calls.Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
        var targets = calls.Where(c => TargetCalls.Contains(c.Name)).Select(c => c.Text(0)).OfType<string>()
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        var lift = LiftHelpers.Where(names.Contains).Order(StringComparer.Ordinal).FirstOrDefault();
        var kind = lift is not null ? Lift
            : names.Overlaps(WarpHelpers) ? Warp
            : thing.Source == "door" && names.Overlaps(LockCalls) ? Lock
            : thing.Source == "door" && names.Contains(EndCall) ? End
            // A door's gimmicks without a lock are a side of its opening (map 138's door_0001 names a sound), not a switch.
            : targets.Count > 0 && thing.Source != "door" ? (thing.Source == ".hit" ? Trigger : Switch)
            : null;
        if (kind is null)
        {
            return null;
        }
        List<int> Numbers(string call) => calls.Where(c => c.Name == call).Select(c => c.Number(0)).OfType<long>()
            .Select(n => (int)n).Distinct().Order().ToList();
        var needs = new MechanismNeeds(Numbers("BitGet"), Numbers("GetBagItem"), Numbers("Quest_GetStatus"),
            names.Overlaps(SideCalls));
        IReadOnlyList<int> maps = lift is null ? [] : [LiftHelpers.Order(StringComparer.Ordinal).ToList().IndexOf(lift)];
        // The gate is read from the function alone, so not when its own lower-case functions hold part of it.
        var opens = kind is Lock or Lift && !followed ? MechanismGate.Opens(function, needs) : null;
        return new(kind, thing.Source, thing.Name, thing.At, thing.Area, script, function.Name, needs, Numbers("BitOn"),
            targets, maps, Clears: Numbers("BitOff"), Opens: opens);
    }

    private static IEnumerable<Mechanism> Spots(JsonElement world)
    {
        MechanismNeeds none = new([], [], [], false);
        // A field with no action spots writes no "crossings".
        if (!world.TryGetProperty("crossings", out var crossings))
        {
            yield break;
        }
        foreach (var c in crossings.EnumerateArray())
        {
            var kind = c.GetProperty("kind").GetInt32() switch { 1 => JumpUp, 2 => Drop, 3 => DashJump, 6 => AutoJump, _ => Spot };
            yield return new(kind, ".act", c.GetProperty("name").GetString() ?? "", Vec3(c.GetProperty("at")),
                OptInt(c, "area"), null, null, none, [], [], [], Vec3(c.GetProperty("land")), OptInt(c, "landArea"),
                c.GetProperty("flag").GetString() is { } flag ? int.Parse(flag[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture) : null);
        }
    }

    // Every placed thing a script folder serves: volumes by their function, doors, gimmicks, objects, chests and
    // gather points by their name.
    private static IEnumerable<(string Source, string Name, string? Function, Vector3? At, int? Area)> Things(JsonElement world)
    {
        foreach (var v in world.GetProperty("volumes").EnumerateArray())
        {
            yield return (".hit", v.GetProperty("name").GetString() ?? "", v.GetProperty("function").GetString(),
                Vec3(v.GetProperty("at")), OptInt(v, "area"));
        }
        foreach (var d in world.GetProperty("doors").EnumerateArray())
        {
            var name = d.GetProperty("name").GetString() ?? "";
            yield return ("door", name, name, d.GetProperty("at").ValueKind == JsonValueKind.Array ? Vec3(d.GetProperty("at")) : null, null);
        }
        foreach (var o in world.GetProperty("objects").EnumerateArray())
        {
            var name = o.GetProperty("name").GetString() ?? "";
            var source = o.GetProperty("kind").GetString() switch
            {
                PlacedObjects.Chest => "chest",
                PlacedObjects.Gather => "gather",
                _ => o.GetProperty("source").GetString() is ".gmk" or ".obj" ? o.GetProperty("source").GetString() : null,
            };
            if (source is not null)
            {
                yield return (source, name, name, Vec3(o.GetProperty("at")), OptInt(o, "area"));
            }
        }
    }

    private static Vector3 Vec3(JsonElement e) =>
        new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());

    private static int? OptInt(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;

    private static string ScriptName(string folder, int a, int b) =>
        string.Create(CultureInfo.InvariantCulture, $"{folder}/{folder}_{a:0000}_{b:000}");

    private static string ScriptPath(string folder, int a, int b) => $"{ScriptRoot}{ScriptName(folder, a, b)}.cnut";

    /// <summary>Every flag a mechanism waits for: its script's <c>BitGet</c>s and an action spot's flag.</summary>
    public static IReadOnlySet<int> NeededFlags(IEnumerable<FieldMechanisms> fields) =>
        fields.SelectMany(f => f.Mechanisms).SelectMany(m => m.Needs.Flags.Concat(m.Flag is { } flag ? [flag] : []))
            .ToHashSet();

    /// <summary>Where each of <paramref name="flags"/> is set with a constant <c>BitOn</c> among the scripts at
    /// <paramref name="scripts"/> (archive paths): <c>folder/file function</c>, the archive's
    /// <c>COMMON/field/source/script/</c> and <c>.cnut</c> left off. A function of one name that sets it in several
    /// scripts (a shared helper copied into each) is one entry, <c>function (n scripts)</c>.</summary>
    public static IReadOnlyDictionary<int, IReadOnlyList<string>> Setters(IEnumerable<string> scripts,
        Func<string, byte[]?> read, IReadOnlySet<int> flags)
    {
        ArgumentNullException.ThrowIfNull(scripts);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(flags);
        var sites = new List<(int Flag, string Script, string Function)>();
        foreach (var path in scripts.Order(StringComparer.Ordinal))
        {
            if (read(path) is not { } bytes || SquirrelScript.Read(bytes) is not { } functions)
            {
                continue;
            }
            var name = path.Replace(ScriptRoot, "", StringComparison.Ordinal).Replace(".cnut", "", StringComparison.Ordinal);
            foreach (var f in functions.Where(f => f.Name is not null))
            {
                sites.AddRange(ScriptCallArgs.Read(f).Where(c => c.Name == "BitOn" && c.Number(0) is { } n && flags.Contains((int)n))
                    .Select(c => ((int)c.Number(0)!.Value, name, f.Name!)));
            }
        }
        return sites.Distinct().GroupBy(s => s.Flag).ToDictionary(g => g.Key, g => (IReadOnlyList<string>)
            [.. g.GroupBy(s => s.Function).Select(fn => fn.Select(s => s.Script).Distinct().Count() is var n && n > 1
                    ? string.Create(CultureInfo.InvariantCulture, $"{fn.Key} ({n} scripts)")
                    : $"{fn.First().Script} {fn.Key}").Order(StringComparer.Ordinal)]);
    }

    private const string ScriptRoot = "COMMON/field/source/script/";

    /// <summary>The mechanisms as our JSON: a line per mechanism, then each needed flag's setters (null when none
    /// were read).</summary>
    public static string Write(IReadOnlyList<FieldMechanisms> fields,
        IReadOnlyDictionary<int, IReadOnlyList<string>>? setters = null)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var text = new StringBuilder();
        text.Append("{\n  \"format\": ").Append(Int(Format)).Append(",\n  \"build\": ").Append(Str(GeometryJson.Build))
            .Append(",\n  \"source\": ").Append(Str(Source)).Append(",\n  \"unverified\": [")
            .AppendJoin(", ", Unverified.Select(Str)).Append("],\n  \"fields\": [");
        for (var f = 0; f < fields.Count; f++)
        {
            var field = fields[f];
            text.Append(f == 0 ? "\n" : ",\n").Append("    {\"field\": ").Append(Str(field.Field)).Append(", \"maps\": [")
                .AppendJoin(", ", field.Maps.Select(Int)).Append("], \"mechanisms\": [");
            for (var m = 0; m < field.Mechanisms.Count; m++)
            {
                text.Append(m == 0 ? "\n" : ",\n").Append("      ").Append(Line(field.Mechanisms[m]));
            }
            text.Append(field.Mechanisms.Count == 0 ? "]}" : "\n    ]}");
        }
        text.Append(fields.Count == 0 ? "]" : "\n  ]");
        if (setters is not null)
        {
            var flags = NeededFlags(fields).Order().ToList();
            text.Append(",\n  \"setters\": {");
            text.AppendJoin(",", flags.Select(f => $"\n    {Flag(f)}: [{string.Join(", ", (setters.GetValueOrDefault(f) ?? []).Select(Str))}]"));
            text.Append(flags.Count == 0 ? "}" : "\n  }");
        }
        text.Append("\n}\n");
        return text.ToString();
    }

    private static string Line(Mechanism m)
    {
        var at = m.At is { } p ? Vec(p) : "null";
        var head = $"{{\"kind\": {Str(m.Kind)}, \"source\": {Str(m.Source)}, \"name\": {Str(m.Name)}, \"at\": {at}, " +
            $"\"area\": {Opt(m.Area)}";
        if (m.Source == ".act")
        {
            return head + $", \"land\": {(m.Land is { } l ? Vec(l) : "null")}, \"landArea\": {Opt(m.LandArea)}, \"flag\": {Flag(m.Flag)}}}";
        }
        static string Flags(IEnumerable<int> flags) => "[" + string.Join(", ", flags.Select(f => Flag(f))) + "]";
        return head + $", \"script\": {OptStr(m.Script)}, \"function\": {OptStr(m.Function)}, \"needs\": {{\"flags\": {Flags(m.Needs.Flags)}, " +
            $"\"items\": [{string.Join(", ", m.Needs.Items.Select(Int))}], \"quests\": [{string.Join(", ", m.Needs.Quests.Select(Int))}], " +
            $"\"side\": {Bool(m.Needs.Side)}}}, \"sets\": {Flags(m.Sets)}, \"targets\": [{string.Join(", ", m.Targets.Select(Str))}], " +
            $"\"maps\": [{string.Join(", ", m.Maps.Select(Int))}], \"clears\": {Flags(m.Clears ?? [])}, " +
            $"\"opensWith\": {(m.Opens is { } o ? "[" + string.Join(", ", o.Select(set => "[" + string.Join(", ", set.Select(Str)) + "]")) + "]" : "null")}}}";
    }
}
