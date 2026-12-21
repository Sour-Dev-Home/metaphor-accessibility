using System.Globalization;
using Metaphor.Features.Field;

namespace Metaphor.FieldWalk;

/// <summary>A step of a quest dungeon's loop (#2424), in the order the player takes them.</summary>
public enum QuestLeg
{
    /// <summary>Talking to whoever gives the quest.</summary>
    Giver,

    /// <summary>The travel map's point that loads the entrance: a menu choice, not a walk.</summary>
    Gate,

    /// <summary>From the entrance's arrival to the door or volume that leads into the floor.</summary>
    WayIn,

    /// <summary>Through the floor to the door at its end.</summary>
    End,

    /// <summary>Talking to whoever takes the quest in.</summary>
    TurnIn,
}

/// <summary>How one leg of a quest dungeon's loop goes (#2424): from <paramref name="Start"/> to <paramref name="Goal"/>,
/// triggering <paramref name="Thing"/> there; with no goal, <paramref name="Why"/> says why there is no walk.</summary>
/// <param name="Leg">Which leg.</param>
/// <param name="Goal">Where it ends, judged by <see cref="QuestGoalGraph.Flag"/>; null when there is no walk.</param>
/// <param name="Start">Where it starts: its map's first arrival that reaches the goal.</param>
/// <param name="Thing">The placed thing whose walk-in or confirm ends it.</param>
/// <param name="Why">Why there is no walk, or what stands for one.</param>
public sealed record QuestLegPlan(QuestLeg Leg, WalkGoal? Goal, Arrival? Start, string? Thing, string? Why)
{
    /// <summary>Whether there is nothing to do: a follower gives the quest.</summary>
    public bool Skipped { get; init; }

    /// <summary>Whether it is done without a walk: picking a released point on the travel map.</summary>
    public bool Given { get; init; }

    /// <summary>A thing its walk adds to the goal's map, or puts in place of the one of the same name: a floor's end that
    /// the world model holds no such thing for, such as a chest or an enemy spawn (#2434).</summary>
    public PlacedThing? Adds { get; init; }
}

/// <summary>One leg's result (#2424).</summary>
/// <param name="Leg">Which leg.</param>
/// <param name="Reached">Whether it got there, by a walk or as given.</param>
/// <param name="Walked">Whether it had a walk.</param>
/// <param name="Skipped">Whether it had nothing to do.</param>
/// <param name="From">The map the walk started on.</param>
/// <param name="To">The goal's map.</param>
/// <param name="StoppedOn">The map the walk ended on.</param>
/// <param name="Milliseconds">How long the walk took.</param>
/// <param name="Presses">How often the player pressed the objective key.</param>
/// <param name="Reason">Why it stopped, or what it owes the player when it got there.</param>
/// <param name="Crossed">The action spots it used and holes it walked over.</param>
public sealed record QuestLegWalk(
    QuestLeg Leg, bool Reached, bool Walked, bool Skipped, int? From, int? To, int? StoppedOn, long Milliseconds, int Presses,
    string Reason, string Crossed = "");

/// <summary>A quest dungeon's loop, walked (#2424): each leg from its own start, so a stop early in the loop doesn't hide
/// how the legs after it go.</summary>
public sealed record QuestDungeonWalk(QuestDungeon Dungeon, IReadOnlyList<QuestLegWalk> Legs)
{
    /// <summary>The first leg not reached, where the loop stops, or null when it goes round.</summary>
    public QuestLegWalk? Stop => Legs.FirstOrDefault(leg => !leg.Reached && !leg.Skipped);
}

