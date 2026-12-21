using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>A script function that starts or ends a quest: the script (<c>npc/npc_QUEST_003_001</c> under the field
/// scripts' folder, else its full archive path), the function, the call, in how many scripts a function of that
/// name makes the same constant call (a helper copied into each; 1 for a quest person's own call), and whether the
/// call's quest number is only the people table's or the clerk's row's (<see cref="QuestScripts.ByTable"/>) rather than
/// the script's own (<see cref="QuestScripts.ByScript"/>, #2427).</summary>
public sealed record QuestStep(string Script, string Function, string Call, int Copies = 1, string By = QuestScripts.ByScript);

/// <summary>An item a quest person's function takes from the bag: <c>AddBagItem</c> with a constant item and a constant
/// negative count.</summary>
public sealed record QuestHandIn(int Item, int Count, string Script, string Function);

/// <summary>A battle a quest's script starts: <c>SeqCallBattle</c> with a constant encounter. None of the game's 672
/// <c>SeqCallBattle</c> calls passes a constant on build 548ddc95 (docs/findings/side-quests-static.md), so none is
/// found there.</summary>
public sealed record QuestBattle(int Encounter, string Script, string Function);

/// <summary>What starts and ends one quest in the scripts (#2241): the functions that accept it, set it ready to
/// report, report it or complete it, the items its people take, the battles its scripts start and the story flags its
/// ending functions turn on.</summary>
public sealed record QuestLoop(IReadOnlyList<QuestStep> Accepts, IReadOnlyList<QuestStep> Ready, IReadOnlyList<QuestStep> TurnIns,
    IReadOnlyList<QuestHandIn> HandsIn, IReadOnlyList<QuestBattle> Battles, IReadOnlyList<string> Flags)
{
    /// <summary>No step found.</summary>
    public static QuestLoop None { get; } = new([], [], [], [], [], []);
}

/// <summary>Reads every script once and answers, per quest, what starts and ends it (#2241,
/// docs/findings/side-quests-static.md). Two kinds of call count:
/// <list type="bullet">
/// <item>a call with the quest's number as a constant, in any script but the title screen's test menu
/// (<c>COMMON/game/title/</c>), grouped by function name and call with the number of scripts holding a copy;</item>
/// <item>in the quest's people's scripts (<c>QuestNpcLayout.bin</c>'s, or the bounty clerk's row function), a call with
/// this quest's number or a number the script doesn't show. The talks read the number from their script's
/// <c>questID</c> slot, which <see cref="ScriptCallArgs.ReadScript"/> resolves (#2427), so such a call is
/// <see cref="ByScript"/>; one whose number stays unknown (the clerk's, whose row functions take it as a parameter no
/// script passes) is tied to the quest by the people table or the row only, <see cref="ByTable"/>
/// <c>[NEEDS VERIFICATION]</c>. A function named for one of the calls is that helper's own copy and is left out.</item>
/// </list>
/// The calls' names are the game's script functions (<c>docs/findings/quests-and-bounties-static.md</c>,
/// <c>docs/findings/script-function-calls-for-a-dev-jump-static.md</c> for <c>SeqCallBattle</c>). On game build
/// 548ddc95… (Steam build 18330018).</summary>
public sealed class QuestScripts
{
    /// <summary>A step whose quest number the script itself gives: a constant, or a slot or parameter it resolves to one.
    /// </summary>
    public const string ByScript = "script";

    /// <summary>A step tied to the quest by the people table or the clerk's row only: its number is a variable the
    /// script doesn't resolve <c>[NEEDS VERIFICATION]</c>.</summary>
    public const string ByTable = "table";

    /// <summary>Calls that accept a quest.</summary>
    public static IReadOnlySet<string> AcceptCalls { get; } =
        new HashSet<string>(StringComparer.Ordinal) { "ACCEPT_QUEST", "Quest_Accept", "Bounty_Accept", "Quest_SetState_Accepted" };

    /// <summary>The call that sets a quest ready to report.</summary>
    public const string ReadyCall = "Quest_SetState_ReadyToDebrief";

    /// <summary>Calls that report or complete a quest.</summary>
    public static IReadOnlySet<string> TurnInCalls { get; } =
        new HashSet<string>(StringComparer.Ordinal) { "REPORT_QUEST", "Quest_Clear", "Bounty_Clear", "Quest_SetState_Completed" };

    /// <summary>The bounty clerk's script; its function <c>barrack_NN</c> serves the counter's row NN
    /// (<see cref="ClerkFunction"/>).</summary>
    public const string ClerkScript = "npc/npc_BARRACK";

    /// <summary>Functions left out as dev leftovers. <c>collision/f_1101_003</c>'s <c>script_skip_sample</c> accepts,
    /// sets ready and reports quest 1 by a local; no script calls it, the one hit volume that runs it stands at the
    /// field's origin on no walk area (<c>data/fields/maps/f_1101_003.json</c>), and its event is named
    /// <c>script_sample</c> (docs/findings/side-quests-static.md, #2427). That the player can't reach it is a judgement
    /// from those three <c>[NEEDS VERIFICATION]</c>.</summary>
    public static IReadOnlySet<(string Script, string Function)> DevLeftovers { get; } =
        new HashSet<(string, string)> { ("collision/f_1101_003", "script_skip_sample") };

    private const string ScriptRoot = "COMMON/field/source/script/";
    private const string TitleScripts = "COMMON/game/title/";
    private const string BagCall = "AddBagItem";
    private const string BattleCall = "SeqCallBattle";
    private const string FlagCall = "BitOn";

    private readonly Dictionary<string, List<(string Function, IReadOnlyList<ScriptCall> Calls)>> byScript;

    // Each quest number's functions: those with a quest call that takes it as a constant.
    private readonly ILookup<long, (string Script, string Function, IReadOnlyList<ScriptCall> Calls)> byQuest;

    private QuestScripts(Dictionary<string, List<(string Function, IReadOnlyList<ScriptCall> Calls)>> byScript)
    {
        this.byScript = byScript;
        // A helper's own copy (a function named for a call) takes its number from its callers, which count instead.
        byQuest = byScript.SelectMany(s => s.Value.Where(f => !Helper(f.Function)).SelectMany(f => f.Calls
                .Where(c => QuestSites.Calls.Contains(c.Name) || AcceptCalls.Contains(c.Name) || TurnInCalls.Contains(c.Name))
                .Select(c => c.Number(0)).OfType<long>().Distinct()
                .Select(n => (Quest: n, Fn: (s.Key, f.Function, f.Calls)))))
            .ToLookup(x => x.Quest, x => x.Fn);
    }

    // A function named for one of the calls: that helper's own copy.
    private static bool Helper(string function) =>
        AcceptCalls.Contains(function) || TurnInCalls.Contains(function) || function == ReadyCall;

    /// <summary>The clerk's function for bounty counter row <paramref name="row"/> (the table's row index; row 0 is
    /// empty): <c>barrack_06</c> for row 6. In the 9 of 10 functions whose messages carry a quest number, it is the row's
    /// quest's (docs/findings/side-quests-static.md); that the clerk calls it for that row is
    /// <c>[NEEDS VERIFICATION]</c>.</summary>
    public static string ClerkFunction(int row) => FormattableString.Invariant($"barrack_{row:D2}");

    /// <summary>The scripts at <paramref name="paths"/>, read through <paramref name="read"/>; a script that doesn't
    /// read is skipped.</summary>
    public static QuestScripts Read(IEnumerable<string> paths, Func<string, byte[]?> read)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(read);
        var byScript = new Dictionary<string, List<(string Function, IReadOnlyList<ScriptCall> Calls)>>(StringComparer.Ordinal);
        foreach (var path in paths.Where(p => p.EndsWith(".cnut", StringComparison.Ordinal) &&
            !p.StartsWith(TitleScripts, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            if (read(path) is not { } bytes || SquirrelScript.Read(bytes) is not { } functions)
            {
                continue;
            }
            var name = path.StartsWith(ScriptRoot, StringComparison.Ordinal) ? path[ScriptRoot.Length..^".cnut".Length] : path;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            byScript[name] = [.. ScriptCallArgs.ReadScript(functions)
                .Where(f => f.Function.Name is not null && seen.Add(f.Function.Name) && !DevLeftovers.Contains((name, f.Function.Name)))
                .Select(f => (f.Function.Name!, f.Calls))];
        }
        return new(byScript);
    }

    /// <summary>Quest <paramref name="quest"/>'s steps, from its people's scripts (<paramref name="people"/>, short names
    /// such as <c>npc/npc_QUEST_003_001</c>), the clerk's function <paramref name="clerk"/> for a bounty, and the
    /// constant calls anywhere.</summary>
    public QuestLoop For(int quest, IEnumerable<string> people, string? clerk = null)
    {
        ArgumentNullException.ThrowIfNull(people);
        var own = people.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .SelectMany(s => byScript.TryGetValue(s, out var fs) ? fs.Select(f => (Script: s, f.Function, f.Calls)) : [])
            .Concat(clerk is not null && byScript.TryGetValue(ClerkScript, out var clerkFns)
                ? clerkFns.Where(f => f.Function == clerk).Select(f => (Script: ClerkScript, f.Function, f.Calls)) : [])
            .Where(f => !Helper(f.Function))
            .ToList();
        // A person's call counts with a variable first argument or this quest's number; another number is another quest's.
        bool Mine(ScriptCall c) => c.Number(0) is not { } n || n == quest;
        var constant = byQuest[quest].ToList();
        // Every function that ends the quest, before copies are grouped, for the flags.
        var ending = new HashSet<(string Script, string Function)>();
        // A person's step is its own; a constant call's copies (one function name and call in several scripts) are one
        // step with their count, kept under the first script by name.
        List<QuestStep> Steps(Func<string, bool> call, bool ends = false)
        {
            // A function's calls of one name are one step, by the table if any of them has no number.
            var mine = own.SelectMany(f => f.Calls.Where(c => call(c.Name) && Mine(c)).Select(c => (Step: new QuestStep(f.Script, f.Function, c.Name), Known: c.Number(0) is not null)))
                .GroupBy(x => x.Step).Select(g => g.All(x => x.Known) ? g.Key : g.Key with { By = ByTable }).ToList();
            var copied = constant.SelectMany(f => f.Calls.Where(c => call(c.Name) && c.Number(0) == quest)
                    .Select(c => new QuestStep(f.Script, f.Function, c.Name)))
                .Distinct().Where(s => !mine.Any(m => m with { By = ByScript } == s)).ToList();
            if (ends)
            {
                ending.UnionWith(mine.Concat(copied).Select(s => (s.Script, s.Function)));
            }
            return [.. mine.Concat(copied.GroupBy(s => (s.Function, s.Call))
                    .Select(g => g.OrderBy(s => s.Script, StringComparer.Ordinal).First() with { Copies = g.Select(s => s.Script).Distinct().Count() }))
                .OrderBy(s => s.Script, StringComparer.Ordinal).ThenBy(s => s.Function, StringComparer.Ordinal).ThenBy(s => s.Call, StringComparer.Ordinal)];
        }
        var accepts = Steps(AcceptCalls.Contains);
        var ready = Steps(n => n == ReadyCall, ends: true);
        var turnIns = Steps(TurnInCalls.Contains, ends: true);
        var handsIn = own.SelectMany(f => f.Calls.Where(c => c.Name == BagCall && c.Number(0) is not null && c.Number(1) is < 0)
                .Select(c => new QuestHandIn((int)c.Number(0)!.Value, (int)-c.Number(1)!.Value, f.Script, f.Function)))
            .Distinct().OrderBy(h => h.Script, StringComparer.Ordinal).ThenBy(h => h.Function, StringComparer.Ordinal).ThenBy(h => h.Item).ToList();
        var battles = own.Concat(constant)
            .SelectMany(f => f.Calls.Where(c => c.Name == BattleCall && c.Number(0) is not null)
                .Select(c => new QuestBattle((int)c.Number(0)!.Value, f.Script, f.Function)))
            .Distinct().OrderBy(b => b.Encounter).ThenBy(b => b.Script, StringComparer.Ordinal).ThenBy(b => b.Function, StringComparer.Ordinal).ToList();
        var flags = own.Concat(constant).Where(f => ending.Contains((f.Script, f.Function)))
            .SelectMany(f => f.Calls.Where(c => c.Name == FlagCall && c.Number(0) is not null).Select(c => (int)c.Number(0)!.Value))
            .Distinct().Order().Select(QuestSites.Hex).ToList();
        return new(accepts, ready, turnIns, handsIn, battles, flags);
    }
}
