using Metaphor.Features.Field;

namespace Metaphor.FieldWalk;

/// <summary>How a walk of one dungeon stage goes over real maps (#2037): the stage is the time its dungeon flag is the
/// top one, from where that flag is set to the event that sets the next.</summary>
/// <param name="Flag">The stage's dungeon flag.</param>
/// <param name="Row">The objective row current in it.</param>
/// <param name="Trigger">How its end is set off: <c>walk-in</c>, <c>interact</c> or <c>entry</c>.</param>
/// <param name="Goal">What ends it, or null when there is no walk.</param>
/// <param name="Start">Where the walk starts, or null when there is none.</param>
/// <param name="Flags">The flags set at its start.</param>
/// <param name="Problem">Why there is no walk, or null.</param>
public sealed record StagePlan(
    int Flag, int Row, string Trigger, WalkGoal? Goal, Arrival? Start, IReadOnlyCollection<int> Flags, string? Problem);

/// <summary>One walk for each dungeon flag of a <see cref="Dungeon"/> (#2037), over the story events of #1870 (game build
/// 548ddc95). Each starts where its flag was set, not at whichever arrival reaches its target, so a map no way leads
/// through shows as one: on a volume or a door at that spot, on a map's entry at the arrival the way from the stage
/// before leads to. Where the world model has no such way (a scene or a calendar step lies between), the walk starts at
/// the target map's first arrival on ground, and a stage that only ends by that scene has no walk.</summary>
public sealed class StageWalks
{
    /// <summary>Chapter 1's first dungeon flag.</summary>
    public const int FirstFlag = DungeonMissionFlags.FirstFlag;

    /// <summary>Chapter 1's last dungeon flag: <c>f_0153_021</c> (map 176) sets it on entry.</summary>
    public const int LastFlag = 0x3c25;

    private readonly Dungeon dungeon;
    private readonly RealWalks walks;
    private readonly IReadOnlyList<StoryTriggerRecord> events;

    /// <summary>The stages of <paramref name="dungeon"/> (chapter 1's by default) over <paramref name="walks"/>, which must
    /// have the story events.</summary>
    public StageWalks(RealWalks walks, Dungeon? dungeon = null)
    {
        ArgumentNullException.ThrowIfNull(walks);
        this.walks = walks;
        this.dungeon = dungeon ?? Dungeon.ChapterOne;
        events = walks.Events;
        Plans = Plan();
    }

    /// <summary>Each dungeon flag's plan, in order.</summary>
    public IReadOnlyList<StagePlan> Plans { get; }

