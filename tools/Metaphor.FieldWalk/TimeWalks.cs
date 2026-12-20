using System.Globalization;
using System.Text.RegularExpressions;

namespace Metaphor.FieldWalk;

/// <summary>How time moves on in a simulated row (#1871). Every action the player takes calls <c>SeqCallCalendar()</c>
/// once; the scheduler then plays slot after slot until one loads a field (<see cref="ScheduleSlot.Stops"/>,
/// docs/findings/calendar-time-movers-static.md).</summary>
public enum TimeAction
{
    /// <summary>The row's field event that calls the calendar, walked by the follow-the-mod player, or the event that
    /// started the row and called it (rows 10 and 21).</summary>
    CalendarCall,

    /// <summary>By day, something that calls the calendar once: an activity, a bed's "take a break", or leaving a
    /// dungeon (<c>DNG_G_Return</c>).</summary>
    PassTime,

    /// <summary>A night's rest at a bed or camp the world model places, from <c>yoru</c>.</summary>
    Rest,

    /// <summary>A scripted trip on the travel map, from <c>startSpecialTravel</c> to <c>endSpecialTravel</c>.</summary>
    Travel,

    /// <summary>The dungeon's clear script, once its last stage is walked.</summary>
    DungeonClear,

    /// <summary>No player action: the row starts in a slot that loads no field, so the scheduler plays on.</summary>
    PlaysOn,
}

/// <summary>One step of a simulated row: what moves time on, the slot it ends at, and what it used.</summary>
public sealed record TimeStep(TimeAction Action, GameTime? To, string Note);

/// <summary>A row simulated through time (#1871): its steps, whether its end flag was set, and why not;
/// <paramref name="EndMap"/> is the map it leaves the player on, for the next row.</summary>
public sealed record TimePlan(StoryRow Row, IReadOnlyList<TimeStep> Steps, bool Reached, string? Problem, int? EndMap = null)
{
    /// <summary>The steps in short, for the table: each kind once, in the order first taken, with its count.</summary>
    public string Summary => string.Join(", ", Steps
        .Select(step => step.Action switch
        {
            TimeAction.Rest => $"rest at {step.Note}",
            TimeAction.Travel => $"travel {step.Note}",
            TimeAction.PassTime => "pass time",
            TimeAction.CalendarCall => step.Note.StartsWith("the ", StringComparison.Ordinal) ? step.Note : $"walk to {step.Note}",
            TimeAction.PlaysOn => "the scheduler plays on",
            _ => step.Note,
        })
        .GroupBy(text => text)
        .Select(run => run.Count() == 1 ? run.Key : string.Create(CultureInfo.InvariantCulture, $"{run.Key} ×{run.Count()}")));
}

/// <summary>A bed or camp the player can rest at: a prompt volume whose function sleeps or camps.</summary>
public sealed record RestSpot(int Map, string Field, PlacedThing Thing, string Function)
{
    /// <summary>The prompt functions that pass the night, by field, each read to call <c>SeqCallCalendar()</c> once
    /// (docs/findings/calendar-time-movers-static.md): the inns' <c>Col_Bed</c> through <c>Select_Sleep</c>, the runner's
    /// through <c>playspot_bed</c> and <c>hour_playspot</c>, the fort's <c>CampFire</c> and the mine's rest area's
    /// <c>GoingtoBed</c>. Martira's bed (<c>f_0006_005</c>'s <c>Col_Bed</c>) only shows text. The inns' last-day question
    /// is a warning whose answers both sleep once, not a count of days.</summary>
    public static readonly IReadOnlySet<string> Proven = new HashSet<string>(StringComparer.Ordinal)
    {
        "f_0011_001:Col_Bed", "f_0012_001:Col_Bed", "f_0013_001:Col_Bed", "f_0014_001:Col_Bed", "f_0015_001:Col_Bed",
        "f_0030_001:Col_Bed", "f_0150_006:CampFire", "f_0151_009:GoingtoBed",
    };