/// <summary>The loops of the quest dungeons (#2424) over real maps: giver, travel point, way in, the floor's end door and
/// turn-in, each walked by the sweep's player with the mod's guidance, as <see cref="StageWalks"/> walks a dungeon's
/// stages. The floor's end is its placed door that loads no map, the first by name where there are two: on the 12 floors
/// that have one, <c>door_0002</c>, the boss door whose script fights the quest's battle in place
/// (docs/findings/side-dungeon-entrances-and-ends-static.md, game build 548ddc95). The way in and the floor are walked
/// with the quest accepted, so the side dungeons' guide leads (<see cref="SideDungeonGuide"/>). The travel map is a menu, so its leg is the point's release in <c>data/travel/</c>, and the walk in starts
/// at the entrance's first arrival on ground; that the point loads that arrival is [NEEDS VERIFICATION]. The story
/// flags are every step flag up to the first row of the quest's chapter, or of the last chapter when its data has
/// none.</summary>
public sealed class QuestDungeonWalks
{
    private readonly RealWalks walks;
    private readonly IReadOnlyList<ChapterRows> chapters;
    private readonly IReadOnlyDictionary<string, int> bossQuests;

    /// <summary>The loops over <paramref name="walks"/>, with the chapters' first rows <paramref name="chapters"/> and
    /// each floor's boss-door quest <paramref name="bossQuests"/> (<see cref="SideDungeonGuide.ShippedBossQuests"/> by
    /// default).</summary>
    public QuestDungeonWalks(RealWalks walks, IReadOnlyList<ChapterRows> chapters, IReadOnlyDictionary<string, int>? bossQuests = null)
    {
        ArgumentNullException.ThrowIfNull(walks);
        ArgumentNullException.ThrowIfNull(chapters);
        this.walks = walks;
        this.chapters = chapters;
        this.bossQuests = bossQuests ?? SideDungeonGuide.ShippedBossQuests(problem => throw new InvalidOperationException(problem));
    }

    /// <summary>The legs of <paramref name="quest"/>'s loop, in order.</summary>
    public IReadOnlyList<QuestLegPlan> Plan(QuestDungeon quest)
    {
        ArgumentNullException.ThrowIfNull(quest);
        var world = walks.World;
        var entrance = world.MapsOf(quest.Entrance).Select(world.Map).OfType<WorldMap>().FirstOrDefault();
        // Into another field of the same dungeon, as the guide's way in: same group, same tens (f_0178 holds two).
        var inside = FieldFilesWorld.FileNumbers(quest.Entrance)!.Value;
        var way = entrance?.Things.Where(thing => thing.Leads is { } leads && leads.Map != entrance.Id && world.Map(leads.Map) is not null &&
                world.FieldOf(leads.Map) is { } field && field != quest.Entrance &&
                FieldFilesWorld.FileNumbers(field) is { } next && next.A == inside.A && next.B / 10 == inside.B / 10)
            .OrderBy(thing => thing.Id, StringComparer.Ordinal).FirstOrDefault();
        var floor = way is { Leads: { } into } ? world.Map(into.Map)
            : world.MapsOf(Floor(quest.Entrance)).Select(world.Map).OfType<WorldMap>().FirstOrDefault();
        return
        [
            quest.Giver is { } giver ? Talk(QuestLeg.Giver, giver)
                : quest.Follower is not null ? new(QuestLeg.Giver, null, null, null, "a follower gives it") { Skipped = true }
                : new(QuestLeg.Giver, null, null, null, "its data places no giver"),
            Gate(quest, entrance),
            WayIn(entrance, way),
            End(quest, floor, way?.Leads),
            quest.TurnIn is { } turnIn ? Talk(QuestLeg.TurnIn, turnIn)
                : quest.Closing is { } closing ? new(QuestLeg.TurnIn, null, null, null, closing) { Skipped = true }
                : new(QuestLeg.TurnIn, null, null, null, "its data names no turn-in talk"),
        ];
    }

    /// <summary>The story flags each leg of <paramref name="quest"/>'s loop starts with.</summary>
    public IReadOnlyCollection<int> Flags(QuestDungeon quest)
    {
        ArgumentNullException.ThrowIfNull(quest);
        var first = walks.Rows.Min(row => row.Starts);
        var opens = chapters.FirstOrDefault(chapter => chapter.Chapter == quest.Chapter) ?? (chapters.Count > 0 ? chapters[^1] : null);
        var current = opens is null ? first
            : walks.Rows.Where(row => row.Row <= opens.First).Select(row => row.Starts).DefaultIfEmpty(first).Max();
        return [.. Enumerable.Range(first, current - first + 1)];
    }

