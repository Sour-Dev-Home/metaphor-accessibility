using Metaphor.Features.Field;

namespace Metaphor.StoryFlags;

/// <summary>One guarded block of a script function: the flags that must be on and off for it to run, and what it does:
/// the flags it sets and clears and the scenes it starts, in order. <see cref="When"/> is the calendar slot a scheduler
/// function runs at (such as <c>06-02 asa</c>), or null.</summary>
public sealed record StoryNode(
    string Script,
    string Function,
    IReadOnlyList<int> Needs,
    IReadOnlyList<int> NeedsOff,
    IReadOnlyList<int> Sets,
    IReadOnlyList<int> Clears,
    IReadOnlyList<string> Scenes,
    string? When)
{
    /// <summary>The script and function, plus the block's number and first effect when the function has more than one block.
    /// </summary>
    public string Id { get; init; } = $"{Script}:{Function}";

    /// <summary>Whether the block calls <c>SeqCallCalendar()</c>, moving the calendar to its next slot (#1870).</summary>
    public bool Calendar { get; init; }

    /// <summary>Whether the function asks the player to choose before the block's first effect: the block may depend on
    /// the answer (#1870).</summary>
    public bool AfterChoice { get; init; }

    /// <summary>The block's effects that run on only some of its runs, grouped by the branch they sit on (#2326): each
    /// group is under conditions the block's other effects don't share, such as an <c>if</c> on a choice's answer or the
    /// <c>else</c> of a test this reader can't name. An effect in no group runs every time the block runs, as far as the
    /// jumps this reader follows go: one it can't place under a jump counts as in no group.</summary>
    public IReadOnlyList<StoryBranch> Branches { get; init; } = [];

    /// <summary>Whether a <c>SeqCallCalendar()</c> runs every time the block runs: one in no group of
    /// <see cref="Branches"/> (#2326).</summary>
    public bool CalendarAlways { get; init; }

    /// <summary>The scripts that hold this block, in path order, when <see cref="ScriptFolder.Shared"/> merged it from
    /// more than one (its <see cref="Script"/> is then <c>*</c>); empty otherwise (#2349).</summary>
    public IReadOnlyList<string> SharedBy { get; init; } = [];

    /// <summary>The maps the block loads with constants (<see cref="StepKind.MapLoad"/>), in order: each a load under
    /// the block's own guards on no branch of it, so it runs every time the block does, as far as the jumps this reader
    /// follows go (#2377: map 568's <c>post_fadein_init</c> moves the player to map 566).</summary>
    public IReadOnlyList<MapCall> Loads { get; init; } = [];
}

/// <summary>Effects of a <see cref="StoryNode"/> that run together on only some of the block's runs (#2326).
/// <see cref="Calendar"/>: a <c>SeqCallCalendar()</c> runs every time this branch does, on it or on a branch holding it,
/// as far as the jumps this reader follows go (a return nested deeper than the branch may still skip the call).
/// </summary>
public sealed record StoryBranch(IReadOnlyList<int> Sets, IReadOnlyList<int> Clears, IReadOnlyList<string> Scenes, bool Calendar)
{
    /// <summary>The branch's effects from <paramref name="effects"/>, in order, and whether the calendar is called with
    /// them.</summary>
    public static StoryBranch Of(IEnumerable<ScriptStep> effects, bool calendar)
    {
        ArgumentNullException.ThrowIfNull(effects);
        var all = effects.ToList();
        return new(
            [.. all.Where(e => e.Kind == StepKind.Set).Select(e => e.Flag).Distinct()],
            [.. all.Where(e => e.Kind == StepKind.Clear).Select(e => e.Flag).Distinct()],
            [.. all.Where(e => e.Kind == StepKind.Scene).Select(e => e.Scene!).Distinct()],
            calendar);
    }
}

/// <summary>Splits a function's steps into <see cref="StoryNode"/>s by the conditions that guard each effect.</summary>
public static class StoryNodes
{
    /// <summary>The function's blocks with at least one effect (a set, a clear or a scene), one per distinct set of
    /// guards, in the order of their first effect.</summary>
    public static IReadOnlyList<StoryNode> Build(string script, string function, IReadOnlyList<ScriptStep> steps, string? when)
    {
        var guards = Guards(steps);
        HashSet<(int Flag, bool On)> Key(ScriptStep step)
        {
            var key = new HashSet<(int, bool)>();
            foreach (var (test, jump, alone) in guards)
            {
                // Reversing "A and B" gives "not A or not B", which no single flag needs, so only a lone test reverses.
                if (Covers(steps, jump, step.At) is { } flipped && (alone || !flipped))
                {
                    key.Add((test.Flag, test.On!.Value != flipped));
                }
            }
            return key;
        }
        var blocks = new List<(HashSet<(int Flag, bool On)> Key, List<ScriptStep> Effects)>();
        foreach (var step in steps)
        {
            if (step.Kind is not (StepKind.Set or StepKind.Clear or StepKind.Scene or StepKind.Calendar))
            {
                continue;
            }
            var key = Key(step);
            var index = blocks.FindIndex(b => b.Key.SetEquals(key));
            if (index < 0)
            {
                blocks.Add((key, []));
                index = blocks.Count - 1;
            }
            blocks[index].Effects.Add(step);
        }
        var nodes = new List<StoryNode>();
        foreach (var (key, effects) in blocks)
        {
            var (branches, calendarAlways) = Branches(steps, effects);
            var node = new StoryNode(
                script,
                function,
                [.. key.Where(k => k.On).Select(k => k.Flag).Order()],
                [.. key.Where(k => !k.On).Select(k => k.Flag).Order()],
                [.. effects.Where(e => e.Kind == StepKind.Set).Select(e => e.Flag).Distinct()],
                [.. effects.Where(e => e.Kind == StepKind.Clear).Select(e => e.Flag).Distinct()],
                [.. effects.Where(e => e.Kind == StepKind.Scene).Select(e => e.Scene!).Distinct()],
                when)
            {
                Calendar = effects.Any(e => e.Kind == StepKind.Calendar),
                AfterChoice = steps.Any(s => s.Kind == StepKind.Choice && s.At < effects[0].At),
                Branches = branches,
                CalendarAlways = calendarAlways,
                Loads = [.. steps.Where(load => load.Kind == StepKind.MapLoad && Key(load).SetEquals(key) &&
                    Jumps(steps, load.At).SetEquals(Shared(steps, effects))).Select(load => load.Load!.Value)],
            };
            nodes.Add(blocks.Count == 1 ? node : node with { Id = $"{node.Id}#{nodes.Count + 1}:{Label(effects[0])}" });
        }
        return nodes;
    }

