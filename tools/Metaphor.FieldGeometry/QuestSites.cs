using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>A field script's function that reads or sets a quest by a constant number: the quest, the field the
/// script belongs to, the script (<c>door/door_0184_002</c>), the function, the call and, when the world model places
/// the thing the function serves (a door, a gathering point, a gimmick, a volume), where it is.</summary>
public sealed record QuestSite(int Quest, string Field, string Script, string Function, string Call, Vector3? At);

/// <summary>Finds where the fields' own scripts read or set each quest (#2194): every call of <see cref="Calls"/> whose
/// first argument is a constant, in a script named for a field (<c>init/fini_0184_002</c>, <c>door/door_0184_002</c>,
/// <c>entry_</c>, <c>gather_</c>, <c>gimmick_</c>, <c>collision/f_</c>). A function found with the same name and the
/// same quest calls in <see cref="SharedAt"/> or more scripts is a shared helper copied into each and names no place;
/// it is left out (docs/findings/quests-and-bounties-static.md). On game build 548ddc95… (Steam build 18330018).</summary>
public static partial class QuestSites
{
    /// <summary>The quest calls read: a status read, the state setters and the progression and destination calls.</summary>
    public static IReadOnlySet<string> Calls { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "Quest_GetStatus", "Quest_GetProgression", "Quest_GetRemainDays", "Quest_SetState_Obtained",
        "Quest_SetState_Accepted", "Quest_SetState_ReadyToDebrief", "Quest_SetState_Completed", "Quest_SetState_Expired",
        "Quest_SetProgression", "Quest_AdvanceProgression", "Quest_SetDestinationOpen",
    };

    /// <summary>In how many scripts a function of one name and the same quest calls counts as shared.</summary>
    public const int SharedAt = 3;

    private const string ScriptRoot = "COMMON/field/source/script/";

    [GeneratedRegex(@"^(?<folder>init|door|entry|gather|gimmick|collision)/[a-z]+_(?<a>\d{4})_(?<b>\d{3})(?:_[A-Za-z0-9]+)?\.cnut$")]
    private static partial Regex FieldScript();

    /// <summary>The sites in the archive's scripts at <paramref name="scripts"/>, read through
    /// <paramref name="read"/>, with places from the world model's field entries (<paramref name="world"/>, null for a
    /// field it doesn't hold), ordered by quest, field, script and function.</summary>
    public static IReadOnlyList<QuestSite> Find(IEnumerable<string> scripts, Func<string, byte[]?> read,
        Func<string, JsonElement?> world)
    {
        ArgumentNullException.ThrowIfNull(scripts);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(world);
        var found = new List<(int Quest, string Folder, string Field, string Script, string Function, string Call, string Key)>();
        var scriptsOf = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var path in scripts.Where(p => p.StartsWith(ScriptRoot, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            if (read(path) is not { } bytes || SquirrelScript.Read(bytes) is not { } functions)
            {
                continue;
            }
            var name = path[ScriptRoot.Length..];
            var match = FieldScript().Match(name);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var function in functions.Where(f => f.Name is not null && seen.Add(f.Name)))
            {
                var calls = ScriptCallArgs.Read(function).Where(c => Calls.Contains(c.Name) && c.Number(0) is not null).ToList();
                if (calls.Count == 0)
                {
                    continue;
                }
                var key = Key(function.Name!, calls);
                if (!scriptsOf.TryGetValue(key, out var set))
                {
                    scriptsOf[key] = set = new(StringComparer.Ordinal);
                }
                set.Add(name);
                if (!match.Success)
                {
                    continue;
                }
                var field = $"f_{match.Groups["a"].Value}_{match.Groups["b"].Value}";
                found.AddRange(calls.Select(c => ((int)c.Number(0)!.Value, match.Groups["folder"].Value, field,
                    name[..^".cnut".Length], function.Name!, c.Name, key)));
            }
        }
        return [.. found.Where(s => scriptsOf[s.Key].Count < SharedAt).Distinct()
            .Select(s => new QuestSite(s.Quest, s.Field, s.Script, s.Function, s.Call, Place(world(s.Field), s.Folder, s.Function)))
            .OrderBy(s => s.Quest).ThenBy(s => s.Field, StringComparer.Ordinal).ThenBy(s => s.Script, StringComparer.Ordinal)
            .ThenBy(s => s.Function, StringComparer.Ordinal).ThenBy(s => s.Call, StringComparer.Ordinal)];
    }

    // A function's name and its quest calls in order, the same for every copy of a shared helper.
    private static string Key(string function, IEnumerable<ScriptCall> calls) =>
        function + ":" + string.Join(",", calls.Select(c => string.Create(CultureInfo.InvariantCulture, $"{c.Name}({c.Number(0)})")));

    // Where the world model places the thing a function of this folder serves: a door by its name, a gathering point
    // or gimmick by its object name, a volume by its function; null for the rest (init and entry scripts).
    private static Vector3? Place(JsonElement? world, string folder, string function)
    {
        if (world is not { } w)
        {
            return null;
        }
        IEnumerable<JsonElement> Items(string name) =>
            w.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray() : [];
        var at = folder switch
        {
            "door" => Items("doors").Where(d => d.GetProperty("name").GetString() == function),
            "gather" or "gimmick" => Items("objects").Where(o => o.GetProperty("name").GetString() == function),
            "collision" => Items("volumes").Where(v => v.TryGetProperty("function", out var f) && f.GetString() == function),
            _ => [],
        };
        return at.Select(e => e.GetProperty("at")).Where(a => a.ValueKind == JsonValueKind.Array)
            .Select(Vec).Cast<Vector3?>().FirstOrDefault();
    }

    /// <summary>The field a script named for one belongs to (<c>f_0184_002</c> for <c>door/door_0184_002</c>), or
    /// null for any other script.</summary>
    internal static string? FieldOf(string script) =>
        FieldScript().Match(script + ".cnut") is { Success: true } m ? $"f_{m.Groups["a"].Value}_{m.Groups["b"].Value}" : null;

    internal static Vector3 Vec(JsonElement a) => new(a[0].GetSingle(), a[1].GetSingle(), a[2].GetSingle());

    internal static string Hex(int value) => string.Create(CultureInfo.InvariantCulture, $"0x{value:x}");
}
