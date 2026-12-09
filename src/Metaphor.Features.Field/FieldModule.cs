using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Metaphor.Core.Music;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The field project's wiring and settings (#784, ADR 0022): the nearby list, "where am I" and the guidance
/// beep (#181, #183), reach callouts (#644), the current mission (#658), the names table (#687), the beacon's routes
/// (#690), continuous sonar and A/B sound sets (#928), blocked-bump thud (#929) and stereo placement refinements
/// (#1035). It reads the <see cref="IFieldReads"/> and <see cref="MissionRows"/> the hook layer provides, and its
/// controls take each input read last.</summary>
public sealed class FieldModule : IFeatureModule
{
    // Core's sampled-sounds switch (#636) is listed here, beside the sound set it refines; the battle reads it too.
    public IEnumerable<Enum> Settings =>
        Enum.GetValues<FieldFeature>().Select(feature => (Enum)feature)
            .Concat(Enum.GetValues<SampledSoundSetting>().Select(setting => (Enum)setting));

    // The field's sliders, and the volumes of the two kinds of sound only the field plays.
    public IEnumerable<SliderLimit> Limits =>
    [
        TiltLimits.Down, TiltLimits.Up, TiltLimits.Margin, WallLimits.Range, WallLimits.Loudness,
        RoutePingLimits.Loudness, CueVolumes.Sonar, Sonar.ModeLimit, NavSamples.SoundSet, CueVolumes.Guidance,
        CuePlacement.MuffleDegrees, TurnPings.Degrees, Nearby.RadiusSteps, SquadBattleCue.ReachSlider, SightZoneWarning.Height,
        .. SonarLimits.Sliders,
    ];

    // The walls' sound, tone or noise (#1085); the sight-zone warning's sound (#693).
    public IEnumerable<SettingChoice> Choices => [WallNoise.Choice, SightZoneSounds.Choice];

