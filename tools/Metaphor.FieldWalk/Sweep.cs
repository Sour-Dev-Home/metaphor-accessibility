using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Metaphor.FieldWalk;

/// <summary>One row's walk in a sweep (#1871): the row, its target flag, the map walked, and whether the player got
/// there, how long it took, and why not. <paramref name="Simulated"/>: time ends the row, and <see cref="TimeWalks"/>
/// simulated it (its steps, or why it stopped, in <paramref name="Reason"/>).</summary>
public sealed record RowWalk(
    int Row, int Flag, string Trigger, int? Map, bool Walked, bool Reached, long Milliseconds, int Presses, int NoMarker,
    string Reason, string Crossed = "", bool Simulated = false);

/// <summary>One dungeon stage's walk in a sweep (#2037): its flag and row, how its end is set off, the maps it starts
/// on and leads to (none without a walk), the map the player stopped on, and whether they got there, how long it took,
/// and why not.</summary>
public sealed record StageWalk(
    int Flag, int Row, string Trigger, int? From, int? To, int? StoppedOn, bool Reached, long Milliseconds, int Presses,
    string Reason, string Crossed = "")
{
    /// <summary>Whether the stage was walked.</summary>
    public bool Walked => From is not null;
}

/// <summary>One map's route coverage in a sweep (#1871): whether it loads with ground, and how many of its ways on
/// (doors, exits) a route over the ground reaches from its first arrival.</summary>
public sealed record MapCoverage(int Map, string? Field, string Status, bool Ground, int Ways, int Reached, string Reason);

/// <summary>The sweep over chapter 1's rows and every map of the world model (#1871), and its coverage table: numbers,
/// ids and the walk's own reasons, no game text.</summary>
public static partial class Sweep
{
    /// <summary>The mod's settings on a sweep's walks: the defaults, and routes over the game's own action spots (#2054),
    /// still a testing setting. A walk that used one says so in its Assumed crossings column.</summary>
    public const string Settings = """{"field":{"routeCrossings":true}}""";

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
    public static IReadOnlyList<RowWalk> Rows(RealWalks walks, Func<IWalkPlayer> player, Action<string>? progress = null, string settings = Settings)
    {
        ArgumentNullException.ThrowIfNull(walks);
        ArgumentNullException.ThrowIfNull(player);
        var results = new List<RowWalk>();
        foreach (var row in walks.Rows)
        {
            var plan = walks.Plan(row);
            var trigger = Trigger(plan);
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
            results.Add(new(
                row.Row, row.Target, trigger, plan.Goal.Map, true, summary.Reached, summary.Milliseconds,
                summary.ObjectivePresses, summary.NoMarker, summary.Reached ? "" : Reason(session, summary), Crossed(field.Game)));
            progress?.Invoke(string.Create(CultureInfo.InvariantCulture, $"row {row.Row}: {(summary.Reached ? "reached" : results[^1].Reason)}"));
        }
        return results;
    }

