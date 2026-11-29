using Metaphor.Core.Cues;
using Metaphor.Core.Features;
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
    public IEnumerable<Enum> Settings => Enum.GetValues<FieldFeature>().Select(feature => (Enum)feature);

    // The field's sliders, and the volumes of the two kinds of sound only the field plays.
    public IEnumerable<SliderLimit> Limits =>
    [
        TiltLimits.Down, TiltLimits.Up, TiltLimits.Margin, WallLimits.Range, WallLimits.Loudness,
        RoutePingLimits.Loudness, CueVolumes.Sonar, Sonar.ModeLimit, NavSamples.SoundSet, CueVolumes.Guidance,
        CuePlacement.MuffleDegrees, TurnPings.Degrees, Nearby.RadiusSteps,
    ];

    public void Register(FeatureContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var settings = context.Settings;
        var log = context.Log;
        var report = context.Report;
        var cleaner = context.Cleaner;
        var field = context.Find<IFieldReads>() ?? throw new InvalidOperationException("no field reads provided");
        var missionRows = context.Find<MissionRows>() ?? throw new InvalidOperationException("no mission rows provided");
        var fieldTables = new FieldTablesSource();
        var place = new FieldPlace(cleaner, fieldTables.MapNameHash, context.Unknowns, () => fieldTables.MapsLoaded);
        context.Events.ObserveFiles(place);
        var mission = new MissionLine(
            context.StoryFlag, missionRows.Read, context.Library, cleaner, context.Output(FieldFeature.WhereAmI).Reader,
            () => Environment.TickCount64,
            new FreeRoamGate(field), log is null ? null : log.FieldRead, () => fieldTables.Objectives,
            () => settings.Current.IsOn(FieldFeature.WhereAmI));
        var nearbyNames = NamesTable.Load(
            Path.Combine(context.ModFolder, "data", "names"), problem => log?.FieldRead("names table: " + problem));
        var navLog = log is null ? (Action<string>)(_ => { }) : log.FieldRead;
        var navMeshes = new NavMeshSource(context.OpenArchive, navLog);
        var navFiles = NavMapFiles.FromArchive(context.OpenArchive, navLog);
        var routes = new NavRoutePlanner(navFiles, navMeshes.Load);
        FieldControls? controls = null;
        var floor = new NavFloor(() => Environment.TickCount64, () => controls?.Guiding == true);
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
            });
        var placement = new CuePlacement(
            () => settings.Current.IsOn(FieldFeature.BehindMuffle),
            () => CuePlacement.MuffleDegrees.From(settings.Current),
            () => settings.Current.IsOn(FieldFeature.HeightPan),
            () => settings.Current.IsOn(FieldFeature.NearFieldPan),
            () => settings.Current.IsOn(FieldFeature.SharpCentrePan),
            () => settings.Current.IsOn(FieldFeature.HeadShadow));
        Func<int?> turnDegrees = () =>
            settings.Current.IsOn(FieldFeature.TurnPings) ? TurnPings.Degrees.From(settings.Current) : null;
        var edges = new MapEdges(navFiles, navMeshes.Load);
        var walls = new WallTones(
            field, context.Output(FieldFeature.WallTones).Cues, context.Output(FieldFeature.WallTones).Now,
            () => Environment.TickCount64, () => settings.Current.IsOn(FieldFeature.WallTones),
            () => WallLimits.From(settings.Current), edges.For, floor, log is null ? null : log.FieldRead, samples,
            placement);
        var routePings = new RoutePings(
            field, context.Output(FieldFeature.RoutePings).Cues, () => Environment.TickCount64,
            () => settings.Current.IsOn(FieldFeature.RoutePings),
            () => RoutePingLimits.From(settings.Current), routes, floor: floor,
            log: log is null ? null : log.FieldRead, samples: samples, placement: placement, turnDegrees: turnDegrees);
        var objectiveData = ObjectiveData.Load(
            Path.Combine(context.ModFolder, "data", "objectives"), problem => log?.FieldRead("objectives: " + problem));
        var objective = new ObjectiveGuide(
            context.StoryFlag, () => fieldTables.Objectives, fieldTables.FileOf,
            MapIconPointSource.FromArchive(context.OpenArchive, navLog),
            new OverriddenMapToWorld(objectiveData.Conversions, MiniMapFrameSource.FromArchive(context.OpenArchive, navLog)),
            objectiveData.Waypoints, navMeshes.Get);
        SonarControls? sonarControls = null;
        Func<SonarMode> sonarMode = () => (SonarMode)Sonar.ModeLimit.From(settings.Current);
        var sonar = new Sonar(
            field, context.Output(FieldFeature.Sonar).Cues, () => Environment.TickCount64,
            () => settings.Current.IsOn(FieldFeature.Sonar),
            log is null ? null : log.FieldRead, nearbyNames, floor, samples, placement,
            sonarMode, () => sonarControls?.ChordHeld == true, () => Nearby.RadiusFrom(settings.Current));
        var fieldKeys = settings.Live(FieldBindings.From);
        var sonarKeys = settings.Live(SonarBindings.From);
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
        var blockedBump = new BlockedBump(
            field, context.Output(FieldFeature.BlockedBump).Cues, () => Environment.TickCount64,
            () => settings.Current.IsOn(FieldFeature.BlockedBump), samples, log is null ? null : log.FieldRead);
        var controlsOutput = context.Output([.. Enum.GetValues<FieldFeature>().Select(feature => (Enum)feature)]);
        controls = new FieldControls(
            fieldKeys, feature => settings.Current.IsOn(feature), field, place,
            controlsOutput.Now, controlsOutput.Cues, () => Environment.TickCount64, log is null ? null : log.FieldRead,
            nearbyNames,
            new ReachCallouts(field, context.Output(FieldFeature.Reach).Now, () => Environment.TickCount64),
            mission, log is null ? null : context.StoryFlag, routes,
            new StunCallouts(
                field, context.Output(FieldFeature.StunCallouts).Now, () => Environment.TickCount64),
            new TiltWarning(
                field, context.Output(FieldFeature.CameraTilt).Now, () => Environment.TickCount64,
                () => TiltLimits.From(settings.Current), () => context.LastDevice.Current),
            sonar, walls, routePings, objective,
            new FieldStrikes(
                field, context.Output(FieldFeature.FieldStrikes).Now, () => Environment.TickCount64,
                log is null ? null : log.FieldRead),
            placement, () => Nearby.RadiusFrom(settings.Current));
        var cornerAdvice = new CornerAdvice(
            context.Library, cleaner, context.Output(FieldFeature.CornerAdvice).Reader, new FreeRoamGate(field),
            () => Environment.TickCount64, log is null ? null : log.FieldRead)
        {
            Wanted = () => settings.Current.IsOn(FieldFeature.CornerAdvice),
        };
        context.AddControls(settings.Input(FieldFeature.CornerAdvice, cornerAdvice));
        context.Provide(cornerAdvice);
        var bookmarks = MapBookmarks.Load(context.ConfigFolder, problem => log?.FieldRead(problem));
        var mapCursor = new MapCursor(
            field, context.Output(FieldFeature.MapCursor).Now,
            () => settings.Current.IsOn(FieldFeature.MapCursor), settings.Live(CursorBindings.From),
            fieldKeys, bookmarks,
            map => edges.For(map) is { IsCompletedSuccessfully: true } loaded ? loaded.Result : null,
            objective.Marks, controls.GuideTo, nearbyNames);
        context.AddControls(mapCursor);
        context.AddControls(sonarControls);
        context.AddControls(blockedBump);
        context.AddControls(controls);
        var stickKeys = settings.Live(StickBindings.From);
        context.AddControls(new StickScan(
            field, context.Output(FieldFeature.StickScan).Now, feature => settings.Current.IsOn(feature),
            () => stickKeys().ScanKey, () => Nearby.RadiusFrom(settings.Current), nearbyNames));
        var guide = controls;
        context.AddControls(new AutoWalk(
            field, () => guide.GuideBearing, context.Output(FieldFeature.AutoWalk).Now,
            () => settings.Current.IsOn(FieldFeature.AutoWalk),
            () => new WalkBindings(stickKeys().WalkKey, fieldKeys().HoldButtons, stickKeys().WalkButton)));
        context.AddControls(new EnemyAwareness(
            field, context.Output(FieldFeature.EnemyAwareness).Cues, context.Output(FieldFeature.EnemyAwareness).Now,
            () => Environment.TickCount64, () => settings.Current.IsOn(FieldFeature.EnemyAwareness),
            log is null ? null : log.FieldRead));
        context.AddKeys(FieldKeys.All);
        var shoulders = new FieldShoulderHold(
            fieldKeys, settings.Live(s => ReaderBinding.From(s).Buttons), new FreeRoamGate(field));
        context.AddShoulderHold(() => settings.Current.IsOn(FieldFeature.ShoulderHold) ? shoulders.Held() : 0);
        context.Provide(place);
        context.Provide(fieldTables);
    }
}

/// <summary>Reads the main mission table's rows (#658): what the hook layer provides the field module, from the table
/// the loader locates.</summary>
public sealed class MissionRows(Func<IReadOnlyList<MainMissionRow>?> read)
{
    /// <summary>The rows, or null when the table couldn't be read.</summary>
    public IReadOnlyList<MainMissionRow>? Read() => read();
}
