using Metaphor.Features.Field;

namespace Metaphor.FieldWalk;

/// <summary>How a walk of one dungeon stage goes over real maps (#2037): the stage is the time its dungeon flag is the
/// top one, from where that flag is set to the event that sets the next.</summary>
/// <param name="Flag">The stage's dungeon flag.</param>
/// <param name="Row">The objective row current in it.</param>
/// <param name="Trigger">How its end is set off: <c>walk-in</c>, <c>interact</c> (a door, a prompt, a gimmick), <c>entry</c>
/// or <c>battle</c> (#2397: taken as won on arrival at its map).</param>
/// <param name="Goal">What ends it, or null when there is no walk.</param>
/// <param name="Start">Where the walk starts, or null when there is none.</param>
/// <param name="Flags">The flags set at its start.</param>
/// <param name="Problem">Why there is no walk, or null.</param>
/// <param name="OnArrival">Whether it ends on the arrival the stage before ends at, with nothing to walk: the entry of the
/// map that stage's way on, or its entry script's map load, leads to sets the next flag (#2377).</param>
/// <param name="Legs">The things walked to before <paramref name="Goal"/>, in order: the setters of the flags its ending
/// event needs and the stage's start hasn't (#2397); none for a stage of one walk.</param>
public sealed record StagePlan(
    int Flag, int Row, string Trigger, WalkGoal? Goal, Arrival? Start, IReadOnlyCollection<int> Flags, string? Problem,
    bool OnArrival = false, IReadOnlyList<StageLeg>? Legs = null)
{
    /// <summary>The dungeon flag its ending event sets (#2410): the stage is the time <see cref="Flag"/> is the top one and
    /// this one isn't set.</summary>
    public int Next { get; init; }

    /// <summary>The ending thing as one more thing needed (#2410), when its own run sets one of the flags the ending event
    /// needs: map 212's fourth talk; else null.</summary>
    public StageLeg? Ending { get; init; }
}

/// <summary>One thing a stage's walk goes to before its ending event (#2397): <paramref name="Goal"/> sets one of the
/// flags that event needs, by the function <paramref name="Thing"/> names (a lever's <c>s_3</c>, an NPC's talk).</summary>
public sealed record StageLeg(WalkGoal Goal, string Thing, ThingKind Kind = ThingKind.Gimmick)
{
    /// <summary>Where the thing itself stands (#2410), which <see cref="Goal"/>'s approach point may miss by a floor's
    /// height: map 212's <c>npc_000</c> stands at -380, its nearest walkable cell at -288.</summary>
    public (float X, float Y, float Z) Place { get; init; }
}

