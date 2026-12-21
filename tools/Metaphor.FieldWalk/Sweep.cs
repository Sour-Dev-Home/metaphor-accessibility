using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Metaphor.FieldWalk;

/// <summary>One row's walk in a sweep (#1871): the row, its target flag, the map walked, and whether the player got
/// there, how long it took, and why not. <paramref name="Simulated"/>: time ends the row, and <see cref="TimeWalks"/>
/// simulated it (its steps, or why it stopped, in <paramref name="Reason"/>). <paramref name="EndMap"/>: the map the walk
/// left the player on, such as where the event that ends the row sends them; <paramref name="With"/>: the row whose walk
/// set this row's flag too, by one event.</summary>
public sealed record RowWalk(
    int Row, int Flag, string Trigger, int? Map, bool Walked, bool Reached, long Milliseconds, int Presses, int NoMarker,
    string Reason, string Crossed = "", bool Simulated = false, int? EndMap = null, int? With = null);

/// <summary>One dungeon stage's walk in a sweep (#2037): its flag and row, how its end is set off, the maps it starts
/// on and leads to (none without a walk), the map the player stopped on, and whether they got there, how long it took,
/// and why not. A stage with no walk is reached when it ends on the arrival the stage before reached (#2377,
/// <see cref="StagePlan.OnArrival"/>).</summary>
public sealed record StageWalk(
    int Flag, int Row, string Trigger, int? From, int? To, int? StoppedOn, bool Reached, long Milliseconds, int Presses,
    string Reason, string Crossed = "")
{
    /// <summary>Whether the stage was walked.</summary>
    public bool Walked => From is not null;
}

/// <summary>One map's route coverage in a sweep (#1871): whether it loads with ground, and how many of its ways on
/// (doors, exits) a route over the ground reaches from its first arrival or from where a reached way on leads.</summary>
public sealed record MapCoverage(int Map, string? Field, string Status, bool Ground, int Ways, int Reached, string Reason)
{
    /// <summary>Why each way on not reached isn't (<see cref="WayCauses"/>, #2349), by way, in the map's order.</summary>
    public IReadOnlyList<(string Way, string Cause)> Causes { get; init; } = [];
}

/// <summary>The sweep over the objective rows and every map of the world model (#1871); <see cref="CoverageTable"/> writes
/// its table.</summary>
public static partial class Sweep
{
    /// <summary>The mod's settings on a sweep's walks: the defaults, and the testing settings they need: routes over the
    /// game's own action spots (#2054; a walk that used one says so in its Assumed crossings column), what a stage needs
    /// first (#2410), the side dungeons' kind-6 points (#2420), which the quest dungeons' floors are walked by (#2424),
    /// routes through the stairs and warps that move the player within a map (#2438), and following a quest chosen on
    /// the quest list, which the quest dungeons' loops follow (#2240).</summary>
    public const string Settings =
        """{"field":{"routeCrossings":true,"objectiveNeeds":true,"objectiveSideDungeons":true,"routeMoves":true,"followQuest":true}}""";

    /// <summary>The settings file with the <c>field</c> settings <paramref name="names"/> (comma-separated, such as
    /// <c>routeCrossings,shutDoors</c>; empty for the defaults) on.</summary>
    public static string SettingsWith(string names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return JsonSerializer.Serialize(new
        {
            field = names.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct()
                .ToDictionary(name => name, _ => true),
        });
    }

    /// <summary>Why a row a dungeon's clear script ends isn't reached when <see cref="Dungeon.Walked"/> has no such dungeon
    /// (row 89's <c>D11_clear_yoru</c>, #2351).</summary>
    public const string NoStageWalk = "its dungeon's clear script ends it, and the sweep walks none of that dungeon's stages";

    /// <summary>How long a row's walk may take.</summary>
    public const long RowBudgetMilliseconds = 180_000;

    /// <summary>How long a dungeon stage's walk may take: over as many as six maps.</summary>
    public const long StageBudgetMilliseconds = 600_000;

    /// <summary>Chapter 1's field objective rows, the ones #1871 counts (#1870's first <c>row-setters.json</c>).</summary>
    public const int ChapterOneRows = 28;

    /// <summary>How many times the follow-the-mod player may ask on a dungeon stage's walk.</summary>
    public const int StagePresses = 40;

    /// <summary>How many cells a map's route to one way may search.</summary>
    public const int MapRouteCells = 150_000;