    /// <summary><paramref name="rows"/> with each row time ends simulated by <paramref name="time"/> (#1871): a row walked
    /// to its calendar call goes on from that walk; row 18's dungeon clear needs <paramref name="stages"/>' last stage
    /// reached (<see cref="StageWalks.LastFlag"/>, chapter 1's dungeon, whose clear script is
    /// <c>common_D4_clear_yoru</c>).</summary>
    public static IReadOnlyList<RowWalk> Simulate(
        IReadOnlyList<RowWalk> rows, RealWalks walks, TimeWalks time, IReadOnlyList<StageWalk>? stages)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(walks);
        ArgumentNullException.ThrowIfNull(time);
        var cleared = stages?.Any(stage => stage.Flag == StageWalks.LastFlag && stage.Reached) == true;
        var simulated = new List<RowWalk>();
        int? left = null;
        var before = false;
        foreach (var walk in rows.OrderBy(walk => walk.Row))
        {
            if (walks.Rows.FirstOrDefault(row => row.Row == walk.Row) is not { } row ||
                walks.CalendarCalls(row) is not { } calls || !TimeWalks.Applies(calls))
            {
                // A walked row leaves the player where it ended; the next simulated row starts there.
                left = walk.Reached ? walk.Map : null;
                before = walk.Reached;
                simulated.Add(walk);
                continue;
            }
            // A row with a calendar call must have walked to it, whatever the walk's plan said.
            (int Map, bool Reached)? called = calls.Setters.Any(setter => setter.CallsCalendar)
                ? (walk.Map ?? 0, walk.Walked && walk.Reached)
                : null;
            // A row whose start the row before's event set and called the calendar for moves on only if that row got there.
            var plan = time.Plan(
                calls, called, cleared && calls.Setters.All(setter => setter.Id.Contains("common_D4_clear", StringComparison.Ordinal)), left,
                called is null && walks.StartedByCall(calls) ? before : null);
            left = plan.Reached ? plan.EndMap : null;
            before = plan.Reached;
            simulated.Add(walk with
            {
                Reached = plan.Reached,
                Simulated = true,
                Reason = plan.Reached ? plan.Summary
                    : walk.Walked && !walk.Reached ? $"{plan.Problem}: {walk.Reason}" : plan.Problem ?? "",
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

    /// <summary>Walks every dungeon stage of <paramref name="stages"/> with the player <paramref name="player"/> makes.
    /// </summary>
    public static IReadOnlyList<StageWalk> Stages(StageWalks stages, Func<IWalkPlayer> player, Action<string>? progress = null, string settings = Settings)
    {
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(player);
        var results = new List<StageWalk>();
        foreach (var plan in stages.Plans)
        {
            if (plan is not { Goal: { } goal, Start: { } start })
            {
                results.Add(new(plan.Flag, plan.Row, plan.Trigger, null, null, null, false, 0, 0, plan.Problem ?? "no walk"));
                continue;
            }
            using var field = VirtualField.Start(stages.Fixture(plan), settings);
            var session = new WalkSession(field, StageBudgetMilliseconds);
            var walker = player();
            walker.Play(session);
            var summary = WalkSummary.Of(string.Create(CultureInfo.InvariantCulture, $"flag 0x{plan.Flag:x}"), walker.Name, session);
            results.Add(new(
                plan.Flag, plan.Row, plan.Trigger, start.Map, goal.Map, field.Game.Map.Id, summary.Reached, summary.Milliseconds,
                summary.ObjectivePresses, summary.Reached ? WalkedOn(session) : Reason(session, summary), Crossed(field.Game)));
            progress?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"flag 0x{plan.Flag:x}: {(summary.Reached ? "reached" : $"stopped on map {field.Game.Map.Id}: {results[^1].Reason}")}"));
        }
        return results;
    }

    /// <summary>Each map of the index: whether it loads with ground, and which of its ways on a route reaches from its
    /// first arrival.</summary>
    public static IReadOnlyList<MapCoverage> Maps(RealWalks walks, Action<string>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(walks);
        var results = new List<MapCoverage>();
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
            var reached = ways.Count(way => RealWalks.Reaches(map, start.X, start.Y, start.Z, way.X, way.Y, way.Z));
            results.Add(new(entry.Map, entry.Field, entry.Status, true, ways.Count, reached,
                ways.Count == 0 ? "no ways on" : reached < ways.Count ? "some ways on not reached from the first arrival" : ""));
            progress?.Invoke(string.Create(CultureInfo.InvariantCulture, $"map {entry.Map}: {reached}/{ways.Count}"));
        }
        return results;
    }