    /// <summary>The fixture for <paramref name="plan"/>, which has a goal: every story event's effects apply on the way.
    /// </summary>
    public FieldFixture Fixture(StagePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan is not { Goal: { } goal, Start: { } start })
        {
            throw new ArgumentException($"stage 0x{plan.Flag:x} has no walk: {plan.Problem}", nameof(plan));
        }
        return walks.Fixture(new StoryFlagGraph(walks.Rows, events, plan.Flags, walks.World.FieldOf, walks.World.FunctionOf), start, goal);
    }

    private List<StagePlan> Plan()
    {
        var plans = new List<StagePlan>();
        var flags = new HashSet<int>();
        var firstFlag = dungeon.FirstFlag;
        var at = EventFor(firstFlag, null) is { } first && walks.World.Map(first.Map) is { } firstMap ? walks.StartOn(firstMap) : null;
        Pass(flags, EventFor(firstFlag, null)?.Record, firstFlag);
        for (var flag = firstFlag; flag <= dungeon.LastFlag; flag++)
        {
            var row = dungeon.Row(flag);
            var start = StartFlags(flags, row);
            if (EventFor(flag + 1, at?.Map, start) is not { } ends)
            {
                plans.Add(new(flag, row, "-", null, null, start, "no field event of the story events ends it"));
                // A scene, a fight or a map's script sets the next flag all the same (the warship's 0x3c41 to 0x3c47,
                // docs/findings/chapter7-story-steps-static.md): the stages after start with it set.
                flags.Add(flag + 1);
                continue;
            }
            var (plan, next) = Plan(flag, row, at, ends, start);
            plans.Add(plan);
            at = next;
            Pass(flags, ends.Record, flag + 1);
        }
        return plans;
    }

    // The plan of one stage, and where the player stands once it has ended.
    private (StagePlan Plan, Arrival? Next) Plan(
        int flag, int row, Arrival? at, (StoryTriggerRecord Record, int Map) ends, IReadOnlyCollection<int> start)
    {
        var world = walks.World;
        var map = world.Map(ends.Map)!;
        var kind = StoryFlagGraph.Kind(ends.Record)!.Value;
        var trigger = kind switch { TriggerKind.WalkIn => "walk-in", TriggerKind.Interact => "interact", _ => "entry" };
        var between = Between(row, flag);
        var lands = at is null ? null : at.Map == map.Id ? at : between is null ? Lands(world, at, map.Id) : null;
        var first = walks.StartOn(map);
        // The event's other needs, as a row's walk takes its setter's; not its own flags.
        var flags = start.Union(ends.Record.Needs).Except(ends.Record.NeedsOff).ToHashSet();
        if (kind == TriggerKind.Entry)
        {
            return lands is null || lands == at
                ? (new(flag, row, trigger, null, null, flags,
                    lands is not null ? $"the way on that sets it leads into map {map.Id}, whose entry ends it"
                    : between is { } scene ? $"row {scene}, which no field event ends, comes before map {map.Id}, whose entry ends it"
                    : $"no way on the world model places leads from map {at?.Map} to map {map.Id}"), lands ?? first)
                : (new(flag, row, trigger, new(flag + 1, map.Id, lands.X, lands.Z, Y: lands.Y), at, flags, null), lands);
        }
        var thing = map.Things.First(placed => Is(map.Id, placed, ends.Record));
        var (x, y, z) = RealWalks.Approach(map, thing);
        // The last stage's event sets no dungeon flag: its own first flag stands for it.
        var target = ends.Record.Sets.Contains(flag + 1) ? flag + 1 : ends.Record.Sets[0];
        var goal = new WalkGoal(target, map.Id, x, z, Confirm: kind == TriggerKind.Interact, Y: y);
        var from = lands is null ? first : at;
        return (from is null
                ? new(flag, row, trigger, null, null, flags, $"map {map.Id} has no arrival on its ground")
                : new(flag, row, trigger, goal, from, flags, null),
            thing.Leads is { } leads && world.Map(leads.Map) is not null ? leads : new(map.Id, x, y, z));
    }

    // The first row that no field event ends (a calendar step) from the stage's row to the next stage's, or null.
    private int? Between(int row, int flag) => flag == dungeon.LastFlag ? null
        : walks.Rows.FirstOrDefault(between => between.Row >= row && between.Row < dungeon.Row(flag + 1) &&
            between.Setters.All(setter => setter.Walk is null))?.Row;

    // Where the shortest chain of doors and exits from `at` lands on map `to`, or null when there is none.
    private static Arrival? Lands(FieldFilesWorld world, Arrival at, int to)
    {
        var hops = MapLinks.Hops(world, to);
        while (at.Map != to)
        {
            if (world.Map(at.Map) is not { } map || MapLinks.Onward(map, hops, at.X, at.Z) is not [{ Leads: { } next }, ..])
            {
                return null;
            }
            at = next;
        }
        return at;
    }

    // The event that sets `flag`, with its map: of several, one whose needs `set` meets first (map 211's entry sets 0x3c40
    // only on a return, with 0x2e01 on; the first time map 225's e_1 does: story-events.json, build 548ddc95), then the one fewest crossings from map `from`.
    private (StoryTriggerRecord Record, int Map)? EventFor(int flag, int? from, IReadOnlyCollection<int>? set = null)
    {
        var found = events
            .Where(record => flag > dungeon.LastFlag
                ? record.Field == dungeon.LastField && record.Function == dungeon.LastThing && record.Sets.Count > 0
                : record.Sets.Contains(flag))
            .SelectMany(record => walks.World.MapsOf(record.Field).Select(map => (Record: record, Map: map)))
            .Where(pair => StoryFlagGraph.Kind(pair.Record) is { } kind && (kind == TriggerKind.Entry ||
                walks.World.Map(pair.Map)!.Things.Any(thing => Is(pair.Map, thing, pair.Record))))
            .OrderBy(pair => set is null || (pair.Record.Needs.All(set.Contains) && !pair.Record.NeedsOff.Any(set.Contains)) ? 0 : 1)
            .ThenBy(pair => from is { } map ? MapLinks.Hops(walks.World, pair.Map).GetValueOrDefault(map, int.MaxValue) : 0)
            .ToList();
        return found.Count == 0 ? null : found[0];
    }

    private bool Is(int map, PlacedThing thing, StoryTriggerRecord record) =>
        thing.Id == record.Function || walks.World.FunctionOf(map, thing.Id) == record.Function;

    // Adds what the event that set dungeon flag `flag` leaves set, every record of its function together whose flags allow
    // it then, without a later dungeon flag. Map 215's post_fadein_init sets 0x3c44 on the first arrival; its block that
    // sets 0x2e1a needs 0x2e04, which map 216's entry sets later (story-events.json, build 548ddc95), so it waits.
    private void Pass(HashSet<int> flags, StoryTriggerRecord? record, int flag)
    {
        if (record is null)
        {
            return;
        }
        // A block may run before or after the one that ended the stage: its needs may be that one's flags, its shut-offs
        // are read before it.
        var then = flags.Union(record.Sets).ToHashSet();
        flags.UnionWith(events.Where(other => (other.Field, other.Function, other.Kind) == (record.Field, record.Function, record.Kind) &&
                (other == record || (other.Needs.All(then.Contains) && !other.NeedsOff.Any(flags.Contains))))
            .SelectMany(other => other.Sets).Where(set => set <= flag || set >= DungeonMissionFlags.FirstFlag + DungeonMissionFlags.Rows));
        flags.Add(flag);
    }

    // The flags at a stage's start: every step flag up to its row's, and what the stages before left.
    private HashSet<int> StartFlags(HashSet<int> passed, int row)
    {
        var first = walks.Rows.Min(any => any.Starts);
        var current = walks.Rows.Single(any => any.Row == row).Starts;
        return [.. Enumerable.Range(first, current - first + 1), .. passed];
    }
}