    /// <summary>Every rest spot of <paramref name="world"/> that waits for no flag.</summary>
    public static IReadOnlyList<RestSpot> Of(FieldFilesWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return [.. world.Index.Where(entry => entry.Field is not null)
            .Select(entry => (Entry: entry, Map: world.Map(entry.Map)))
            .Where(pair => pair.Map is not null)
            .SelectMany(pair => pair.Map!.Things
                .Where(thing => thing is { Kind: ThingKind.Trigger, Prompt: true, Requires: null })
                .Select(thing => (Thing: thing, Function: world.FunctionOf(pair.Map.Id, thing.Id)))
                .Where(found => found.Function is not null && Proven.Contains($"{pair.Entry.Field}:{found.Function}"))
                .Select(found => new RestSpot(pair.Map.Id, pair.Entry.Field!, found.Thing, found.Function!)))];
    }
}

/// <summary>Chapter 1's rows that time ends (#1871), simulated over static data: the scheduler's slots
/// (<c>data/calendar/schedule.json</c>), the travel map's paths (<c>data/travel/</c>), and the beds and camps the world
/// model places. From the slot the row starts in, each step moves time on the way the game offers there (a walked
/// calendar call, a night's rest, a scripted trip, an activity), applying every slot's flags it passes, until the slot
/// that sets the row's end flag plays. Each step calls the calendar once and the scheduler plays on to the next slot
/// that loads a field (docs/findings/calendar-time-movers-static.md). A row reached so is "reached in simulation": that
/// the game offers the activity where the walk takes one is [NEEDS VERIFICATION] by ear.</summary>
public sealed class TimeWalks
{
    // Fields of a place whose rest spot is on another field: the capital (f_0001) sleeps at its inn (f_0011_001, map 20,
    // where day_11_yoru and day_23_yoru place the player), the runner's deck (f_0031) in its cabin (f_0030_001's Col_Bed,
    // docs/findings/objective-free-days-and-night-static.md), Brilhaven (f_0003) in the Spider's Den (f_0013_001's
    // Col_Bed, whose door INN01_OCEAN03 leads to map 10, f_0003_003: data/fields/maps/f_0013_001.json). That bed sleeps
    // from 0x11ae until 0x11bd while days are left (counter 3 not 0); on the last day only with 0x1a39 on, or at calendar
    // time 5 with 0x2e01 on and 0x11b4 off (field-geometry --script-dump base.cpk collision/f_0013_001 Col_Bed, build
    // 548ddc95, docs/findings/chapter7-story-steps-static.md). Unlike the capital inn's last-day question, it reads the
    // counter itself. A rest spot models none of a bed's flags or its counter: that the last night before a deadline
    // (08-12 for row 50) passes there is [NEEDS VERIFICATION].
    // The village (f_0004) sleeps at its inn (f_0014_001's Col_Bed; map 12's door PAGAN01_INN01 leads to map 43:
    // data/fields/maps/f_0004_001.json). That bed sleeps from 0x11c2 until 0x11d3 while days are left (counter 3 not 0),
    // on the last day only with 0x1a39 on (field-geometry --script-dump base.cpk collision/f_0014_001 Col_Bed, build
    // 548ddc95). The theatre (f_0158) sleeps at the inn of f_0015_001 (map 49): its last stage's walk-in, f_0158_003's
    // e_3 (row 71), sets 0x11db and ends with Func_CallField_MapID(49, 0) (--script-dump base.cpk collision/f_0158_003
    // e_3; e_3's "to" in data/fields/maps/f_0158_003.json). That bed sleeps from 0x11d8 until 0x11ef while days are left;
    // on the last day only with 0x1a39 on and not between 0x11dd and 0x11de (--script-dump base.cpk
    // collision/f_0015_001 Col_Bed, build 548ddc95). A night on the theatre's other maps before e_3 has no rest spot;
    // the walk takes e_3 as played, which row 71's walk reaches.
    // The mountain town (f_0005) sleeps on the runner (f_0030_001's rest): row 73 ends on entering map 14 or 15 with
    // 0x11dc on (#2349), and its night, before row 74's 09-12 hiru, falls between 0x11dd and 0x11de, when the town inn's
    // bed above doesn't sleep (docs/findings/chapter8-story-steps-static.md step 13 names maps 14 to 17 and the runner).
    // That the player sleeps on the runner that night is [NEEDS VERIFICATION].
    // A field whose travel-map point is another's: the capital's inn (f_0011) is left from the capital's point
    // (f_0001_001, data/travel/grand.json point 0).
    private static readonly Dictionary<string, string> TravelsFrom = new(StringComparer.Ordinal)
    {
        ["f_0011"] = "f_0001",
    };