    /// <summary>The fixture for <paramref name="plan"/>, a leg of <paramref name="quest"/>'s loop that has a walk, with the
    /// flags <paramref name="flags"/>, following the quest as if chosen on the quest list (#2240). The way in and the
    /// floor walk with the quest accepted, the state the side dungeons' guide leads by
    /// (<see cref="SideDungeonGuide.AcceptedState"/>); the giver with it obtained and not yet taken, the turn-in with it
    /// ready (<see cref="FollowedQuest"/>).</summary>
    public FieldFixture Fixture(QuestDungeon quest, QuestLegPlan plan, IReadOnlyCollection<int> flags)
    {
        ArgumentNullException.ThrowIfNull(quest);
        ArgumentNullException.ThrowIfNull(plan);
        if (plan is not { Goal: { } goal, Start: { } start, Thing: { } thing })
        {
            throw new ArgumentException($"the {plan.Leg} leg has no walk: {plan.Why}", nameof(plan));
        }
        var world = walks.World;
        var fixture = walks.Fixture(
            new QuestGoalGraph(new StoryFlagGraph(walks.Rows, walks.Events, flags, world.FieldOf, world.FunctionOf), goal.Map, thing),
            start, goal);
        if (plan.Adds is { } added)
        {
            fixture = fixture with { World = new ThingAdded(fixture.World, goal.Map, added) };
        }
        var state = plan.Leg switch
        {
            QuestLeg.Giver => FollowedQuest.ObtainedState,
            QuestLeg.TurnIn => FollowedQuest.ReadyState,
            _ => SideDungeonGuide.AcceptedState,
        };
        return fixture with { QuestStates = new Dictionary<int, int> { [quest.Quest] = state }, Followed = quest.Quest };
    }