    /// <summary>Walks every row of <paramref name="walks"/> with the player <paramref name="player"/> makes.</summary>
    public static IReadOnlyList<RowWalk> Rows(RealWalks walks, Func<IWalkPlayer> player, Action<string>? progress = null, string settings = Settings, WalkTrace? trace = null)
    {
        ArgumentNullException.ThrowIfNull(walks);
        ArgumentNullException.ThrowIfNull(player);
        var results = new List<RowWalk>();
        RowPlan? before = null;
        foreach (var row in walks.Rows)
        {
            var plan = walks.Plan(row);
            var trigger = Trigger(plan);
            var shared = before is not null && results.Count > 0 ? SetTogether(before, plan, results[^1]) : null;
            before = plan;
            if (shared is not null)
            {
                results.Add(shared);
                continue;
            }
            if (plan.Goal is null)
            {
                results.Add(new(row.Row, row.Target, trigger, null, false, false, 0, 0, 0, plan.Problem ?? "no walk"));
                continue;
            }
            using var field = VirtualField.Start(walks.Fixture(plan), settings);
            var session = new WalkSession(field, RowBudgetMilliseconds);
            var walker = player();
            walker.Play(session);
            var summary = WalkSummary.Of(string.Create(CultureInfo.InvariantCulture, $"row {row.Row}"), walker.Name, session);
            trace?.Write(summary, session);
            results.Add(new(
                row.Row, row.Target, trigger, plan.Goal.Map, true, summary.Reached, summary.Milliseconds,
                summary.ObjectivePresses, summary.NoMarker, summary.Reached ? "" : Reason(session, summary), Crossed(field.Game),
                EndMap: field.Game.Map.Id));
            progress?.Invoke(string.Create(CultureInfo.InvariantCulture, $"row {row.Row}: {(summary.Reached ? "reached" : results[^1].Reason)}"));
        }
        return results;
    }