    private static readonly Dictionary<string, string> RestsAt = new(StringComparer.Ordinal)
    {
        ["f_0001"] = "f_0011",
        ["f_0003"] = "f_0013",
        ["f_0004"] = "f_0014",
        ["f_0005"] = "f_0030",
        ["f_0158"] = "f_0015",
        ["f_0031"] = "f_0030",
    };

    // A dungeon's clear script: common_D4_clear_yoru (row 18), D11_clear_yoru (row 89).
    private static readonly Regex ClearScript = new(@":(common_)?D[0-9]+_clear_", RegexOptions.CultureInvariant);

    private readonly GameSchedule schedule;
    private readonly IReadOnlyList<TravelPath> paths;
    private readonly IReadOnlyList<RestSpot> rests;
    private readonly IReadOnlyList<StoryRow> rows;
    private readonly Func<RestSpot, bool> reachable;
    private readonly Func<int, string?> fieldOf;
    private readonly IReadOnlyList<StoryTriggerRecord> events;

    /// <summary>A simulation over <paramref name="schedule"/>, <paramref name="paths"/> and <paramref name="rests"/>
    /// for <paramref name="rows"/>; <paramref name="reachable"/> says whether a map's arrival reaches a rest spot on foot,
    /// <paramref name="fieldOf"/> names a map's field; <paramref name="events"/>, the story events, give the other flags
    /// the events that ended the rows before set.</summary>
    public TimeWalks(
        GameSchedule schedule, IReadOnlyList<TravelPath> paths, IReadOnlyList<RestSpot> rests, IReadOnlyList<StoryRow> rows,
        Func<RestSpot, bool> reachable, Func<int, string?> fieldOf, IReadOnlyList<StoryTriggerRecord>? events = null)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(rests);
        ArgumentNullException.ThrowIfNull(rows);
        this.schedule = schedule;
        this.paths = paths;
        this.rests = rests;
        this.rows = rows;
        this.reachable = reachable;
        this.fieldOf = fieldOf;
        this.events = events ?? [];
    }

    /// <summary>Over the repository's <paramref name="dataFolder"/> and the world of <paramref name="walks"/>; a rest spot
    /// is reachable when an arrival on its map reaches it over the ground.</summary>
    public static TimeWalks Load(string dataFolder, RealWalks walks)
    {
        ArgumentNullException.ThrowIfNull(walks);
        var world = walks.World;
        return new(
            GameSchedule.Load(Path.Combine(dataFolder, "calendar", "schedule.json")),
            TravelPath.Load(Path.Combine(dataFolder, "travel")), RestSpot.Of(world), walks.Rows,
            spot => world.Map(spot.Map) is { } map && RealWalks.Approach(map, spot.Thing) is var (x, y, z) &&
                walks.StartFor(map, x, y, z) is not null,
            world.FieldOf, walks.Events);
    }

    /// <summary>Why a row the dungeon's clear script ends isn't reached when its last stage wasn't walked.</summary>
    public const string NotCleared = "the dungeon's last stage wasn't walked to its end";

    /// <summary>The slot that sets <paramref name="flag"/>, or null when none does.</summary>
    public GameTime? SetBy(int flag) => schedule.Setting(flag)?.At;

    /// <summary>The slot a field event started <paramref name="row"/> in: the latest played slot before its calendar step
    /// that places the player or sets a row's flag, as <see cref="Plan"/> starts it. Null when a slot sets its start flag
    /// or no calendar step ends it.</summary>
    public GameTime? EventSlot(StoryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return schedule.Setting(row.Starts) is null && row.Setters.FirstOrDefault(setter => setter.When is not null) is { } timed
            ? Start(row, GameTime.Of(timed))?.At
            : null;
    }

    /// <summary>Whether <paramref name="row"/> is one time ends: a calendar step ends it and no field event does, or the
    /// dungeon's clear script does (<c>common_D4_clear_yoru</c>, row 18).</summary>
    public static bool Applies(StoryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.Setters.Count > 0 && row.Setters.All(setter => setter.Walk is null || setter.CallsCalendar) &&
            (row.Setters.Any(setter => setter.When is not null) || ClearsDungeon(row));
    }

    /// <summary>The simulation of <paramref name="row"/>. <paramref name="walk"/>: when the row is walked to its calendar
    /// call (<see cref="RealWalks.CalendarCalls"/>), that walk's map and whether it got there; <paramref name="cleared"/>:
    /// whether the dungeon's last stage was walked to its end; <paramref name="from"/>: the map the row before left the
    /// player on, when the row's first slot places them nowhere; <paramref name="started"/>: when the event that set the
    /// row's start flag called the calendar (<see cref="RealWalks.StartedByCall"/>), whether the row before got to it;
    /// <paramref name="fromAt"/>: the slot the row before's event happened in, when it called no calendar. A row that
    /// starts in that slot starts where that event left the player, not where the slot placed them before it (map 184's
    /// <c>e_2</c> sends the player from the road the 07-04 <c>yoru</c> slot placed them on to the tavern, map 29,
    /// docs/findings/chapter4-story-steps-static.md).
    /// </summary>
    public TimePlan Plan(
        StoryRow row, (int Map, bool Reached)? walk = null, bool cleared = false, int? from = null, bool? started = null,
        GameTime? fromAt = null)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.Setters.FirstOrDefault(setter => setter.When is not null) is not { } timed)
        {
            // Row 18: common_D4_clear_yoru's first block sets the row's start and end flags together (story-events.json).
            return ClearsDungeon(row)
                ? cleared
                    ? new(row, [new(TimeAction.DungeonClear, null, "dungeon clear")], true, null, from)
                    : new(row, [], false, NotCleared)
                : new(row, [], false, "no calendar step or clear script ends it");
        }
        var target = GameTime.Of(timed);
        var start = Start(row, target);
        if (start is null)
        {
            return new(row, [], false, $"no played slot before {target} to start from");
        }
        // As a row's walk starts (StoryFlagGraph): every flag from the first row's to this row's own is taken as set, an
        // approximation of the story order, [NEEDS VERIFICATION] where a travel path's flags fall between.
        var first = rows.Min(any => any.Starts);
        var flags = new HashSet<int>(Enumerable.Range(first, Math.Max(0, row.Starts - first + 1)));
        flags.UnionWith(SetBefore(row));
        var now = start.At;
        var map = start.Places ?? from ?? schedule.Before(now).FirstOrDefault(slot => slot.Places is not null)?.Places;
        Apply(start, flags, ref map);
        if (fromAt == now && from is not null)
        {
            // The row before's event came after the start slot placed the player.
            map = from;
        }
        var steps = new List<TimeStep>();
        if (walk is { } walked)
        {
            if (!walked.Reached)
            {
                return new(row, steps, false, "the walk to its calendar call didn't get there");
            }
            map = walked.Map;
            now = Call(now, target, flags, ref map);
            steps.Add(new(TimeAction.CalendarCall, now, $"map {walked.Map}'s calendar call"));
        }
        else if (started is { } got)
        {
            if (!got)
            {
                return new(row, steps, false, "the row before, whose event calls the calendar, wasn't reached");
            }
            now = Call(now, target, flags, ref map);
            steps.Add(new(TimeAction.CalendarCall, now, "the calendar call of the event that started it"));
        }
        else if (now < target && schedule.At(now) is not ({ Stops: true } or { StartsTravel: true }))
        {
            now = PlayOn(now, target, flags, ref map);
            steps.Add(new(TimeAction.PlaysOn, now, ""));
        }
        while (now < target)
        {
            var slot = schedule.At(now);
            if (slot is { StartsTravel: true })
            {
                if (Travel(now, flags, ref map) is not { } trip)
                {
                    return new(row, steps, false, $"no open way on the travel map from {now} (map {map})");
                }
                now = PlayOn(trip.To!.Value, target, flags, ref map);
                steps.Add(trip with { To = now });
            }
            else if (now.Night)
            {
                if (map is not { } on || RestFor(on) is not { } spot)
                {
                    var problem = $"no bed or camp the world model places reaches the player at {now} (map {map})";
                    // Row 93: day_26_yoru fights the last battle (DNG_G_callbattle 633) and ends with
                    // Func_CallField_MapID(58, 2), the study (--script-dump base.cpk
                    // COMMON/scheduler/script/schedule_01_10.cnut day_26_yoru, build 548ddc95). Its end, 0x1208, is set
                    // by schedule_02_12's day_35_asa; the slots between hold only init_everyday, and schedule_01_11's
                    // day_05 skips 15 days (dayskip_15) and calls SetYear (data/calendar/schedule.json). What moves time
                    // on from the study, and that this is the ending's time skip, are [NEEDS VERIFICATION] (#2351).
                    return new(row, steps, false, schedule.At(target) is null
                        ? $"{problem}, and its end, {target}, is in no schedule script the walk loads"
                        : problem);
                }
                map = spot.Map;
                now = Call(now, target, flags, ref map);
                steps.Add(new(TimeAction.Rest, now, string.Create(CultureInfo.InvariantCulture, $"map {spot.Map} {spot.Thing.Id}")));
            }
            else
            {
                now = Call(now, target, flags, ref map);
                steps.Add(new(TimeAction.PassTime, now, ""));
            }
        }
        return now == target && flags.Contains(row.Target)
            ? new(row, steps, true, null, map)
            : new(row, steps, false, string.Create(CultureInfo.InvariantCulture, $"{target} doesn't set 0x{row.Target:x}"));
    }

    // The flags other than rows' that the events ending the rows before set, as a walk of them leaves them: row 81's
    // f_0001_003 Col_e11_005_001 sets 0x1b0f, which shows the travel path row 86's trip takes (story-events.json,
    // data/travel/grand.json path 0 to 21, build 548ddc95). An approximation, as the row range is: the events' own needs,
    // the clears they make and the slots' Off flags since are not read, so a flag may stand that the game has cleared.
    private IEnumerable<int> SetBefore(StoryRow row)
    {
        var rowFlags = rows.SelectMany(any => new[] { any.Starts, any.EndedBy }).ToHashSet();
        var ids = rows.Where(before => before.Row < row.Row).SelectMany(before => before.Setters)
            .Select(setter => setter.Id).ToHashSet(StringComparer.Ordinal);
        return events.Where(record => record.Id is { } id && ids.Contains(id))
            .SelectMany(record => record.Sets).Where(flag => !rowFlags.Contains(flag));
    }

    // Row 18: every setter is common_D4_clear_yoru, the dungeon's clear script, wherever it is called from. Row 89's is
    // D11_clear_yoru, with no common_ (row-setters.json); the schedule calls it on the 09-26 to 10-26 yoru slots
    // (data/calendar/schedule.json), as it calls the others.
    private static bool ClearsDungeon(StoryRow row) =>
        row.Setters.All(setter => ClearScript.IsMatch(setter.Id));


    // The slot the row starts in: the one that sets its flag; otherwise, for a row a field event starts, the latest played
    // slot before its end that places the player or sets a row's flag (the time that event happened in).
    private ScheduleSlot? Start(StoryRow row, GameTime target)
    {
        if (schedule.Setting(row.Starts) is { } setting && setting.At < target)
        {
            return setting;
        }
        var rowFlags = rows.SelectMany(any => new[] { any.Starts, any.EndedBy, any.Target }).ToHashSet();
        return schedule.Before(target).FirstOrDefault(slot => slot.Places is not null || slot.On.Any(rowFlags.Contains));
    }

    // One SeqCallCalendar(): the next slot, then on while the slot played loads no field, stopping at the row's end.
    private GameTime Call(GameTime now, GameTime target, HashSet<int> flags, ref int? map) =>
        PlayOn(Advance(now, flags, ref map), target, flags, ref map);

    // The scheduler plays the next slot as each ends, until one loads a field (0x72b630 and FldMapRequestFile,
    // docs/findings/calendar-time-movers-static.md) or the row's end plays. A slot that starts a scripted trip stops it
    // here too, for Travel: the player picks the way on the travel map while it plays.
    private GameTime PlayOn(GameTime now, GameTime target, HashSet<int> flags, ref int? map)
    {
        while (now < target && schedule.At(now) is not ({ Stops: true } or { StartsTravel: true }))
        {
            now = Advance(now, flags, ref map);
        }
        return now;
    }

    // The next slot, its flags applied.
    private GameTime Advance(GameTime now, HashSet<int> flags, ref int? map)
    {
        var next = schedule.Next(now);
        if (schedule.At(next) is { } slot)
        {
            Apply(slot, flags, ref map);
        }
        return next;
    }

    private static void Apply(ScheduleSlot slot, HashSet<int> flags, ref int? map)
    {
        flags.UnionWith(slot.On);
        flags.ExceptWith(slot.Off);
        map = slot.Places ?? map;
    }

    // A scripted trip from `now` to the slot that ends it: open paths of the travel map must lead to the place (f_AAAA)
    // of the field the schedule then places the player on (row 86's trip ends on map 2, f_0001_002, while the capital's
    // point leads to f_0001_001). The schedule sets its length: scripted trips read no day count
    // (docs/findings/travel-network-static.md#days). The walk takes no free trips, whose days are 1 plus the camps on
    // the route but its first stop and destination (leaving out the first stop is [NEEDS VERIFICATION]).
    private TimeStep? Travel(GameTime now, HashSet<int> flags, ref int? map)
    {
        var open = paths.Where(path => path.Open(flags.Contains)).ToList();
        var from = map is { } on ? Place(fieldOf(on)) : null;
        var at = now;
        while (schedule.At(at) is not { EndsTravel: true })
        {
            at = Advance(at, flags, ref map);
            if (at.Month > now.Month + 1)
            {
                return null;
            }
        }
        var arrives = schedule.From(at).FirstOrDefault(slot => slot.Places is not null)?.Places;
        if (from is null || arrives is not { } to || fieldOf(to) is not { Length: >= 6 } field ||
            Route(open, Place(field)!, from) is not { Count: > 0 } route)
        {
            return null;
        }
        map = to;
        var days = ((at.Month - now.Month) * GameTime.DaysInScript) + at.Day - now.Day;
        return new(TimeAction.Travel, at, string.Create(CultureInfo.InvariantCulture,
            $"{route[0].FromField} to {field} ({route.Count} {(route.Count == 1 ? "path" : "paths")}, {days} days by the schedule)"));
    }

    // The shortest chain of open paths from a point of the player's place (f_AAAA) to one of `place`, each turned to run
    // the way the trip goes, or null when none joins them. A path joins its two points either way: the travel map's route
    // builder (0x4f4ec0) takes a path's other end whichever of its two points the route stands on
    // (docs/findings/travel-network-static.md#days, build 548ddc95). A point leads to a place: the schedule then places
    // the player on one of its maps.
    private static List<TravelPath>? Route(IReadOnlyList<TravelPath> open, string place, string from)
    {
        var legs = open.SelectMany(path => new[]
        {
            path,
            path with { From = path.To, To = path.From, FromField = path.ToField, ToField = path.FromField, FromName = null },
        }).ToList();
        var chains = new Queue<List<TravelPath>>(legs.Where(leg => Place(leg.FromField) == from).Select(leg => new List<TravelPath> { leg }));
        var seen = new HashSet<(string, int)>();
        while (chains.TryDequeue(out var chain))
        {
            var last = chain[^1];
            if (Place(last.ToField) == place)
            {
                return chain;
            }
            if (seen.Add((last.Region, last.To)))
            {
                foreach (var next in legs.Where(leg => leg.Region == last.Region && leg.From == last.To && !chain.Any(
                    taken => taken.Region == leg.Region && (taken.From == leg.To || taken.To == leg.To))))
                {
                    chains.Enqueue([.. chain, next]);
                }
            }
        }
        return null;
    }

    // The place (f_AAAA) a field travels as: its own, or the one whose point it leaves from.
    private static string? Place(string? field) =>
        field is { Length: >= 6 } ? TravelsFrom.GetValueOrDefault(field[..6], field[..6]) : null;

    // A rest spot for a player on `map`: on its own field first, then its place's (f_AAAA), then the place it sleeps at.
    private RestSpot? RestFor(int map)
    {
        if (fieldOf(map) is not { Length: >= 6 } field)
        {
            return null;
        }
        var place = field[..6];
        var sleepsAt = RestsAt.GetValueOrDefault(place, place);
        return rests.Where(spot => spot.Field.StartsWith(place, StringComparison.Ordinal) ||
                spot.Field.StartsWith(sleepsAt, StringComparison.Ordinal))
            .OrderBy(spot => spot.Map == map ? 0 : spot.Field.StartsWith(place, StringComparison.Ordinal) ? 1 : 2)
            .FirstOrDefault(reachable);
    }
}