    // The effects grouped by the conditional jumps that guard them (Covers), leaving out the jumps every effect shares:
    // those are the block's own conditions. The effects every one of the block's runs reaches are in no group. A group
    // calls the calendar when a call's jumps are among its own (the call is on it or on a branch holding it); `Always`
    // when a call is in no group.
    private static (List<StoryBranch> Groups, bool Always) Branches(IReadOnlyList<ScriptStep> steps, List<ScriptStep> effects)
    {
        var keys = effects.Select(e => Jumps(steps, e.At)).ToList();
        var shared = Shared(steps, effects);
        var calls = effects.Zip(keys).Where(pair => pair.First.Kind == StepKind.Calendar).Select(pair => pair.Second).ToList();
        return ([.. effects.Zip(keys)
            .Where(pair => pair.Second.Count > shared.Count)
            .GroupBy(pair => string.Join(',', pair.Second.Order(StringComparer.Ordinal)), StringComparer.Ordinal)
            .Select(group => StoryBranch.Of(
                group.Select(pair => pair.First), calls.Any(call => call.IsSubsetOf(group.First().Second))))],
            calls.Any(call => call.Count == shared.Count));
    }

    // The forward conditional jumps that guard the instruction at `at` (Covers), each marked "!" when reversed.
    private static HashSet<string> Jumps(IReadOnlyList<ScriptStep> steps, int at) => steps
        .Where(s => s.Kind == StepKind.JumpIfFalse && s.Target > s.At)
        .Select(j => Covers(steps, j, at) is { } flipped ? $"{j.At}{(flipped ? "!" : "")}" : null)
        .OfType<string>().ToHashSet(StringComparer.Ordinal);

    // The jumps every one of a block's effects shares: the block's own conditions.
    private static HashSet<string> Shared(IReadOnlyList<ScriptStep> steps, List<ScriptStep> effects) =>
        effects.Skip(1).Aggregate(Jumps(steps, effects[0].At), (all, effect) =>
        {
            all.IntersectWith(Jumps(steps, effect.At));
            return all;
        });

    private static string Label(ScriptStep effect) => effect.Kind switch
    {
        StepKind.Scene => effect.Scene!,
        StepKind.Set => $"+0x{effect.Flag:x}",
        StepKind.Calendar => "calendar",
        _ => $"-0x{effect.Flag:x}",
    };

    // Each test with a known polarity, paired with the conditional jump its condition feeds: a run of tests (joined by
    // &&) that ends in a forward JZ on the register the last test's condition ends in; `Alone` when the run is one
    // test that no `&&` joins to a condition this reader doesn't see. A run with an || in it is left out: it is "any
    // of", not "all of".
    private static List<(ScriptStep Test, ScriptStep Jump, bool Alone)> Guards(IReadOnlyList<ScriptStep> steps)
    {
        var guards = new List<(ScriptStep, ScriptStep, bool)>();
        var start = 0;
        while (start < steps.Count)
        {
            if (steps[start].Kind is not (StepKind.Test or StepKind.Or))
            {
                start++;
                continue;
            }
            var end = start;
            while (end < steps.Count && steps[end].Kind is StepKind.Test or StepKind.Or)
            {
                end++;
            }
            var run = steps.Skip(start).Take(end - start).ToList();
            if (end < steps.Count && steps[end].Kind == StepKind.JumpIfFalse && steps[end].Target > steps[end].At &&
                steps[end].Register == run[^1].Register && !run.Any(s => s.Kind == StepKind.Or))
            {
                guards.AddRange(run.Where(s => s.On is not null).Select(s => (s, steps[end], run.Count == 1 && !s.Joined)));
            }
            start = end;
        }
        return guards;
    }

    // Whether the jump's condition guards the instruction at `at`: false (as written) inside the block the jump
    // skips; true (reversed) after it, when the block ends in a jump past `at` (an else) or in a return (an early
    // return: a return nested deeper may not run, so it doesn't count); null otherwise.
    private static bool? Covers(IReadOnlyList<ScriptStep> steps, ScriptStep jump, int at)
    {
        if (at <= jump.At)
        {
            return null;
        }
        if (at < jump.Target)
        {
            return false;
        }
        var elseJump = steps.Any(s => s.Kind == StepKind.Jump && s.At == jump.Target - 1 && s.Target > at);
        var earlyReturn = steps.Any(s => s.Kind == StepKind.Return && s.At == jump.Target - 1);
        // Past the end of a block that holds the jump, the jump may never have run.
        var leftEnclosing = steps.Any(s => s.Kind is StepKind.JumpIfFalse or StepKind.Jump &&
            s.At < jump.At && s.Target > jump.At && s.Target <= at);
        return (elseJump || earlyReturn) && !leftEnclosing ? true : null;
    }
}
