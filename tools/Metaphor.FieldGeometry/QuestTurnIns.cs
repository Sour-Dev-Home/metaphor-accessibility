using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.Features.Field;
using static Metaphor.FieldGeometry.GeometryJson;

namespace Metaphor.FieldGeometry;

/// <summary>How a quest with no turn-in talk found ends (#2435): <paramref name="Kind"/> <see cref="QuestTurnIns.Follower"/>
/// (follower <paramref name="Follower"/>'s rank <paramref name="Rank"/> needs it) or <see cref="QuestTurnIns.Event"/> (an
/// event script sets it ready and nothing reports it), read from <paramref name="From"/>.</summary>
public sealed record QuestTurnIn(int Quest, string Kind, int? Follower, int? Rank, string From);

/// <summary>A barracks clerk: a placed person whose talk is the bounty board's (#2435).</summary>
public sealed record BountyClerk(string Field, string Name, Vector3 At, string Function);

/// <summary>The turn-ins the people's report calls don't give (#2435, docs/findings/side-dungeon-floor-ends-and-turn-ins-static.md), on game build
/// 548ddc95… (Steam build 18330018):
/// <list type="bullet">
/// <item><see cref="Follower"/>: the followers' scripts carry <see cref="RankFunction"/>, which builds, for a follower
/// and a rank, an array whose slot 0 holds a quest (<c>_OP_SET</c>, docs/raw-sources/squirrel-3-set-and-get-2026-12-21.md);
/// <c>f&lt;n&gt;_RankUp_Check</c> reads that quest's state before a rank-up. So a follower's quest is the follower's rank
/// requirement, ended at the follower's rank-up talk; that the rank-up completes it is [NEEDS VERIFICATION].</item>
/// <item><see cref="Event"/>: a quest whose ready call is in an event script (<c>COMMON/event/</c>) and which no report
/// call names: the event is its last step found [NEEDS VERIFICATION].</item>
/// </list>
/// The bounty clerks (<see cref="Clerks"/>) are the placed people whose talk is <see cref="ClerkScript"/>'s function that
/// opens the bounty board (<see cref="BoardCall"/>).</summary>
public static class QuestTurnIns
{
    /// <summary>A follower's rank-up talk.</summary>
    public const string Follower = "follower";

    /// <summary>An event's ready call, with no report.</summary>
    public const string Event = "event";

    /// <summary>The followers' rank requirement table.</summary>
    public const string RankFunction = "followerStatusGetRankParamArray";

    /// <summary>The bounty clerks' talk script.</summary>
    public const string ClerkScript = "npc_BARRACK";

    /// <summary>The call that opens the bounty board.</summary>
    public const string BoardCall = "barrack_ui_open";

    private const byte LoadInt = 2, Eq = 15, Set = 13, NewObj = 0x21;
    private const int None = 0xffff;
    private const string ScriptRoot = "COMMON/field/source/script/";
    private const string EventRoot = "COMMON/event/";

    /// <summary>Each (follower, rank, quest) of <see cref="RankFunction"/>'s table: in a block that tests parameter 1
    /// (the follower) and parameter 2 (the rank) against integers, the integer it sets slot 0 of its array to; 0xffff,
    /// none, is left out.</summary>
    public static IReadOnlyList<(int Follower, int Rank, int Quest)> RankQuests(SquirrelFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        var code = function.Code;
        var array = code.Where(c => c.Op == NewObj && c.Arg3 == 1).Select(c => (int?)c.Arg0).FirstOrDefault();
        int? follower = null, rank = null;
        var found = new List<(int, int, int)>();
        bool Loads(int i, int register) => i >= 0 && code[i].Op == LoadInt && code[i].Arg0 == register;
        for (var i = 1; i < code.Count; i++)
        {
            var c = code[i];
            if (c.Op == Eq && c.Arg3 == 0 && c.Arg2 is 1 or 2 && Loads(i - 1, c.Arg1))
            {
                if (c.Arg2 == 1)
                {
                    (follower, rank) = (code[i - 1].Arg1, null);
                }
                else
                {
                    rank = code[i - 1].Arg1;
                }
            }
            else if (c.Op == Set && c.Arg1 == array && i >= 2 && Loads(i - 2, c.Arg2) && code[i - 2].Arg1 == 0 &&
                Loads(i - 1, c.Arg3) && code[i - 1].Arg1 != None && follower is { } f && rank is { } r)
            {
                found.Add((f, r, code[i - 1].Arg1));
            }
        }
        return [.. found.Distinct()];
    }