/// <summary>One walk for each dungeon flag of a <see cref="Dungeon"/> (#2037), over the story events of #1870 (game build
/// 548ddc95). Each starts where its flag was set, not at whichever arrival reaches its target, so a map no way leads
/// through shows as one: on a volume or a door at that spot, on a map's entry at the arrival the way from the stage
/// before leads to. Where the world model has no such way (a scene or a calendar step lies between), the walk starts at
/// the target map's first arrival on ground, and a stage that only ends by that scene has no walk. The stages go in flag
/// order, except where the next two flags' events need none of each other's flags, so the data allows either order:
/// then the one fewer crossings away comes first (#2377: chapter 10's east wing before the west, where #2375's walk was
/// led; that the guidance always leads to the nearer is [NEEDS VERIFICATION]).
/// </summary>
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
        return Fixture(plan.Legs is [{ } leg, ..] ? leg.Goal : goal, start, plan.Flags);
    }

    /// <summary>The fixture for one leg of a stage's walk (#2397): from <paramref name="start"/>, with the flags
    /// <paramref name="flags"/> the leg before left, to <paramref name="goal"/>.</summary>
    public FieldFixture Fixture(WalkGoal goal, Arrival start, IReadOnlyCollection<int> flags) =>
        walks.Fixture(new StoryFlagGraph(walks.Rows, events, flags, walks.World.FieldOf, walks.World.FunctionOf), start, goal);

    private List<StagePlan> Plan()
    {
        var plans = new List<StagePlan>();
        var flags = new HashSet<int>();
        var firstFlag = dungeon.FirstFlag;
        var at = EventFor(firstFlag, null) is { } first && walks.World.Map(first.Map) is { } firstMap ? walks.StartOn(firstMap) : null;
        var moved = false;
        var previous = EventFor(firstFlag, null);
        Pass(flags, previous?.Record, firstFlag);
        var left = Enumerable.Range(firstFlag + 1, dungeon.LastFlag - firstFlag).ToList();
        var flag = firstFlag;
        while (true)
        {
            var row = dungeon.Row(flag);
            var start = StartFlags(flags, row);
            // Past the last flag, the event that ends the last stage.
            // An event that sets several dungeon flags ends their stages at once, in flag order: map 187's e_1 sets 0x3c32
            // to 0x3c34, though map 186's lever s_1 sets 0x3c33 too (story-events.json, build 548ddc95).
            var again = previous is { } last && left.Count > 0 && last.Record.Sets.Contains(left[0]);
            var next = left.Count == 0 ? dungeon.LastFlag + 1 : again ? left[0] : Next(left, at, start);
            if ((again ? previous : EventFor(next, at?.Map, start)) is not { } ends)
            {
                var placed = events.Where(record => record.Sets.Contains(next)).Select(record => record.Function ?? record.Kind)
                    .Concat(walks.Unplaced.GetValueOrDefault(next) ?? []).Distinct(StringComparer.Ordinal).ToList();
                plans.Add(new(flag, row, "-", null, null, start, placed.Count > 0
                    ? $"no map's thing or entry runs what sets 0x{next:x}: {string.Join(", ", placed)}"
                    : $"no script sets 0x{next:x} with a constant"));
                // A scene, a fight or a map's script sets the next flag all the same (the warship's 0x3c41 to 0x3c47,
                // docs/findings/chapter7-story-steps-static.md): the stages after start with it set.
                flags.Add(next);
                previous = null;
            }
            else
            {
                var (plan, after, loaded) = Plan(flag, next, row, at, moved, ends, start);
                plans.Add(plan with { Next = next });
                (at, moved, previous) = (after, loaded, ends);
                Pass(flags, ends.Record, next);
                // What the legs set stays set (map 189's levers, #2397).
                flags.UnionWith(plan.Legs?.Select(leg => leg.Goal.Flag) ?? []);
            }
            if (!left.Remove(next))
            {
                return plans;
            }
            flag = next;
        }
    }

    // The flag whose stage comes next: the first left, or the second when its event needs neither the first, nor a flag
    // an event of the first's field sets, nor a flag left, and lies fewer crossings from `at`. The last flag keeps its
    // place: its stage ends the dungeon. Chapter 10's west wing (0x3c5c, map 572's entry) and east wing (0x3c5d, map
    // 570's door_0004) need none of each other's flags, and map 569's 0x3c5e needs 0x3142, which map 572's init sets
    // (story-events.json, build 548ddc95).
    private int Next(List<int> left, Arrival? at, IReadOnlyCollection<int> start)
    {
        if (left is not [var first, var second, ..] || second >= dungeon.LastFlag || at is null ||
            EventFor(first, at.Map, start) is not { } one || EventFor(second, at.Map, start) is not { } other)
        {
            return left[0];
        }
        var before = events.Where(record => record.Field == one.Record.Field).SelectMany(record => record.Sets).ToHashSet();
        var independent = !other.Record.Needs.Any(need => need == first || before.Contains(need) || left.Contains(need));
        return independent && Hops(other.Map, at.Map) < Hops(one.Map, at.Map) ? second : first;
    }

    private int Hops(int to, int from) => MapLinks.Hops(walks.World, to).GetValueOrDefault(from, int.MaxValue);

    // The plan of one stage, which `next`'s event ends, and where the player stands once it has ended: where the event's
    // map load puts them (#2377), with true, else where its way on leads. `moved`: `at` is such a load's.
    private (StagePlan Plan, Arrival? Next, bool Moved) Plan(
        int flag, int next, int row, Arrival? at, bool moved, (StoryTriggerRecord Record, int Map) ends,
        IReadOnlyCollection<int> start)
    {
        var world = walks.World;
        var map = world.Map(ends.Map)!;
        var kind = StoryFlagGraph.Kind(ends.Record)!.Value;
        var battle = ends.Record.Kind == "battle";
        var trigger = kind switch
        {
            TriggerKind.WalkIn => "walk-in",
            TriggerKind.Interact => "interact",
            _ when battle => "battle",
            _ => "entry",
        };
        var between = Between(row, flag, next);
        var loaded = ends.Record.Loads is [var load, ..] && world.Arrivals(load.Map) is var arrivals &&
            load.Position >= 0 && load.Position < arrivals.Count ? arrivals[load.Position] : null;
        var lands = at is null ? null : at.Map == map.Id ? at : between is null ? Lands(world, at, map.Id) : null;
        var first = walks.StartOn(map);
        var unmet = ends.Record.Needs.Except(start).ToList();
        var ending = kind == TriggerKind.Entry ? null : map.Things.First(placed => Is(map.Id, placed, ends.Record));
        // The things that set the needs the stage's start hasn't, walked to first (#2397); the event's other needs are
        // taken as set, as a row's walk takes its setter's.
        var (legs, covered) = kind == TriggerKind.Entry && !battle ? ([], []) : Legs(unmet, lands is null ? first : at, ends.Map, ending);
        // What the ending thing sets itself stays clear: map 212's fourth talk, a section's last stun.
        var own = ending is null ? [] : events.Where(record => record.Field == ends.Record.Field && Is(map.Id, ending, record))
            .SelectMany(record => record.Sets).ToHashSet();
        var flags = start.Union(ends.Record.Needs.Except(covered).Where(need => start.Contains(need) || !own.Contains(need)))
            .Except(ends.Record.NeedsOff).ToHashSet();
        if (battle && lands is not null && lands == at && unmet.Count > 0)
        {
            // Fought where the stage before arrives, once other events have set its needs: map 189's e_end needs its
            // three levers. The battle is taken as won on the arrival the last leg's walk starts with.
            return (unmet.All(covered.Contains)
                    ? new(flag, row, trigger, new(next, map.Id, lands.X, lands.Z, Y: lands.Y), at, flags, null, Legs: legs)
                    : new(flag, row, trigger, null, null, flags,
                        $"the battle that sets it on map {map.Id} needs {Needs(unmet)} first, which no map's thing sets"),
                at, moved);
        }
        if (kind == TriggerKind.Entry)
        {
            return lands is null || lands == at
                ? (new(flag, row, trigger, null, null, flags,
                    lands is null
                        ? between is { } scene ? $"row {scene}, which no field event ends, comes before map {map.Id}, whose entry ends it"
                            : $"no way on the world model places leads from map {at?.Map} to map {map.Id}"
                        : battle ? $"the battle that sets it is fought on map {map.Id}, where the stage before arrives"
                        : moved ? $"the script that sets it loads map {map.Id}, whose entry ends it"
                        : $"the way on that sets it leads into map {map.Id}, whose entry ends it",
                    OnArrival: lands is not null), loaded ?? lands ?? first, loaded is not null)
                : (new(flag, row, trigger, new(next, map.Id, lands.X, lands.Z, Y: lands.Y), at, flags, null, Legs: legs.Count > 0 ? legs : null), loaded ?? lands,
                    loaded is not null);
        }
        var thing = ending!;
        var (x, y, z) = RealWalks.Approach(map, thing);
        // The last stage's event sets no dungeon flag: its own first flag stands for it.
        var target = ends.Record.Sets.Contains(next) ? next : ends.Record.Sets[0];
        var goal = new WalkGoal(target, map.Id, x, z, Confirm: kind == TriggerKind.Interact, Y: y);
        var from = lands is null ? first : at;
        // The ending thing's own flag, when the event needs it (#2410).
        var last = own.Intersect(unmet).Order().Select(need => new StageLeg(goal with { Flag = need }, ends.Record.Function ?? thing.Id, thing.Kind) { Place = (thing.X, thing.Y, thing.Z) })
            .FirstOrDefault();
        return (from is null
                ? new(flag, row, trigger, null, null, flags, $"map {map.Id} has no arrival on its ground")
                : new StagePlan(flag, row, trigger, goal, from, flags, null, Legs: legs.Count > 0 ? legs : null) { Ending = last },
            loaded ?? (thing.Leads is { } leads && world.Map(leads.Map) is not null ? leads : new(map.Id, x, y, z)),
            loaded is not null);
    }

    // The things to walk to, from `from`, that set the flags of `unmet` a placed walk-in or confirm sets (#2397): each
    // time the nearest left, fewest crossings first, then the straight distance on the walker's map (none between
    // things on another); none on `ending` itself, which sets its own flag as it ends the stage (map 212's fourth
    // talk). A flag no such thing sets is taken as set. Covered is every flag of `unmet` the legs set.
    private (List<StageLeg> Legs, HashSet<int> Covered) Legs(IReadOnlyCollection<int> unmet, Arrival? from, int endMap, PlacedThing? ending)
    {
        var legs = new List<StageLeg>();
        var left = unmet.ToHashSet();
        var at = from;
        while (at is not null && left.Count > 0)
        {
            var near = events
                .Where(record => record.Sets.Any(left.Contains) && StoryFlagGraph.Kind(record) is TriggerKind.WalkIn or TriggerKind.Interact)
                .SelectMany(record => walks.World.MapsOf(record.Field).Select(map => walks.World.Map(map)!)
                    .SelectMany(map => map.Things.Where(thing => Is(map.Id, thing, record) && !(map.Id == endMap && thing == ending))
                        .Select(thing => (Record: record, Map: map, Thing: thing))))
                .Select(found => (found.Record, found.Map, found.Thing, Hops: Hops(found.Map.Id, at.Map),
                    Way: found.Map.Id == at.Map ? MathF.Sqrt(MathF.Pow(found.Thing.X - at.X, 2) + MathF.Pow(found.Thing.Z - at.Z, 2)) : 0))
                .Where(found => found.Hops != int.MaxValue)
                .OrderBy(found => found.Hops).ThenBy(found => found.Way)
                .FirstOrDefault();
            if (near.Record is null)
            {
                break;
            }
            var (x, y, z) = RealWalks.Approach(near.Map, near.Thing);
            var flag = near.Record.Sets.First(left.Contains);
            legs.Add(new(new(flag, near.Map.Id, x, z, Confirm: StoryFlagGraph.Kind(near.Record) == TriggerKind.Interact, Y: y),
                near.Record.Function ?? near.Thing.Id, near.Thing.Kind)
            {
                Place = (near.Thing.X, near.Thing.Y, near.Thing.Z),
            });
            left.ExceptWith(near.Record.Sets);
            at = new Arrival(near.Map.Id, x, y, z);
        }
        return (legs, [.. unmet.Except(left)]);
    }

    // Each flag with the functions of the placed events that set it: "0x2d30 (s_3)".
    private string Needs(IEnumerable<int> needs) => string.Join(", ", needs.Order().Select(need =>
        events.Where(record => record.Sets.Contains(need) && record.Function is not null).Select(record => record.Function!)
            .Distinct(StringComparer.Ordinal).ToList() is { Count: > 0 } by ? $"0x{need:x} ({string.Join(", ", by)})" : $"0x{need:x}"));

    // The first row that no field event ends (a calendar step) from the stage's row to the next stage's, or null.
    private int? Between(int row, int flag, int next) => flag == dungeon.LastFlag ? null
        : walks.Rows.FirstOrDefault(between => between.Row >= row && between.Row < dungeon.Row(next) &&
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
