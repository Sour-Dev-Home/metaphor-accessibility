using Metaphor.Core;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Music;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>The navigation and guidance stages of <see cref="FieldModule.Register"/> (#2185): the objective guide, the
/// field's own controls (the nearby list, "where am I", the guidance beep, reach and strike callouts), the HUD date, and
/// the timed run's line and the corner advice. A new field control's wiring goes here.</summary>
internal static class GuidanceWiring
{
    /// <summary>The objective guide (#652, #1593) and the record of who the player has heard out (#1969).</summary>
    public static void BuildObjective(FieldWiring w)
    {
        var context = w.Context;
        // The mechanisms data (#2192), read once: the objective's lifts (#2224) and the gate waits (#2223) share it.
        w.Mechanisms = FieldMechanisms.Shipped(problem => w.Log?.FieldRead("mechanisms: " + problem));
        // "Guide me to the objective" (#652), testing, and the objective places the travel map reads (#1593).
        w.Placements = new Lazy<PeoplePlacements>(
            () => PeoplePlacements.Shipped(problem => w.Log?.FieldRead("people: " + problem)));
        w.Objective = ObjectiveWiring.Register(
            context, w.FieldTables, w.Field, w.NavLog, w.NavMeshes, w.Routes, w.Mechanisms, w.Place.NameOf, w.Placements,
            w.ScriptExits);
        // Who the player has heard out (#1969): they stop pinging, and stay in the nearby list.
        w.Talked = TalkedTo.Register(context, w.Field, () => w.FieldTables.Objectives);
    }

    /// <summary>The field's own controls, with the HUD date, the Result box and the dev-mode trail they take.</summary>
    public static void BuildControls(FieldWiring w)
    {
        var context = w.Context;
        var settings = w.Settings;
        var log = w.Log;
        var report = w.Report;
        var cleaner = context.Cleaner;
        var clock = w.Clock;
        var field = w.Field;
        var gameField = w.GameField;
        var place = w.Place;
        var nearbyNames = w.NearbyNames;
        var mission = w.Mission;
        var routes = w.Routes;
        var sonar = w.Sonar;
        var walls = w.Walls;
        var routePings = w.RoutePings;
        var objective = w.Objective;
        var placement = w.Placement;
        var samples = w.Samples;
        var listener = w.Listener;
        var edges = w.Edges;
        // Its settings, the nearby list, its categories, "where am I" and guidance, are read on each read (#661); its
        // outputs are on while any field feature is (#723), as it checks each of its own.
        // Dev mode only, which alone has the message log: the "where am I" record lists the main-mission flags (#658).
        var controlsOutput = context.Output([.. FieldModule.AllFeatures]);
        // The HUD's date panel (#192), testing: said on the first free roam after a load and on each new day or time
        // of day, and at the end of "where am I"; only when the hook layer reads the game's date. The story deadline's
        // countdown follows it (#192), testing: the game's own counter 3, else the calendar's day limits, built in,
        // read on first use; the dev log says which. The weather goes after the time of day (#192), testing: the weather
        // getter's cache while it is current; the dev log writes each raw value.
        var deadlines = new Lazy<Deadlines>(() => Deadlines.Shipped(problem => log?.FieldRead("deadlines: " + problem)));
        var hudDate = context.Find<IGameCalendar>() is { } calendar
            ? new HudDate(
                calendar, context.Library, cleaner, context.Output(FieldFeature.HudDate).Reader, new FreeRoamGate(field),
                clock, w.FieldLog,
                Deadlines.Countdown(
                    () => settings.Current.IsOn(FieldFeature.DeadlineCountdown), () => deadlines.Value,
                    context.StoryFlag, calendar.DaysLeft, w.FieldLog),
                SpokenWeather.Line(() => settings.Current.IsOn(FieldFeature.Weather), calendar.Weather, w.FieldLog))
            : null;
        w.HudDate = hudDate;
        var fieldResult = context.Find<IBattlePurse>() is { } purse
            ? new FieldResult(purse, context.Find<IPartyExp>(), context.Output(FieldFeature.FieldResult).Reader,
                () => settings.Current.IsOn(FieldFeature.FieldResult))
            {
                Grants = context.FieldRewardGrants,
                ItemsOn = () => settings.Current.IsOn(FieldFeature.FieldResultItems),
                ItemName = id => context.ItemName(id) is { } name && cleaner.Clean(name) is { Length: > 0 } clean
                    ? clean
                    : null,
            }
            : null;
        if (fieldResult is not null)
        {
            context.Provide(fieldResult);
        }
        // Dev mode only, which alone has the message log (#652): the trail of where the player goes, beside it, and
        // a waypoint candidate before each scene; its lines and F9's go to the report log and the message log.
        var trail = log is null ? null : new FieldTrail(
            gameField, objective, FieldTrail.Open(context.ModFolder, log.FieldRead),
            line =>
            {
                log.FieldRead(line);
                report?.Note(line);
            },
            clock, () => FieldTrail.Steps.From(settings.Current) * Nearby.UnitsPerStep);
        w.Trail = trail;
        // What a locked door, lift or switch waits for (#2223), testing: after the reach callout and, through the reach
        // callout's, the nearby list's stepped row.
        var gates = new GateWaits(
            w.Mechanisms, context.StoryFlag,
            () => settings.Current.IsOn(ExamineFeature.GateWaits), () => settings.Current.IsOn(FieldFeature.Compass),
            () => settings.Current.IsOn(FieldFeature.ClockHours))
        {
            // When a door the calendar shuts opens (#2208), testing: only when the hook layer reads the game's date.
            Opening = context.Find<IGameCalendar>() is { } clockDate
                ? DoorOpenTimes.Shipped(
                    clockDate.Today, context.StoryFlag, () => settings.Current.IsOn(ExamineFeature.DoorHours),
                    problem => log?.FieldRead("door hours: " + problem))
                : null,
        };
        var controls = new FieldControls(
            w.FieldKeys, feature => settings.Current.IsOn(feature), field, place,
            controlsOutput.Now, controlsOutput.Cues, clock, w.FieldLog,
            nearbyNames,
            // People (#1168) and things to examine (#1406) in it, testing: said through the reach callout's gate.
            new ReachCallouts(field, context.Output(FieldFeature.Reach).Now, clock,
                () => settings.Current.IsOn(FieldFeature.PeopleReach),
                () => settings.Current.IsOn(FieldFeature.ExamineReach), w.FieldLog)
            {
                Reached = trail is null ? null : text => trail.Mark("reach", text),
                Gates = gates,
            },
            mission, log is null ? null : context.StoryFlag, routes,
            // Stun callouts (#772), testing: said through their own setting's gate.
            new StunCallouts(
                field, context.Output(FieldFeature.StunCallouts).Now, clock),
            // The camera-tilt warning (#828), testing; the limits are read on each check.
            new TiltWarning(
                field, context.Output(FieldFeature.CameraTilt).Now, clock,
                () => TiltLimits.From(settings.Current), () => context.LastDevice.Current),
            sonar, walls, routePings, objective,
            // Field strike callouts (#696), testing: said through their own setting's gate.
            new FieldStrikes(
                field, context.Output(FieldFeature.FieldStrikes).Now, clock,
                w.FieldLog)
            {
                // The Result box after a field defeat (#696), testing: its numbers from the purse and the units' EXP,
                // its items from the reward grant hook.
                Result = fieldResult,
            },
            placement, () => Nearby.RadiusFrom(settings.Current),
            // Landmarks (#905), testing: a quiet chime from the nearest named exits, however far.
            // With the music sync (#1615), testing, on the playing music's beat.
            new Landmarks(
                field, context.Output(FieldFeature.Landmarks).Cues, clock,
                () => settings.Current.IsOn(FieldFeature.Landmarks), nearbyNames, samples, placement, listener,
                context.Find<BgmNow>() is { } bgm
                    ? new MusicSync(MusicTracks.Shipped, bgm.Read, () => settings.Current.IsOn(SoundFeature.MusicSync))
                    : null),
            // Dev mode only, which alone has the message log: F9 logs a waypoints.json entry for the objective
            // at the player's spot (#652, #1097), to the report log beside the F8 marks and to the message log, and marks
            // the trail.
            trail is null ? null : trail.Waypoint,
            hudDate,
            // The game's own free roam, before the input-lock and settings-menu gates (#1539): a held field key stays
            // from the game while the lock shuts the gate after a map loads.
            gameField.InFreeRoam,
            // The beacon's route plans run on the context's scheduler: the thread pool in the game (#1871).
            BackgroundRun.On<RoutePlan>(context.Background),
            // Shut doors on the route (#2056), testing: said through their own setting's gate.
            new DoorAhead(field, context.Output(ExamineFeature.ShutDoors).Now, clock,
                () => settings.Current.IsOn(ExamineFeature.ShutDoors), w.FieldLog, gates),
            () => context.LastDevice.Known,
            // The beacon's heartbeat on the controller (#2296), testing: behind its own switch and the rumble switch.
            new BeaconHeartbeat(context.Output(SoundFeature.BeaconRumble).Rumble));
        // Quest givers and turn-ins (#2429), testing: the nearby list's people, and the area overview's through w; the
        // quest file is read on the first use with the setting on.
        var questPeople = new Lazy<QuestPeople>(
            () => QuestPeople.Shipped(problem => log?.FieldRead("quest people: " + problem)));
        w.QuestRoles = view => (view.MapId ?? field.MapId()) is { } map && w.FieldTables.FileOf(map) is { } file
            ? questPeople.Value.On(
                MapIconPoints.FieldName(file.A, file.B), view.Units, context.QuestState, context.StoryFlag)
            : null;
        controls.QuestRoles = w.QuestRoles;
        // The travel map's quests by destination (#2242), asked for by the menus' travel map while tested.
        context.Provide<ITravelQuests>(new TravelQuests(
            () => TravelQuests.Shipped(problem => log?.FieldRead(problem)), context.QuestState, context.StoryFlag));
        w.Controls = controls;
    }

    /// <summary>The HUD date's key, the timed run's line and the corner advice, in that order (#192, #2042, #587).</summary>
    public static void AddLines(FieldWiring w)
    {
        var context = w.Context;
        var settings = w.Settings;
        var log = w.Log;
        var cleaner = context.Cleaner;
        var clock = w.Clock;
        if (w.HudDate is not null)
        {
            context.AddControls(settings.Input(FieldFeature.HudDate, w.HudDate));
            context.Screens.Observe(w.HudDate);
        }
        // The corner advice (#587), testing: the report-open hook finds it by type and hands it each open's key; a
        // line opened outside free roam is said on a later input read, so it takes the read before the field's.
        var cornerAdvice = new CornerAdvice(
            context.Library, cleaner, context.Output(FieldFeature.CornerAdvice).Reader, new FreeRoamGate(w.RunReads),
            clock, w.FieldLog)
        {
            Wanted = () => settings.Current.IsOn(FieldFeature.CornerAdvice),
            VoicedLines = () => settings.Current.VoicedLines,
            VoiceLanguage = context.VoiceLanguage,
        };
        // Before the corner advice, so the run's line comes ahead of the game's own.
        context.AddControls(settings.Input(FieldFeature.TimedRun, new TimedRunLine(
            w.TimedRun.Running, context.Output(FieldFeature.TimedRun).Reader, new FreeRoamGate(w.RunReads),
            () => context.BoundKeys.LiveSideways(context.LastDevice.Known), clock)));
        if (log is not null)
        {
            // It takes the sticks, which settings.Input's gate doesn't pass on, so it reads its setting itself.
            context.AddControls(new TimedRunLog(
                () => settings.Current.IsOn(FieldFeature.TimedRun) ? w.TimedRun.Running() : false, w.GameField,
                context.StoryFlag, log.FieldRead, clock));
        }
        context.AddControls(settings.Input(FieldFeature.CornerAdvice, cornerAdvice));
        context.Provide(cornerAdvice);
    }
}