    public void Register(FeatureContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var settings = context.Settings;
        var log = context.Log;
        var report = context.Report;
        var cleaner = context.Cleaner;
        // The map and objective tables load from the archive later; until then a place is its lookups alone and a
        // mission its title (#742, #743).
        var fieldTables = new FieldTablesSource();
        var gameField = context.Find<IFieldReads>() ?? throw new InvalidOperationException("no field reads provided");
        var field = FieldGates.Build(context, fieldTables, gameField);
        var missionRows = context.Find<MissionRows>() ?? throw new InvalidOperationException("no mission rows provided");
        var place = new FieldPlace(cleaner, fieldTables.MapNameHash, context.Unknowns, () => fieldTables.MapsLoaded);
        context.Events.ObserveFiles(place);
        // The current main mission (#658): the top story flag's row in the mission table names its title's label, whose
        // text the library holds. Spoken through the reader like the other automatic field speech.
        var mission = new MissionLine(
            context.StoryFlag, missionRows.Read, context.Library, cleaner, context.Output(FieldFeature.WhereAmI).Reader,
            () => Environment.TickCount64,
            new FreeRoamGate(field), log is null ? null : log.FieldRead, () => fieldTables.Objectives,
            () => settings.Current.IsOn(FieldFeature.WhereAmI),
            // In a story dungeon the box's objective is the dungeon table's row (#1698).
            new DungeonObjectives(() => fieldTables.DungeonObjectives,
                () => field.MapId() is { } map && fieldTables.FileOf(map) is { } file && DungeonMissionFlags.IsStoryDungeon(file.A)));
        // The names table (#687) ships as data/names/<map>.json in the mod folder; the checks keep each file to the
        // schema, and a bad one is skipped (said in the dev log) so the rest still name things.
        var nearbyNames = NamesTable.Load(
            Path.Combine(context.ModFolder, "data", "names"), problem => log?.FieldRead("names table: " + problem));
        // The beacon's routes (#690) run over the map's .NAV cells, read off the game's thread from the archive, opened
        // read-only for each file (NavMeshSource). The map's file is named by the archive's map table (NavMapFiles,
        // #741), read once on the first route. Chapter 1's areas join by their decoded stairs (FieldLinks, #652).
        var navLog = log is null ? (Action<string>)(_ => { }) : log.FieldRead;
        var navMeshes = new NavMeshSource(context.OpenArchive, navLog);
        var navFiles = NavMapFiles.FromArchive(context.OpenArchive, navLog);
        // Gap bridges (#1580), testing: a bridge into the target's area from one only the decoded gaps reach.
        var routes = new NavRoutePlanner(navFiles, navMeshes.Load, FieldLinks.For,
            () => settings.Current.IsOn(FieldFeature.RouteGapBridges));
        // The navigation sounds take turns (#823): the sonar waits for the beep and a route ping, and the wall tones
        // duck under them. The controls, made below, say whether the beep guides.
        FieldControls? controls = null;
        var floor = new NavFloor(() => Environment.TickCount64, () => controls?.Guiding == true);
        // The generated navigation sounds (#841) ship as data/sounds/*.wav in the mod folder in two A/B sets (#928),
        // read at start and again on the reload key; a bad file is left out (said in the dev log) and its feature plays
        // the tone instead. Testing.
        var soundsFolder = Path.Combine(context.ModFolder, "data", "sounds");
        SoundBank LoadBank() => SoundBank.Load(soundsFolder, problem => log?.FieldRead("sounds: " + problem));
        var samples = new NavSamples(
            LoadBank(),
            () => settings.Current.IsOn(FieldFeature.SoundFiles),
            () => NavSamples.SoundSet.From(settings.Current),
            setName =>
            {
                report?.Note($"soundSet={setName}");
                log?.FieldRead($"soundSet={setName}");
            })
        {
            // Set 3's recorded sounds (ADR 0033, #636), testing; the generated ones fill every gap.
            Sampled = () => SampledSounds.On(settings.Current),
        };
        // Where the positional sounds come from (#903, #650, #1035) and the turn re-pings (#827, #831), all testing;
        // their settings and angles are read on each sound.
        var placement = new CuePlacement(
            () => settings.Current.IsOn(FieldFeature.BehindMuffle),
            () => CuePlacement.MuffleDegrees.From(settings.Current),
            () => settings.Current.IsOn(FieldFeature.HeightPan),
            () => settings.Current.IsOn(FieldFeature.NearFieldPan),
            () => settings.Current.IsOn(FieldFeature.SharpCentrePan),
            () => settings.Current.IsOn(FieldFeature.HeadShadow),
            () => settings.Current.IsOn(FieldFeature.Hrtf));
        Func<int?> turnDegrees = () =>
            settings.Current.IsOn(FieldFeature.TurnPings) ? TurnPings.Degrees.From(settings.Current) : null;
        // The wall tones (#830) and route pings (#831), testing; their limits are read on each probe and ping.
        var edges = new MapEdges(navFiles, navMeshes.Load);
        // While the map cursor is out, the sonar and the wall tones can be heard from it (#1028), made below.
        MapCursor? mapCursor = null;
        Func<FieldPose?> listener = () => mapCursor?.Listener();
        var walls = new WallTones(
            field, context.Output(FieldFeature.WallTones).Cues, context.Output(FieldFeature.WallTones).Now,
            () => Environment.TickCount64, () => settings.Current.IsOn(FieldFeature.WallTones),
            () => WallLimits.From(settings.Current), edges.For, floor, log is null ? null : log.FieldRead, samples,
            placement, listener, () => WallNoise.From(settings.Current));
        // The noise loops (#1085) are made off the game's threads, ready for when the setting picks noise.
        _ = Task.Run(WallNoise.Warm);
        var routePings = new RoutePings(
            field, context.Output(FieldFeature.RoutePings).Cues, () => Environment.TickCount64,
            () => settings.Current.IsOn(FieldFeature.RoutePings),
            () => RoutePingLimits.From(settings.Current), routes, floor: floor,
            log: log is null ? null : log.FieldRead, samples: samples, placement: placement, turnDegrees: turnDegrees);
        // "Guide me to the objective" (#652), testing: the field's icon points read from the archive per field, and the
        // minimap frames that convert them to world once, both off the game's thread. A field in
        // data/objectives/map-to-world.json overrides its frame; the hand-written waypoints and the marker gates are
        // waypoints.json (a bad file is left out, said in the dev log).
        var objectiveData = ObjectiveData.Load(
            Path.Combine(context.ModFolder, "data", "objectives"), problem => log?.FieldRead("objectives: " + problem));
        var iconPoints = MapIconPointSource.FromArchive(context.OpenArchive, navLog);
        // The look-ahead rule (#1593): the fields holding each row's targets, and data/objectives/places.json's links
        // from a field to its travel map place, for the travel map's objective key.
        var targetFields = new ObjectiveFieldIndex(iconPoints, objectiveData.Waypoints, objectiveData.MarkerGates);
        context.Provide<IObjectivePlaces>(new ObjectivePlaces(
            context.StoryFlag, () => fieldTables.Objectives, targetFields,
            TravelPlaceLinks.Load(Path.Combine(context.ModFolder, "data", "objectives"),
                problem => log?.FieldRead("objectives: " + problem)),
            () => field.MapId() is { } map && fieldTables.FileOf(map) is { } file ? MapIconPoints.FieldName(file.A, file.B) : null));
        var objective = new ObjectiveGuide(
            context.StoryFlag, () => fieldTables.Objectives, fieldTables.FileOf, iconPoints,
            new OverriddenMapToWorld(objectiveData.Conversions, MiniMapFrameSource.FromArchive(context.OpenArchive, navLog)),
            objectiveData.Waypoints, navMeshes.Get,
            // With no marker for the objective, the exit that leads on (#1215), testing.
            new ExitFallback(FieldExitSource.FromArchive(context.OpenArchive, navLog),
                () => settings.Current.IsOn(FieldFeature.ObjectiveExits)),
            objectiveData.MarkerGates, targetFields,
            // With no waypoint or marker, the next story trigger by the live flags (#652), testing: the triggers are
            // data/objectives/story-triggers.json, from tools/Metaphor.StoryFlags.
            new StoryTriggerGuess(
                StoryTriggers.Load(Path.Combine(context.ModFolder, "data", "objectives"),
                    problem => log?.FieldRead("objectives: " + problem)),
                TriggerVolumeSource.FromArchive(context.OpenArchive, navLog).For,
                () => settings.Current.IsOn(FieldFeature.ObjectiveStoryTriggers), routes),
            new ObjectiveMenuRows(objectiveData.MenuRows, () => settings.Current.IsOn(FieldFeature.ObjectiveStoryTriggers)));
        // The continuous sonar (#827, #928), testing: its mode and radius are read on each tick, and the hold chord
        // comes from its controls, made below.
        SonarControls? sonarControls = null;
        SightZoneWarning? enemyPulse = null;
        Func<SonarMode> sonarMode = () => (SonarMode)Sonar.ModeLimit.From(settings.Current);
        var sonarSpeech = context.Output(FieldFeature.Sonar).Now;
        var sonar = new Sonar(
            field, context.Output(FieldFeature.Sonar).Cues, () => Environment.TickCount64,
            () => settings.Current.IsOn(FieldFeature.Sonar),
            log is null ? null : log.FieldRead, nearbyNames, floor, samples, placement,
            sonarMode, () => sonarControls?.ChordHeld == true, () => SonarLimits.RangeFrom(settings.Current), listener,
            () => SonarLimits.From(settings.Current),
            // A first-time tip for each kind, the first time it sounds (#1099).
            SonarTips.OnSounded(context.Tips, () => settings.Current, sonarSpeech),
            // The exit that leads on takes the exit voice ahead of the nearest door (#1215), with its testing setting.
            view => objective.ExitLeadingOn(view.MapId, view.Pose),
            // An enemy the pulse is sounding gets no hiss on top (#1762, #1769).
            unit => enemyPulse?.Pulsing(unit) == true);
        NoteMarks(report, samples, sonar, log is null ? null : log.FieldRead);
        var fieldKeys = settings.Live(FieldBindings.From);
        var sonarKeys = settings.Live(SonarBindings.From);
        // The reload key re-reads the sound files off the game's input thread (SonarControls' run), then swaps them in.
        sonarControls = new SonarControls(
            sonarKeys, fieldKeys, feature => settings.Current.IsOn(feature), sonarMode, sonar,
            context.Output(FieldFeature.SoundFiles).Now, field,
            () =>
            {
                var count = samples.Reload(LoadBank);
                var setName = samples.ActiveSetName;
                report?.Note($"sounds reloaded set={setName} files={count}");
                log?.FieldRead($"sounds reloaded set={setName} files={count}");
                return setName;
            });
        // The thud and its rumble (#915, testing) each behind its own setting; the bump is watched while either is on.
        var blockedBump = new BlockedBump(
            field, context.Output(FieldFeature.BlockedBump).Cues, () => Environment.TickCount64,
            () => settings.Current.IsOn(FieldFeature.BlockedBump) || settings.Current.IsOn(FieldFeature.BumpRumble),
            samples, log is null ? null : log.FieldRead, context.Output(FieldFeature.BumpRumble).Rumble);
        // Its settings, the nearby list, its categories, "where am I" and guidance, are read on each read (#661); its
        // outputs are on while any field feature is (#723), as it checks each of its own.
        // Dev mode only, which alone has the message log: the "where am I" record lists the main-mission flags (#658).
        var controlsOutput = context.Output([.. Enum.GetValues<FieldFeature>().Select(feature => (Enum)feature)]);
        // The HUD's date panel (#192), testing: said on the first free roam after a load and on each new day or time
        // of day, and at the end of "where am I"; only when the hook layer reads the game's date.
        var hudDate = context.Find<IGameCalendar>() is { } calendar
            ? new HudDate(
                calendar, context.Library, cleaner, context.Output(FieldFeature.HudDate).Reader, new FreeRoamGate(field),
                () => Environment.TickCount64, log is null ? null : log.FieldRead)
            : null;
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
            () => Environment.TickCount64, () => FieldTrail.Steps.From(settings.Current) * Nearby.UnitsPerStep);
        controls = new FieldControls(
            fieldKeys, feature => settings.Current.IsOn(feature), field, place,
            controlsOutput.Now, controlsOutput.Cues, () => Environment.TickCount64, log is null ? null : log.FieldRead,
            nearbyNames,
            // People (#1168) and things to examine (#1406) in it, testing: said through the reach callout's gate.
            new ReachCallouts(field, context.Output(FieldFeature.Reach).Now, () => Environment.TickCount64,
                () => settings.Current.IsOn(FieldFeature.PeopleReach),
                () => settings.Current.IsOn(FieldFeature.ExamineReach), log is null ? null : log.FieldRead)
            {
                Reached = trail is null ? null : text => trail.Mark("reach", text),
            },
            mission, log is null ? null : context.StoryFlag, routes,
            // Stun callouts (#772), testing: said through their own setting's gate.
            new StunCallouts(
                field, context.Output(FieldFeature.StunCallouts).Now, () => Environment.TickCount64),
            // The camera-tilt warning (#828), testing; the limits are read on each check.
            new TiltWarning(
                field, context.Output(FieldFeature.CameraTilt).Now, () => Environment.TickCount64,
                () => TiltLimits.From(settings.Current), () => context.LastDevice.Current),
            sonar, walls, routePings, objective,
            // Field strike callouts (#696), testing: said through their own setting's gate.
            new FieldStrikes(
                field, context.Output(FieldFeature.FieldStrikes).Now, () => Environment.TickCount64,
                log is null ? null : log.FieldRead)
            {
                // The Result box after a field defeat (#696), testing: its numbers from the purse and the units' EXP,
                // its items from the reward grant hook.
                Result = fieldResult,
            },
            placement, () => Nearby.RadiusFrom(settings.Current),
            // Landmarks (#905), testing: a quiet chime from the nearest named exits, however far.
            // With the music sync (#1615), testing, on the playing music's beat.
            new Landmarks(
                field, context.Output(FieldFeature.Landmarks).Cues, () => Environment.TickCount64,
                () => settings.Current.IsOn(FieldFeature.Landmarks), nearbyNames, samples, placement, listener,
                context.Find<BgmNow>() is { } bgm
                    ? new MusicSync(MusicTracks.Shipped, bgm.Read, () => settings.Current.IsOn(FieldFeature.MusicSync))
                    : null),
            // Dev mode only, which alone has the message log: F9 logs a waypoints.json entry for the objective
            // at the player's spot (#652, #1097), to the report log beside the F8 marks and to the message log, and marks
            // the trail.
            trail is null ? null : trail.Waypoint,
            hudDate,
            // The game's own free roam, before the input-lock and settings-menu gates (#1539): a held field key stays
            // from the game while the lock shuts the gate after a map loads.
            gameField.InFreeRoam);
        if (hudDate is not null)
        {
            context.AddControls(settings.Input(FieldFeature.HudDate, hudDate));
            context.Screens.Observe(hudDate);
        }
        // The corner advice (#587), testing: the report-open hook finds it by type and hands it each open's key; a
        // line opened outside free roam is said on a later input read, so it takes the read before the field's.
        var cornerAdvice = new CornerAdvice(
            context.Library, cleaner, context.Output(FieldFeature.CornerAdvice).Reader, new FreeRoamGate(field),
            () => Environment.TickCount64, log is null ? null : log.FieldRead)
        {
            Wanted = () => settings.Current.IsOn(FieldFeature.CornerAdvice),
            VoicedLines = () => settings.Current.VoicedLines,
            VoiceLanguage = context.VoiceLanguage,
        };
        context.AddControls(settings.Input(FieldFeature.CornerAdvice, cornerAdvice));
        context.Provide(cornerAdvice);
        // The map cursor with bookmarks (#877), testing: before the field's controls, so while it is out its keys and
        // chords are its own. The bookmarks file is in the mod's config folder; the walking map loads as the wall
        // tones' does, and the icon points as the objective guidance's.
        var bookmarks = MapBookmarks.Load(context.ConfigFolder, problem => log?.FieldRead(problem));
        // Its #1028 options are each a testing setting, read on each use; the walk option hands auto-walk's key on.
        var stickKeys = settings.Live(StickBindings.From);
        WalkBindings WalkKeys() => new(stickKeys().WalkKey, fieldKeys().HoldButtons, stickKeys().WalkButton);
        // Auto-walk, made below, takes the walk key after the field's controls have polled the beacon the cursor starts.
        AutoWalk? autoWalk = null;
        mapCursor = new MapCursor(
            field, context.Output(FieldFeature.MapCursor).Now,
            () => settings.Current.IsOn(FieldFeature.MapCursor), settings.Live(CursorBindings.From),
            fieldKeys, bookmarks,
            map => edges.For(map) is { IsCompletedSuccessfully: true } loaded ? loaded.Result : null,
            objective.Marks, controls.GuideTo, nearbyNames,
            () => new CursorOptions(
                settings.Current.IsOn(FieldFeature.CursorNorthUp), settings.Current.IsOn(FieldFeature.CursorListener),
                settings.Current.IsOn(FieldFeature.CursorWalls),
                settings.Current.IsOn(FieldFeature.CursorWalk) && settings.Current.IsOn(FieldFeature.AutoWalk)),
            WalkKeys, () => autoWalk?.Walking == true);
        context.AddControls(mapCursor);
        context.AddControls(sonarControls);
        // The sonar's quick toggle (#1727), testing: it writes field.sonar to the file, as F2's Sonar row does.
        context.AddControls(new SonarToggle(
            field, context.Output(FieldFeature.SonarToggle).Now, () => settings.Current,
            new SettingsEditor(context.SettingsStore, settings).SetAll, sonarKeys, fieldKeys));
        context.AddControls(blockedBump);
        context.AddControls(controls);
        // A scene starting ends the beacon's guiding, said once free roam is back (#1581).
        context.Events.ObserveFiles(controls);
        if (trail is not null)
        {
            // The probes (#1598, #1619) before the trail, so what they raise is written on the same read.
            SessionProbes.AddTo(context, gameField, field);
            // After the field's controls, so an F9 or a callout they took this read is written on it.
            context.AddControls(new EveryKeysRead(trail.Poll));
            context.Events.ObserveFiles(trail);
            context.ItemGetWindows.Observe(trail);
            // Playthrough events from the other features (#1586), and each F8 mark by its number.
            if (PlaythroughEvents.In(context) is { } happenings)
            {
                happenings.Raised += trail.Heard;
            }
            if (report is not null)
            {
                report.Marked += number => trail.Mark("f8", number.ToString(CultureInfo.InvariantCulture));
            }
        }
        // Scan by direction (#701) and auto-walk (#184), testing: with the blocked bump (#929), the only controls that
        // take the pad's sticks. Each reads its setting on every read, as the stick reads skip settings.Input's gate.
        context.AddControls(new StickScan(
            field, context.Output(FieldFeature.StickScan).Now, feature => settings.Current.IsOn(feature),
            () => stickKeys().ScanKey, () => Nearby.RadiusFrom(settings.Current), nearbyNames,
            () => stickKeys().ScanButtons));
        // The area description key (#698): our hand-written text, built in, else the place's name.
        context.AddControls(new AreaDescriptionControl(
            field, context.Output(FieldFeature.AreaDescription).Now, feature => settings.Current.IsOn(feature),
            () => fieldKeys().AreaKey, AreaDescriptions.Shipped(problem => log?.FieldRead("area descriptions: " + problem)),
            place.Name)
        {
            Hold = () => fieldKeys().HoldButtons,
            Button = () => fieldKeys().AreaButton,
        });
        var guide = controls;
        autoWalk = new AutoWalk(
            field, () => guide.GuideBearing, context.Output(FieldFeature.AutoWalk).Now,
            () => settings.Current.IsOn(FieldFeature.AutoWalk), WalkKeys,
            () => settings.Current.IsOn(FieldFeature.KeyboardWalk) ? MoveKeys.From(settings.Current) : null,
            start: guide.WalkStart, guiding: () => guide.Guiding, avoid: guide.Replan);
        context.AddControls(autoWalk);
        // The enemy awareness cues (#649), testing: their sounds through their own keys, the far ear shaded while the
        // head shadow is on (#1035), the give-up cue from sound set 1's designed file (#1085), the line through the
        // setting's gate; each enemy's AI state changes go to the message log (dev mode only).
        context.AddControls(new EnemyAwareness(
            field, context.Output(FieldFeature.EnemyAwareness).Cues, context.Output(FieldFeature.EnemyAwareness).Now,
            () => Environment.TickCount64, () => settings.Current.IsOn(FieldFeature.EnemyAwareness),
            log is null ? null : log.FieldRead, () => settings.Current.IsOn(FieldFeature.HeadShadow), samples));
        // The strike-in-reach cue (#186), testing: its sound through its own key, sound set 1's designed file.
        context.AddControls(new StrikeReach(
            field, context.Output(FieldFeature.StrikeReach).Cues, () => Environment.TickCount64,
            () => settings.Current.IsOn(FieldFeature.StrikeReach), () => settings.Current.IsOn(FieldFeature.HeadShadow),
            samples));
        // The Squad Battle cue (#1583), testing: as the strike cue, at the reach in limits.
        context.AddControls(new SquadBattleCue(
            field, context.Output(FieldFeature.SquadBattleCue).Cues, () => Environment.TickCount64,
            () => settings.Current.IsOn(FieldFeature.SquadBattleCue),
            () => SquadBattleCue.ReachSlider.From(settings.Current), () => settings.Current.IsOn(FieldFeature.HeadShadow),
            samples));
        // The sight-zone warning (#693), testing: a held sound near an unaware enemy's sight, quiet once one notices,
        // behind a wall (the wall tones' navmesh) or on another floor.
        enemyPulse = new SightZoneWarning(
            field, context.Output(FieldFeature.SightZones).Cues, () => Environment.TickCount64,
            () => settings.Current.IsOn(FieldFeature.SightZones), () => settings.Current.IsOn(FieldFeature.HeadShadow),
            samples, () => SightZoneSounds.From(settings.Current), () => settings.Current.IsOn(FieldFeature.Hrtf),
            map => edges.For(map) is { IsCompletedSuccessfully: true } loaded ? loaded.Result : null,
            () => SightZoneWarning.Height.From(settings.Current));
        context.AddControls(enemyPulse);
        context.AddKeys(FieldKeys.All);
        // LB and RB held back in free roam until let go, so the reader's and the list's chords open no screen (#811),
        // testing.
        var shoulders = new FieldShoulderHold(
            fieldKeys, settings.Live(s => ReaderBinding.From(s).Buttons), new FreeRoamGate(field))
        {
            ScanButtons = () => stickKeys().ScanButtons,
        };
        context.AddShoulderHold(() => settings.Current.IsOn(FieldFeature.ShoulderHold) ? shoulders.Held() : 0);
        context.Provide(place);
        context.Provide(fieldTables);
    }

    /// <summary>At each F8 mark (#928's decision: "the active set logged at each F8 mark"), notes the sound set in use
    /// and the sonar's voices under the marker in <paramref name="report"/>, and in <paramref name="log"/> when given.
    /// Nothing without a report log.</summary>
    public static void NoteMarks(ReportLog? report, NavSamples samples, Sonar sonar, Action<string>? log)
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(sonar);
        if (report is null)
        {
            return;
        }
        report.Marked += number =>
        {
            var line = $"mark sonar soundSet={samples.ActiveSetName} active={sonar.ActiveSet()} number={number}";
            report.Note(line);
            log?.Invoke(line);
        };
    }
}

/// <summary>Reads the main mission table's rows (#658): what the hook layer provides the field module, from the table
/// the loader locates.</summary>
public sealed class MissionRows(Func<IReadOnlyList<MainMissionRow>?> read)
{
    /// <summary>The rows, or null when the table couldn't be read.</summary>
    public IReadOnlyList<MainMissionRow>? Read() => read();
}