    /// <summary>The turn-ins of <paramref name="quests"/> that have no turn-in call: by the rank table in the first
    /// follower script among <paramref name="paths"/> (read through <paramref name="read"/>) that has one, else by an
    /// event's ready call; in quest order.</summary>
    public static IReadOnlyList<QuestTurnIn> Read(IEnumerable<string> paths, Func<string, byte[]?> read, IReadOnlyList<Quest> quests)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(quests);
        var ranks = new List<(int Follower, int Rank, int Quest)>();
        var table = "";
        foreach (var path in paths.Where(p => p.StartsWith(ScriptRoot + "npc/", StringComparison.Ordinal) && p.EndsWith(".cnut", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal))
        {
            if (read(path) is { } bytes && SquirrelScript.Read(bytes) is { } functions &&
                functions.FirstOrDefault(f => f.Name == RankFunction) is { } function && RankQuests(function) is { Count: > 0 } rows)
            {
                ranks.AddRange(rows);
                table = path[ScriptRoot.Length..^".cnut".Length];
                break;
            }
        }
        var found = new List<QuestTurnIn>();
        foreach (var q in quests.Where(q => q.Loop is not { TurnIns.Count: > 0 }).OrderBy(q => q.Record.Id))
        {
            var id = q.Record.Id;
            if (ranks.FirstOrDefault(r => r.Quest == id) is { Quest: > 0 } rank)
            {
                found.Add(new(id, Follower, rank.Follower, rank.Rank,
                    string.Create(CultureInfo.InvariantCulture, $"{table} {RankFunction}: follower {rank.Follower}, rank {rank.Rank}")));
            }
            else if (q.Loop?.Ready.FirstOrDefault(s => s.Script.StartsWith(EventRoot, StringComparison.Ordinal)) is { } ready)
            {
                found.Add(new(id, Event, null, null, $"{ready.Script} {ready.Function}: {ready.Call}"));
            }
        }
        return found;
    }

    /// <summary>The bounty clerks in <paramref name="placementsJson"/> (<c>data/people/placements.json</c>): each person
    /// whose talk script is <see cref="ClerkScript"/> with a talk function that calls <see cref="BoardCall"/> in
    /// <paramref name="clerkScript"/>'s functions; one per field and name, by field.</summary>
    public static IReadOnlyList<BountyClerk> Clerks(string placementsJson, IReadOnlyList<SquirrelFunction>? clerkScript)
    {
        ArgumentNullException.ThrowIfNull(placementsJson);
        var opens = (clerkScript ?? []).Where(f => f.Name is not null && ScriptCallArgs.Read(f).Any(c => c.Name == BoardCall))
            .Select(f => f.Name!).ToHashSet(StringComparer.Ordinal);
        using var doc = JsonDocument.Parse(placementsJson);
        return [.. doc.RootElement.GetProperty("people").EnumerateArray()
            .Where(p => Text(p, "talkScript") == ClerkScript && Text(p, "function") is { } f && opens.Contains(f) &&
                Text(p, "field") is not null && Text(p, "name") is not null &&
                p.TryGetProperty("at", out var at) && at.ValueKind == JsonValueKind.Array)
            .Select(p => new BountyClerk(Text(p, "field")!, Text(p, "name")!, QuestSites.Vec(p.GetProperty("at")), Text(p, "function")!))
            .DistinctBy(c => (c.Field, c.Name)).OrderBy(c => c.Field, StringComparer.Ordinal).ThenBy(c => c.Name, StringComparer.Ordinal)];
    }

    /// <summary>The turn-ins and the clerks as <c>quests.json</c>'s <c>turnIns</c> and <c>clerks</c> members, each
    /// starting with a comma.</summary>
    public static string Write(IReadOnlyList<QuestTurnIn> turnIns, IReadOnlyList<BountyClerk> clerks)
    {
        ArgumentNullException.ThrowIfNull(turnIns);
        ArgumentNullException.ThrowIfNull(clerks);
        var text = new StringBuilder();
        static void List<T>(StringBuilder text, string name, IReadOnlyList<T> items, Func<T, string> line)
        {
            text.Append(",\n  ").Append(Str(name)).Append(": [");
            for (var i = 0; i < items.Count; i++)
            {
                text.Append(i == 0 ? "\n    " : ",\n    ").Append(line(items[i]));
            }
            text.Append(items.Count > 0 ? "\n  ]" : "]");
        }
        static string Opt(int? n) => n is { } v ? Int(v) : "null";
        List(text, "turnIns", turnIns, t =>
            $"{{\"quest\": {Int(t.Quest)}, \"kind\": {Str(t.Kind)}, \"follower\": {Opt(t.Follower)}, \"rank\": {Opt(t.Rank)}, \"from\": {Str(t.From)}}}");
        List(text, "clerks", clerks, c =>
            $"{{\"field\": {Str(c.Field)}, \"name\": {Str(c.Name)}, \"at\": {Vec(c.At)}, \"function\": {Str(c.Function)}}}");
        return text.ToString();
    }

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