    /// <summary>Walks every leg of each of <paramref name="quests"/>, each with a new player from
    /// <paramref name="player"/>; <paramref name="played"/> hears each walk as it ends.</summary>
    public IReadOnlyList<QuestDungeonWalk> Walk(
        IEnumerable<QuestDungeon> quests, Func<IWalkPlayer> player, string settings, Action<string>? progress = null,
        Action<WalkSummary, WalkSession>? played = null)
    {
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(player);
        var results = new List<QuestDungeonWalk>();
        foreach (var quest in quests)
        {
            var flags = Flags(quest);
            var walk = new QuestDungeonWalk(quest, [.. Plan(quest).Select(plan => Walk(quest, plan, flags, player, settings, played))]);
            results.Add(walk);
            progress?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"{quest.Kind} {quest.Quest}: {(walk.Stop is { } stop ? $"stops at {Name(stop.Leg)}: {stop.Reason}" : "round")}"));
        }
        return results;
    }

    /// <summary>A leg's name in the table.</summary>
    public static string Name(QuestLeg leg) => leg switch
    {
        QuestLeg.Giver => "giver",
        QuestLeg.Gate => "travel point",
        QuestLeg.WayIn => "way in",
        QuestLeg.End => "floor's end",
        _ => "turn-in",
    };

    private QuestLegWalk Walk(
        QuestDungeon quest, QuestLegPlan plan, IReadOnlyCollection<int> flags, Func<IWalkPlayer> player, string settings,
        Action<WalkSummary, WalkSession>? played)
    {
        if (plan.Skipped || plan.Given || plan is not { Goal: { } goal, Start: { } start })
        {
            return new(plan.Leg, plan.Given, false, plan.Skipped, null, plan.Start?.Map, null, 0, 0, plan.Why ?? "no walk");
        }
        using var field = VirtualField.Start(Fixture(quest, plan, flags), settings);
        var session = new WalkSession(field, Sweep.StageBudgetMilliseconds);
        var walker = player();
        walker.Play(session);
        var summary = WalkSummary.Of(
            string.Create(CultureInfo.InvariantCulture, $"{quest.Kind} {quest.Quest}, {Name(plan.Leg)}"), walker.Name, session);
        played?.Invoke(summary, session);
        return new(plan.Leg, summary.Reached, true, false, start.Map, goal.Map, field.Game.Map.Id, summary.Milliseconds,
            summary.ObjectivePresses, summary.Reached ? Sweep.WalkedOn(session) : Sweep.Reason(session, summary, "the leg's thing"),
            Sweep.Crossed(field.Game));
    }

    // A talk to `person`: the placed NPC of that name on a map of their field, from the first arrival that reaches them.
    private QuestLegPlan Talk(QuestLeg leg, QuestPerson person)
    {
        foreach (var map in walks.World.MapsOf(person.Field).Select(walks.World.Map).OfType<WorldMap>())
        {
            if (map.Things.FirstOrDefault(thing => thing.Kind == ThingKind.Person && thing.Id == person.Name) is not { } placed)
            {
                continue;
            }
            var (x, y, z) = RealWalks.Approach(map, placed);
            return (walks.StartFor(map, x, y, z) ?? walks.StartOn(map)) is { } start
                ? new(leg, new WalkGoal(QuestGoalGraph.Flag, map.Id, x, z, Confirm: true, Y: y), start, placed.Id, null)
                : new(leg, null, null, null, string.Create(CultureInfo.InvariantCulture, $"map {map.Id} has no arrival on its ground"));
        }
        return new(leg, null, null, null, $"no map of {person.Field} places the person");
    }

    private QuestLegPlan Gate(QuestDungeon quest, WorldMap? entrance) =>
        quest.TravelMap is not { } point ? new(QuestLeg.Gate, null, null, null, "its data names no travel point")
        : !quest.TravelOpen ? new(QuestLeg.Gate, null, null, null, Text($"the travel point to map {point} isn't released"))
        : entrance is null ? new(QuestLeg.Gate, null, null, null, $"{quest.Entrance} isn't in the world model")
        : point != entrance.Id ? new(QuestLeg.Gate, null, null, null, Text($"the travel point loads map {point}, not the entrance, map {entrance.Id}"))
        : walks.StartOn(entrance) is not { } start ? new(QuestLeg.Gate, null, null, null, Text($"map {entrance.Id} has no arrival on its ground"))
        : new(QuestLeg.Gate, null, start, null, Text($"released; taken as arriving at map {entrance.Id}'s first arrival")) { Given = true };

    private QuestLegPlan WayIn(WorldMap? entrance, PlacedThing? way)
    {
        if (entrance is null || walks.StartOn(entrance) is not { } start)
        {
            return new(QuestLeg.WayIn, null, null, null, "no entrance with an arrival on its ground");
        }
        if (way is null)
        {
            return new(QuestLeg.WayIn, null, null, null, Text($"no placed door or volume leads from map {entrance.Id} into the dungeon"));
        }
        var (x, y, z) = RealWalks.Approach(entrance, way);
        return new(QuestLeg.WayIn, new WalkGoal(QuestGoalGraph.Flag, entrance.Id, x, z, Confirm: way.Kind == ThingKind.Door || way.Prompt, Y: y),
            start, way.Id, null);
    }

    // The floor's end: its placed door that loads no map, the first by name (door_0002 of map 315's two), from where
    // the way in leads, or the floor's first arrival when no placed way does. A quest whose floor's scripts place its end
    // elsewhere (#2434) ends there instead (EndElsewhere); else none when the floor's boss door asks about another quest
    // (97, 98, 99, 120): it doesn't end this one.
    private QuestLegPlan End(QuestDungeon quest, WorldMap? floor, Arrival? into)
    {
        if (quest.End is { } elsewhere)
        {
            return EndElsewhere(elsewhere, into);
        }
        if (floor is null)
        {
            return new(QuestLeg.End, null, null, null, $"no floor after {quest.Entrance} in the world model");
        }
        var end = floor.Things.Where(thing => thing.Kind == ThingKind.Door && thing.Leads is null)
            .OrderBy(thing => thing.Id, StringComparer.Ordinal).FirstOrDefault();
        if (end is null)
        {
            return new(QuestLeg.End, null, null, null, Text($"map {floor.Id} places no door that loads no map; where the quest ends on it isn't walked (#2434)"));
        }
        if (walks.World.FieldOf(floor.Id) is { } field && bossQuests.TryGetValue(field, out var boss) && boss != quest.Quest)
        {
            return new(QuestLeg.End, null, null, null, Text($"map {floor.Id}'s boss door fights quest {boss}'s battle; where this one ends isn't walked (#2434)"));
        }
        var (x, y, z) = RealWalks.Approach(floor, end);
        return (into is { } arrival && arrival.Map == floor.Id ? arrival : walks.StartOn(floor)) is { } start
            ? new(QuestLeg.End, new WalkGoal(QuestGoalGraph.Flag, floor.Id, x, z, Confirm: true, Y: y), start, end.Id, null)
            : new(QuestLeg.End, null, null, null, Text($"map {floor.Id} has no arrival on its ground"));
    }

    // A floor end the scripts place (#2434): the walk-in volume of its name, which the floor's init lets act once the quest
    // is accepted (its flag, the volume's requires, is set then: the walk drops the need, as the fixture's quest is
    // accepted); else a gimmick to confirm by at a chest or gather point, or an enemy to stun at a spawn, standing for
    // the end's event or battle. The thing nearest the start in a straight line; how the battle's count of kills goes
    // isn't walked [NEEDS VERIFICATION].
    private QuestLegPlan EndElsewhere(QuestEnd end, Arrival? into)
    {
        var world = walks.World;
        if (world.MapsOf(end.Field).Select(world.Map).OfType<WorldMap>().FirstOrDefault() is not { } floor)
        {
            return new(QuestLeg.End, null, null, null, $"{end.Field}, where its {end.Kind} end is, isn't in the world model");
        }
        var start = into is { } arrival && arrival.Map == floor.Id ? arrival : walks.StartOn(floor);
        if (start is null)
        {
            return new(QuestLeg.End, null, null, null, Text($"map {floor.Id} has no arrival on its ground"));
        }
        var nearest = end.Things.MinBy(thing => (thing.X - start.X) * (thing.X - start.X) + (thing.Z - start.Z) * (thing.Z - start.Z))!;
        var placed = end.Kind == "volume"
            ? floor.Things.FirstOrDefault(thing => thing.Kind == ThingKind.Trigger && thing.Id == nearest.Name) is { } volume
                ? volume with { Requires = null }
                : null
            : new PlacedThing(nearest.Name, end.Kind == "spawns" ? ThingKind.Enemy : ThingKind.Gimmick, nearest.X, nearest.Y, nearest.Z);
        if (placed is null)
        {
            return new(QuestLeg.End, null, null, null, Text($"map {floor.Id} places no volume {nearest.Name}"));
        }
        var (x, y, z) = RealWalks.Approach(floor, placed);
        return new(QuestLeg.End, new WalkGoal(QuestGoalGraph.Flag, floor.Id, x, z, Confirm: placed.Kind != ThingKind.Trigger || placed.Prompt, Y: y),
            start, placed.Id, Text($"its {end.Kind} end, {placed.Id}"))
        { Adds = placed };
    }

    // The floor's field after an entrance: f_0173_031's is f_0173_032.
    private static string Floor(string entrance) => FieldFilesWorld.FileNumbers(entrance) is { } numbers
        ? string.Create(CultureInfo.InvariantCulture, $"f_{numbers.A:0000}_{numbers.B + 1:000}")
        : entrance;

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}

/// <summary>A world with <paramref name="thing"/> on map <paramref name="map"/>, in place of any thing of its name there:
/// a quest's floor end for its walk (#2434).</summary>
internal sealed class ThingAdded(IWorldModel world, int map, PlacedThing thing) : IWorldModel
{
    /// <inheritdoc/>
    public WorldMap? Map(int id) => world.Map(id) is { } found && id == map ? With(found) : world.Map(id);

    /// <inheritdoc/>
    public IReadOnlyList<WorldMap> Maps => [.. world.Maps.Select(found => found.Id == map ? With(found) : found)];

    /// <inheritdoc/>
    public IReadOnlyList<Arrival> Arrivals(int id) => world.Arrivals(id);

    private WorldMap With(WorldMap found) => found with { Things = [.. found.Things.Where(other => other.Id != thing.Id), thing] };
}