    /// <summary>The coverage table, as Markdown: the rows' walks with their success rate, then the maps' coverage, each
    /// failure with its reason. <paramref name="storyEvents"/> says the walks had #1870's story events
    /// (<c>--events</c>); <paramref name="stages"/> are the dungeon flags' walks, when walked.</summary>
    public static string Table(
        IReadOnlyList<RowWalk> rows, IReadOnlyList<MapCoverage> maps, string build, string player, bool storyEvents = false,
        IReadOnlyList<StageWalk>? stages = null, string settings = Settings)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(maps);
        var text = new StringBuilder();
        var walked = rows.Count(row => row.Walked && !row.Simulated);
        var reached = rows.Count(row => row.Reached && !row.Simulated);
        var simulated = rows.Count(row => row.Simulated);
        var simulatedReached = rows.Count(row => row.Simulated && row.Reached);
        var chapter = rows.Where(row => row.Row <= ChapterOneRows).ToList();
        text.AppendLine("# Virtual walk coverage, chapter 1").AppendLine()
            .AppendLine(CultureInfo.InvariantCulture, $"Generated by `dotnet run --project tools/Metaphor.FieldWalk -- sweep{(storyEvents ? " --events out/sf/story-events.json" : "")}` (#1871), game build {build}, player {player}, settings `{settings}`.")
            .AppendLine(storyEvents
                ? "The story events come from `tools/Metaphor.StoryFlags --events` (docs/findings/story-events-from-scripts-static.md, step 2)."
                : "Without `--events`, walks that start past a map's story volumes miss their flags.")
            .AppendLine("Numbers and ids only. Do not edit by hand; run the sweep again.").AppendLine()
            .AppendLine("Assumed crossings are the game's own action spots a walk used to get over a break in the floor (#2054), by map and spot: the fake game takes the player to the landing on their confirm, as the game's code reads (docs/findings/field-action-spots-join-areas-static.md), which nobody has yet seen it do on these maps. One named `hole` is a narrow hole in the navigation floor the walk let the player walk over (#1580, docs/findings/map-169-lift-changes-maps-static.md), which nobody has seen either. `rest menu` is the way out the rest area's menu gives by its script (docs/findings/rest-area-menu-is-a-masked-talk-choice-static.md): the walk takes it with one confirm, so it doesn't test the menu itself. `door_0001` on map 144 is the mine's boss door: its script puts the player past it (docs/findings/mine-walk-stage-by-stage-static.md), and the walk skips the fight. A prompt volume's name, such as `collision_002` on map 147, is a question the walk took as answered yes.").AppendLine()
            .AppendLine("## Rows").AppendLine()
            .AppendLine(CultureInfo.InvariantCulture, $"{reached} of {rows.Count} rows reached by a walk ({Percent(reached, rows.Count)}); {reached} of the {walked} with a field walk ({Percent(reached, walked)}). {simulatedReached} of the {simulated} that time ends are reached in simulation ({Percent(simulatedReached, simulated)}).")
            .AppendLine(CultureInfo.InvariantCulture, $"Rows 1 to {ChapterOneRows}: {chapter.Count(row => row.Reached && !row.Simulated)} reached by a walk, {chapter.Count(row => row.Reached && row.Simulated)} in simulation, {chapter.Count(row => !row.Reached)} not reached.").AppendLine()
            .AppendLine("Reached in simulation: time ends the row, and the walk moved time on from static data (#1871): the scheduler's slots (data/calendar/schedule.json), a night's rest at a bed or camp the world model places and an arrival reaches, a scripted trip over the travel map's open paths (data/travel/), as long as the schedule says (the walk takes no free trips), an activity by day, or the dungeon's clear script once its last stage is walked. Each rest, activity or calendar call moves time a slot, and the scheduler then plays on to the next slot that loads a field, setting each slot's flags (docs/findings/calendar-time-movers-static.md). That the game offers an activity where the walk takes one is unverified by ear.").AppendLine()
            .AppendLine("| Row | Flag | Trigger | Map | Result | Time (s) | O presses | No marker | Assumed crossings | Reason |")
            .AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        foreach (var row in rows)
        {
            var result = row.Simulated ? row.Reached ? "reached in simulation" : "not reached in simulation"
                : !row.Walked ? "no walk" : row.Reached ? "reached" : "failed";
            text.AppendLine(CultureInfo.InvariantCulture,
                $"| {row.Row} | 0x{row.Flag:x} | {row.Trigger} | {row.Map?.ToString(CultureInfo.InvariantCulture) ?? "-"} | {result} | {(row.Walked ? (row.Milliseconds / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) : "-")} | {row.Presses} | {row.NoMarker} | {Cell(row.Crossed)} | {Cell(row.Reason)} |");
        }
        if (stages is not null)
        {
            Stages(text, stages);
        }
        var loaded = maps.Count(map => map.Ground);
        var ways = maps.Sum(map => map.Ways);
        var waysReached = maps.Sum(map => map.Reached);
        text.AppendLine().AppendLine("## Maps").AppendLine()
            .AppendLine(CultureInfo.InvariantCulture, $"{loaded} of {maps.Count} maps load with ground; routes from each one's first arrival reach {waysReached} of its {ways} ways on ({Percent(waysReached, ways)}).").AppendLine()
            .AppendLine("| Reason | Maps |").AppendLine("| --- | --- |");
        foreach (var group in maps.Where(map => map.Reason.Length > 0).GroupBy(map => map.Reason).OrderByDescending(group => group.Count()))
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"| {Cell(group.Key)} | {group.Count()} |");
        }
        text.AppendLine().AppendLine("| Map | Field | Status | Ground | Ways on | Reached | Reason |")
            .AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
        foreach (var map in maps)
        {
            text.AppendLine(CultureInfo.InvariantCulture,
                $"| {map.Map} | {map.Field ?? "-"} | {map.Status} | {(map.Ground ? "yes" : "no")} | {map.Ways} | {map.Reached} | {Cell(map.Reason)} |");
        }
        return text.ToString();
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

    private static void Stages(StringBuilder text, IReadOnlyList<StageWalk> stages)
    {
        var walked = stages.Count(stage => stage.Walked);
        var reached = stages.Count(stage => stage.Reached);
        text.AppendLine().AppendLine("## Dungeon flags").AppendLine()
            .AppendLine("One walk per dungeon flag (#2037), from where it is set to the event that sets the next, on every map between.").AppendLine()
            .AppendLine(CultureInfo.InvariantCulture, $"{reached} of {stages.Count} flags reached ({Percent(reached, stages.Count)}); {reached} of the {walked} with a field walk ({Percent(reached, walked)}).").AppendLine()
            .AppendLine("| Flag | Row | Ends by | From map | To map | Result | Stopped on | Time (s) | O presses | Assumed crossings | Reason |")
            .AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        foreach (var stage in stages)
        {
            var result = !stage.Walked ? "no walk" : stage.Reached ? "reached" : "failed";
            text.AppendLine(CultureInfo.InvariantCulture,
                $"| 0x{stage.Flag:x} | {stage.Row} | {stage.Trigger} | {Map(stage.From)} | {Map(stage.To)} | {result} | {Map(stage.StoppedOn)} | {(stage.Walked ? (stage.Milliseconds / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) : "-")} | {stage.Presses} | {Cell(stage.Crossed)} | {Cell(stage.Reason)} |");
        }

        static string Map(int? map) => map?.ToString(CultureInfo.InvariantCulture) ?? "-";
    }

    // Why a walk failed, in the walk's own words: the player's reason or the budget, with anything the mod said in
    // quotes (which may be the game's text) left out.
    private static string Reason(WalkSession session, WalkSummary summary)
    {
        var why = session.GaveUp ?? (session.Elapsed >= session.BudgetMilliseconds ? "the time budget ran out" : summary.Why ?? "unknown");
        why = Quoted().Replace(why, "\"…\"");
        // The mod's guidance ended at a spot that isn't in the trigger: the commonest way a real row fails.
        return session.Transcript.Any(entry => entry.Kind == EntryKind.Said &&
                entry.Text.StartsWith(Features.Field.ObjectiveGuide.ArrivedText, StringComparison.Ordinal))
            ? "the mod said it was at the objective, but the row's trigger didn't fire there (" + why + ")"
            : why;
    }

    private static string Percent(int part, int whole) =>
        whole == 0 ? "-" : (100.0 * part / whole).ToString("0", CultureInfo.InvariantCulture) + "%";

    private static string Cell(string text) => text.Replace("|", "/", StringComparison.Ordinal);

    [GeneratedRegex("\"[^\"]*\"")]
    private static partial Regex Quoted();
}