    /// <summary>The walk of <paramref name="plan"/>'s row when the event its walk sets off is the one
    /// <paramref name="before"/>'s walk set off, as map 184's <c>e_2</c> sets rows 38's and 39's flags together
    /// (<c>row-setters.json</c>, docs/findings/chapter4-story-steps-static.md): that row is never current in a field, so
    /// <paramref name="walked"/>, the row before's walk, ends it too. Null when the events differ or the row before had no
    /// walk.</summary>
    public static RowWalk? SetTogether(RowPlan before, RowPlan plan, RowWalk walked)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(walked);
        if (before.Setter is not { } setter || plan.Setter?.Id != setter.Id || !walked.Walked || walked.Row != before.Row.Row)
        {
            return null;
        }
        var with = walked.With ?? walked.Row;
        return walked with
        {
            Row = plan.Row.Row,
            Flag = plan.Row.Target,
            Trigger = Trigger(plan),
            With = with,
            Reason = walked.Reached
                ? string.Create(CultureInfo.InvariantCulture, $"row {with}'s walk: one event sets both flags")
                : walked.Reason,
        };
    }

    /// <summary><paramref name="rows"/> with each row time ends simulated by <paramref name="time"/> (#1871): a row walked
    /// to its calendar call goes on from that walk; a dungeon's clear (<see cref="Dungeon.Clears"/>: row 18's
    /// <c>common_D4_clear_yoru</c>, row 49's <c>common_D7_clear_yoru</c>) needs <paramref name="stages"/>' walk of that
    /// <see cref="Dungeon"/>'s last stage reached.</summary>
    public static IReadOnlyList<RowWalk> Simulate(
        IReadOnlyList<RowWalk> rows, RealWalks walks, TimeWalks time, IReadOnlyList<StageWalk>? stages)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(walks);
        ArgumentNullException.ThrowIfNull(time);
        var simulated = new List<RowWalk>();
        int? left = null;
        GameTime? leftAt = null;
        var inSlot = false;
        var before = false;
        foreach (var walk in rows.OrderBy(walk => walk.Row))
        {
            var found = walks.Rows.FirstOrDefault(row => row.Row == walk.Row);
            if (found is not { } row || walks.CalendarCalls(row) is not { } calls || !TimeWalks.Applies(calls))
            {
                // A walked row leaves the player where its walk ended, as where its event sends them; the next simulated
                // row starts there. An event that calls no calendar leaves the time as it was: the slot that made the
                // row current, or, for a row one event ended with the row before, that row's.
                left = walk.Reached ? walk.EndMap ?? walk.Map : null;
                var stays = walk.Reached && !walks.Events.Any(record => record.CallsCalendarWith(walk.Flag));
                leftAt = stays
                    ? (found is null ? null : time.SetBy(found.Starts)) ?? (walk.With is not null ? leftAt : null)
                    : null;
                // No slot set this row's start either: a field event did, in the slot the next row starts in (map 219's
                // post_fadein_init sets row 52's start on 08-13 yoru, and map 1's door KING01_CHURCH01, row 52's walk,
                // sends the player to map 114 then).
                inSlot = stays && leftAt is null;
                before = walk.Reached;
                simulated.Add(walk);
                continue;
            }
            // A row with a calendar call must have walked to it, whatever the walk's plan said.
            (int Map, bool Reached)? called = calls.Setters.Any(setter => setter.CallsCalendar)
                ? (walk.Map ?? 0, walk.Walked && walk.Reached)
                : null;
            // A row whose start the row before's event set and called the calendar for moves on only if that row got there.
            var dungeon = Dungeon.Walked.FirstOrDefault(dungeon => dungeon.Clears(calls));
            var cleared = dungeon is not null && stages?.Any(stage => stage.Flag == dungeon.LastFlag && stage.Reached) == true;
            var plan = time.Plan(
                calls, called, cleared, left,
                called is null && walks.StartedByCall(calls) ? before : null, leftAt ?? (inSlot ? time.EventSlot(calls) : null));
            left = plan.Reached ? plan.EndMap : null;
            leftAt = null;
            inSlot = false;
            before = plan.Reached;
            simulated.Add(walk with
            {
                Reached = plan.Reached,
                Simulated = true,
                Reason = plan.Reached ? plan.Summary
                    : walk.Walked && !walk.Reached ? $"{plan.Problem}: {walk.Reason}"
                    : plan.Problem == TimeWalks.NotCleared && dungeon is null ? NoStageWalk
                    : plan.Problem ?? "",
            });
        }
        return simulated;
    }

    /// <summary>How <paramref name="plan"/>'s row ends, for the table: its setter's trigger, <c>calendar, by …</c> when
    /// the walk goes to the event that calls the calendar, or every setter's when there is no walk.</summary>
    public static string Trigger(RowPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return plan.Setter is { } setter
            ? setter.CallsCalendar ? $"calendar, by {setter.Trigger}" : setter.Trigger
            : string.Join("/", plan.Row.Setters.Select(any => any.Trigger).Distinct());
    }

    /// <summary>Walks the stages of each of <paramref name="dungeons"/> in turn, over <paramref name="walks"/> (the sweep's
    /// dungeons are <see cref="Dungeon.Walked"/>, #2392).</summary>
    public static IReadOnlyList<StageWalk> Stages(
        RealWalks walks, IEnumerable<Dungeon> dungeons, Func<IWalkPlayer> player, Action<string>? progress = null, string settings = Settings, WalkTrace? trace = null)
    {
        ArgumentNullException.ThrowIfNull(walks);
        ArgumentNullException.ThrowIfNull(dungeons);
        return dungeons.SelectMany(dungeon => Stages(new StageWalks(walks, dungeon), player, progress, settings, trace)).ToList();
    }

    /// <summary>Walks every dungeon stage of <paramref name="stages"/> with the player <paramref name="player"/> makes.
    /// </summary>
    public static IReadOnlyList<StageWalk> Stages(StageWalks stages, Func<IWalkPlayer> player, Action<string>? progress = null, string settings = Settings, WalkTrace? trace = null)
    {
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(player);
        var results = new List<StageWalk>();
        foreach (var plan in stages.Plans)
        {
            if (plan is not { Goal: not null, Start: not null })
            {
                results.Add(Unwalked(plan, results));
                continue;
            }
            var walk = StageRun.Walk(stages, plan, player, settings, trace is null ? null : trace.Write);
            results.Add(walk);
            progress?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"flag 0x{plan.Flag:x}: {(walk.Reached ? "reached" : $"stopped on map {walk.StoppedOn}: {walk.Reason}")}"));
        }
        return results;
    }

    /// <summary>The result of <paramref name="plan"/>, which has no walk, after the stages <paramref name="before"/>: reached
    /// when it ends on the arrival the stage before reached (<see cref="StagePlan.OnArrival"/>, #2377).</summary>
    public static StageWalk Unwalked(StagePlan plan, IReadOnlyList<StageWalk> before)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(before);
        return new(plan.Flag, plan.Row, plan.Trigger, null, null, null, plan.OnArrival && before is [.., { Reached: true }], 0, 0,
            plan.Problem ?? "no walk");
    }

    /// <summary>Each map of the index: whether it loads with ground, and which of its ways on a route reaches from its
    /// first arrival or from where a way on so reached leads (<see cref="WaysReached"/>).</summary>
    public static IReadOnlyList<MapCoverage> Maps(RealWalks walks, Action<string>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(walks);
        var results = new List<MapCoverage>();
        // Where each map's ways on lead, by the map they lead to, for WayCauses. A part a reached way on leads into is
        // reached already, so only those no reached way on leads to can still name a cause.
        var entries = walks.World.Index.Select(entry => walks.World.Map(entry.Map)).OfType<WorldMap>()
            .SelectMany(from => from.Things.Where(thing => thing.Leads is { } leads && leads.Map != from.Id))
            .ToLookup(thing => thing.Leads!.Map, thing => thing.Leads!);
        var flood = new FloodReach();
        var reachedWays = WaysReached.Of(
            [.. walks.World.Index.Select(entry => walks.World.Map(entry.Map)).OfType<WorldMap>()
                .Where(map => map.Surface is not NavSurface nav || nav.Graph is not null)
                .Select(map => (Map: map, Start: walks.StartOn(map)))
                .Where(start => start.Start is not null)
                .Select(start => (start.Map, start.Start!))],
            lead => PutsOnArrival(walks, lead),
            map => Joins(walks.World, map),
            (map, from, thing) => RealWalks.ReachesThing(map, from, thing, flood.Reaches));
        foreach (var entry in walks.World.Index)
        {
            var reason = entry.Reasons.Count > 0 ? string.Join("; ", entry.Reasons) : "";
            if (walks.World.Map(entry.Map) is not { } map)
            {
                results.Add(new(entry.Map, entry.Field, entry.Status, false, 0, 0, reason.Length > 0 ? reason : "not loaded"));
                continue;
            }
            var ground = map.Surface is not NavSurface nav || nav.Graph is not null;
            var ways = map.Things.Where(thing => thing.Leads is not null).ToList();
            if (!ground)
            {
                results.Add(new(entry.Map, entry.Field, entry.Status, false, ways.Count, 0, reason.Length > 0 ? reason : "no navmesh"));
                continue;
            }
            if (walks.StartOn(map) is not { } start)
            {
                results.Add(new(entry.Map, entry.Field, entry.Status, true, ways.Count, 0,
                    walks.World.Arrivals(entry.Map).Count == 0 ? "no arrival points in its file" : "no arrival on the ground"));
                continue;
            }
            var unreached = ways.Where(way => !reachedWays[map.Id].Contains(way)).ToList();
            var reached = ways.Count - unreached.Count;
            var causes = unreached.Count > 0
                ? WayCauses.Of(map, start, unreached, [.. walks.World.Arrivals(entry.Map).Where(arrival =>
                    map.GroundAt(arrival.X, arrival.Z, arrival.Y, 200) is not null)], [.. entries[entry.Map]], RealWalks.Reaches)
                : [];
            results.Add(new(entry.Map, entry.Field, entry.Status, true, ways.Count, reached,
                ways.Count == 0 ? "no ways on" : reached < ways.Count ? "some ways on not reached" : "")
            {
                Causes = [.. causes.Select(found => (found.Way.Id, found.Cause))],
            });
            progress?.Invoke(string.Create(CultureInfo.InvariantCulture, $"map {entry.Map}: {reached}/{ways.Count}") +
                string.Concat(causes.Select(found => $"; {found.Way.Id}: {found.Cause}")));
        }
        return results;
    }

    /// <summary>The things of <paramref name="map"/> that move a player within it, for <see cref="WaysReached"/>, each with
    /// where: its volumes' moves (<see cref="FieldFilesWorld.Moves"/>), its action spots' landings (#2054, as the walks
    /// take them) and each end of its crossable gaps to the other (<see cref="FieldFilesWorld.Links"/>), all on game
    /// build 548ddc95. A gap's end is a point of its own floor only: no reach past the ground's end, no other floor.
    /// Flags are left out, as the map table leaves them out everywhere: a move or a spot counts if it acts in some
    /// story state.</summary>
    public static IEnumerable<(PlacedThing Thing, Arrival To)> Joins(FieldFilesWorld world, WorldMap map)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(map);
        return world.Moves(map.Id)
            .Concat(map.Things.Where(thing => thing is { Kind: ThingKind.Crossing, Lands: not null })
                .Select(thing => (thing, thing.Lands! with { Map = map.Id })))
            .Concat(world.Links(map.Id).SelectMany(link => new[] { (link.Start, link.End), (link.End, link.Start) })
                .Select(ends => (new PlacedThing("gap", ThingKind.Trigger, ends.Item1.X, ends.Item1.Y, ends.Item1.Z, Radius: 0, Rise: 0),
                    ends.Item2)));
    }

    /// <summary>Where arriving at <paramref name="lead"/> sets the player down, in any story state: there, and where an
    /// entry script of its map loads them (#2377: map 568's <c>post_fadein_init</c> loads map 566's position 0) or puts
    /// them (<see cref="EntryPlacement"/>), whatever flags those need, on game build 548ddc95. The walks take only the load
    /// the flags allow (<see cref="StoryFlagGraph.MovedOnEntry"/>); the map table asks what any state reaches.</summary>
    public static IEnumerable<Arrival> PutsOnArrival(RealWalks walks, Arrival lead)
    {
        ArgumentNullException.ThrowIfNull(walks);
        ArgumentNullException.ThrowIfNull(lead);
        yield return lead;
        if (walks.World.FieldOf(lead.Map) is not { } field)
        {
            yield break;
        }
        foreach (var load in walks.Events
            .Where(record => record.Field == field && StoryFlagGraph.Kind(record) == TriggerKind.Entry)
            .SelectMany(record => record.Loads ?? []))
        {
            if (walks.World.Arrivals(load.Map) is var arrivals && load.Position >= 0 && load.Position < arrivals.Count)
            {
                yield return arrivals[load.Position];
            }
        }
        foreach (var placed in EntryPlacement.Known.Where(known => known.Field == field))
        {
            yield return new Arrival(lead.Map, placed.X, placed.Y, placed.Z);
        }
    }

    /// <summary>What a walk that got there owes to the player and not to the mod: how often it walked on from where the
    /// mod said it already was at the objective (<see cref="FollowTheModPlayer.WalksOn"/>); empty for none.</summary>
    public static string WalkedOn(WalkSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.Transcript.Count(entry => entry.Text.EndsWith(FollowTheModPlayer.WalksOn, StringComparison.Ordinal)) is > 0 and var times
            ? string.Create(CultureInfo.InvariantCulture, $"walked on {times} times from where the mod said it was there")
            : "";
    }

    /// <summary>The action spots the player used (#2054) and the holes they walked over (#1580), by map and spot,
    /// in order; empty for none.</summary>
    public static string Crossed(FakeFieldGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return string.Join(", ", game.Crossed.Select(used => string.Create(
            CultureInfo.InvariantCulture, $"{used.Map} {used.Spot.Id} ({used.Spot.X:0}, {used.Spot.Z:0})")));
    }

    /// <summary>Why a walk failed, in the walk's own words: the player's reason or the budget, with anything the mod said
    /// in quotes (which may be the game's text) left out. <paramref name="target"/> names what the walk had to set off:
    /// a quest loop's leg ends at a talk or a door, not a row's trigger (#2424).</summary>
    public static string Reason(WalkSession session, WalkSummary summary, string target = "the row's trigger")
    {
        var why = session.GaveUp ?? (session.Elapsed >= session.BudgetMilliseconds ? "the time budget ran out" : summary.Why ?? "unknown");
        why = Quoted().Replace(why, "\"…\"");
        // The mod's guidance ended at a spot that isn't in the trigger: the commonest way a real row fails.
        return session.Transcript.Any(entry => entry.Kind == EntryKind.Said &&
                entry.Text.StartsWith(Features.Field.ObjectiveGuide.ArrivedText, StringComparison.Ordinal))
            ? "the mod said it was at the objective, but " + target + " didn't fire there (" + why + ")"
            : why;
    }

    [GeneratedRegex("\"[^\"]*\"")]
    private static partial Regex Quoted();
}
