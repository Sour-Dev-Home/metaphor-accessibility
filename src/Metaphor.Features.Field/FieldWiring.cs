using Metaphor.Core;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>What <see cref="FieldModule.Register"/>'s stages share (#2185): the context and what each stage builds for
/// the next, in the order the stages run. A stage reads what earlier ones set; a thing a control reaches before it is
/// made (the beacon, the map cursor, auto-walk) is a property its stage fills in later, so a lambda reads it live. The
/// stages are <see cref="SoundWiring"/>, <see cref="GuidanceWiring"/>, <see cref="WalkWiring"/> and
/// <see cref="ExploreWiring"/>; this class holds the navigation's own setup, the tables and the routes (#690).</summary>
internal sealed class FieldWiring
{
    private FieldWiring(FeatureContext context)
    {
        Context = context;
        Settings = context.Settings;
        Log = context.Log;
        Report = context.Report;
        Clock = context.Clock;
    }

    public FeatureContext Context { get; }

    public SettingsReloader Settings { get; }

    public MessageLog? Log { get; }

    public ReportLog? Report { get; }

    /// <summary>Every timed feature counts by this clock: the game's tick count, or a virtual walk's (#1871).</summary>
    public Func<long> Clock { get; }

    /// <summary>The dev log's field line, or null without the dev log.</summary>
    public Action<string>? FieldLog => Log is null ? null : Log.FieldRead;

    public FieldTablesSource FieldTables { get; private set; } = null!;

    public IFieldReads GameField { get; private set; } = null!;

    /// <summary>The field reads before the timed run's quiet gate: what the free-roam gates are built on.</summary>
    public IFieldReads RunReads { get; private set; } = null!;

    /// <summary>The field reads every feature takes, quiet through the timed run (#2042).</summary>
    public IFieldReads Field { get; private set; } = null!;

    public TimedRun TimedRun { get; private set; } = null!;

    public FieldPlace Place { get; private set; } = null!;

    public MissionLine Mission { get; private set; } = null!;

    public NamesTable NearbyNames { get; private set; } = null!;

    public Action<string> NavLog { get; private set; } = null!;

    public NavMeshSource NavMeshes { get; private set; } = null!;

    public Func<int, (int A, int B)?> NavFiles { get; private set; } = null!;

    /// <summary>The story flags the action crossings wait for (#2054), for the edge callouts (#2215).</summary>
    public CrossingFlags Crossings { get; private set; } = null!;

    public IRoutePlanner Routes { get; private set; } = null!;

    /// <summary>The spots pushed into while guided, blocked for the area visit (#2462), fed by the blocked bump.</summary>
    public StuckSpots StuckSpots { get; private set; } = null!;

    /// <summary>The blocked-bump log (#2198), made with the route planner and fed by the blocked bump.</summary>
    public BumpObstacles BumpLog { get; set; } = null!;

    /// <summary>Records the bumps that are news, in dev mode (#2198).</summary>
    public BumpRecorder BumpRecorder { get; set; } = null!;

    public NavFloor Floor { get; set; } = null!;

    public Func<SoundBank> LoadBank { get; set; } = null!;

    public NavSamples Samples { get; set; } = null!;

    public CuePlacement Placement { get; set; } = null!;

    public Func<int?> TurnDegrees { get; set; } = null!;

    public MapEdges Edges { get; set; } = null!;

    public Func<FieldPose?> Listener { get; set; } = null!;

    public WallTones Walls { get; set; } = null!;

    public RoutePings RoutePings { get; set; } = null!;

    public ObjectiveGuide Objective { get; set; } = null!;

    public TalkedTo Talked { get; set; } = null!;

    public Func<FieldBindings> FieldKeys { get; set; } = null!;

    public Func<SonarBindings> SonarKeys { get; set; } = null!;

    public Func<SonarMode> SonarMode { get; set; } = null!;

    public Sonar Sonar { get; set; } = null!;

    public SonarControls SonarControls { get; set; } = null!;

    /// <summary>The scan pulse (#2287), made with the sonar, whose voices it quiets while it pings.</summary>
    public ScanPulseControl ScanPulse { get; set; } = null!;

    /// <summary>The edges data of each map (#2215), shared by the edge callouts, the side paths and the scan pulse.
    /// </summary>
    public Func<int, Task<EdgePlaces?>> EdgePlaces { get; set; } = null!;

    public BlockedBump BlockedBump { get; set; } = null!;

    public EnemyCloseWarning? EnemyClose { get; set; }

    public HudDate? HudDate { get; set; }

    public FieldResult? FieldResult { get; set; }

    public FieldTrail? Trail { get; set; }

    /// <summary>The released fields' mechanisms (#2192), read once for the gate waits (#2223) and the objective's lifts
    /// (#2224).</summary>
    public FieldMechanisms Mechanisms { get; set; } = FieldMechanisms.Empty;

    /// <summary>The fields' script exits (#1215), read off the game's thread: the objective's ways on and
    /// <see cref="AreaExits"/> share them.</summary>
    public FieldExitSource ScriptExits { get; private set; } = null!;

    /// <summary>The areas' ways out that aren't doors (#2526), for the area overview and the side paths.</summary>
    public AreaExits AreaExits { get; private set; } = null!;

    /// <summary>Where people stand (#2191), built in and read once on first use: the objective's people, "where is"
    /// (#2246) and the area overview's shopkeepers (#2169) share it.</summary>
    public Lazy<PeoplePlacements> Placements { get; set; } = new(() => PeoplePlacements.Empty);

    /// <summary>Who gives or takes a quest in a view (#2429, <see cref="QuestPeople"/>), made by
    /// <see cref="GuidanceWiring.BuildControls"/>: the nearby list and the area overview share it.</summary>
    public Func<FieldView, Func<FieldUnit, QuestRole>?>? QuestRoles { get; set; }

    /// <summary>The field's own controls, made by <see cref="GuidanceWiring.BuildControls"/>; null until then, which the
    /// navigation floor reads as no guiding beep.</summary>
    public FieldControls? Controls { get; set; }

    public MapCursor? MapCursor { get; set; }

    public AutoWalk? AutoWalk { get; set; }

    public Func<StickBindings> StickKeys { get; set; } = null!;

    public Func<OverviewBindings> OverviewKeys { get; set; } = null!;

    public Func<CollectableBindings> CollectKeys { get; set; } = null!;

    /// <summary>The enemy weaknesses key's bindings (#2211), live.</summary>
    public Func<EnemyWeaknessBindings> WeaknessKeys { get; set; } = null!;

    /// <summary>The walk key, for the map cursor and auto-walk to share (#1028).</summary>
    public WalkBindings WalkKeys() => new(StickKeys().WalkKey, FieldKeys().HoldButtons, StickKeys().WalkButton);

    /// <summary>The first stage: the tables, the free-roam gates, the mission line, the names table and the beacon's
    /// route planner, with the controls it adds (#690, #741, #742, #1580, #2054).</summary>
    public static FieldWiring Begin(FeatureContext context)
    {
        var w = new FieldWiring(context);
        var settings = w.Settings;
        var log = w.Log;
        var cleaner = context.Cleaner;
        var clock = w.Clock;
        // The map and objective tables load from the archive later; until then a place is its lookups alone and a
        // mission its title (#742, #743).
        var fieldTables = new FieldTablesSource();
        w.FieldTables = fieldTables;
        var gameField = context.Find<IFieldReads>() ?? throw new InvalidOperationException("no field reads provided");
        w.GameField = gameField;
        // The timed run on map 146 (#2042), testing: what it asks is said as it starts, and the field's other sounds keep
        // quiet through it. The game's own corner lines still come through, over the reads the run doesn't end.
        var timedRun = new TimedRun(gameField.MapId, context.StoryFlag);
        w.TimedRun = timedRun;
        // The key list never opens in the run, where the presses it keeps could cost the try (#2074): whatever the
        // setting says, and with the flags unread too.
        context.Provide(new TimedRunNow(() => gameField.MapId() == TimedRun.Map && timedRun.Running() is not false));
        var runReads = FieldGates.Build(context, fieldTables, gameField);
        w.RunReads = runReads;
        var field = new TimedRunQuietGate(
            runReads, () => settings.Current.IsOn(FieldFeature.TimedRun) && timedRun.Running() is true);
        w.Field = field;
        var missionRows = context.Find<MissionRows>() ?? throw new InvalidOperationException("no mission rows provided");
        var place = new FieldPlace(cleaner, fieldTables.MapNameHash, context.Unknowns, () => fieldTables.MapsLoaded);
        w.Place = place;
        context.Events.ObserveFiles(place);
        // The current main mission (#658): the top story flag's row in the mission table names its title's label, whose
        // text the library holds. Spoken through the reader like the other automatic field speech.
        w.Mission = new MissionLine(
            context.StoryFlag, missionRows.Read, context.Library, cleaner, context.Output(FieldFeature.WhereAmI).Reader,
            clock,
            new FreeRoamGate(field), log is null ? null : log.FieldRead, () => fieldTables.Objectives,
            () => settings.Current.IsOn(FieldFeature.WhereAmI),
            // In a story dungeon the box's objective is the dungeon table's row (#1698).
            new DungeonObjectives(() => fieldTables.DungeonObjectives,
                () => field.MapId() is { } map && fieldTables.FileOf(map) is { } file && DungeonMissionFlags.IsStoryDungeon(file.A)));
        // The names table (#687) ships as data/names/<map>.json in the mod folder; the checks keep each file to the
        // schema, and a bad one is skipped (said in the dev log) so the rest still name things.
        w.NearbyNames = NamesTable.Load(
            Path.Combine(context.ModFolder, "data", "names"), problem => log?.FieldRead("names table: " + problem));
        // The beacon's routes (#690) run over the map's .NAV cells, read off the game's thread from the archive, opened
        // read-only for each file (NavMeshSource). The map's file is named by the archive's map table (NavMapFiles,
        // #741), read once on the first route. Chapter 1's areas join by their decoded stairs (FieldLinks, #652).
        var navLog = log is null ? (Action<string>)(_ => { }) : log.FieldRead;
        w.NavLog = navLog;
        w.ScriptExits = FieldExitSource.FromArchive(context.OpenArchive, navLog, context.Background);
        w.AreaExits = new AreaExits(
            map => fieldTables.FileOf(map) is { } file ? w.ScriptExits.For(file.A, file.B) : null,
            map => settings.Current.IsOn(ExamineFeature.DoorNames) ? place.NameOf(map) : null, context.StoryFlag);
        var navMeshes = new NavMeshSource(context.OpenArchive, navLog, background: context.Background);
        w.NavMeshes = navMeshes;
        var navFiles = NavMapFiles.FromArchive(context.OpenArchive, navLog);
        w.NavFiles = navFiles;
        // The game's own spots over a break in the floor (#2054) and its narrow holes (#1580), testing: used when
        // nothing else finds a route, and a spot that waits for a story flag only while that reads set.
        var crossings = new CrossingFlags(
            () => settings.Current.IsOn(WalkFeature.RouteCrossings), context.StoryFlag, () => FieldLinks.CrossingFlags, clock,
            () => settings.Current.IsOn(WalkFeature.RouteLadders));
        w.Crossings = crossings;
        context.AddControls(crossings);
        // Every route's cells, with the jump-off spots blocked (#2394): not a setting, since they drop the player off a ledge.
        var jumpOffs = new JumpOffGraphs(navMeshes.Load, (a, b) => FieldLinks.ForCrossings(a, b)?.JumpOffs ?? []);
        // And the spots pushed into while guided (#2462), testing: blocked for the area visit under every route below.
        StuckSpots? stuck = null;
        var floors = new SpotGraphs(jumpOffs.Load, (a, b) => stuck?.For(a, b) ?? []);
        // Gap bridges (#1580), testing: a bridge into the target's area from one only the decoded gaps reach.
        NavRoutePlanner Planner(Func<int, int, Task<WalkGraph?>?> load) => new(navFiles, load, FieldLinks.For,
            () => settings.Current.IsOn(WalkFeature.RouteGapBridges),
            (a, b) => settings.Current.IsOn(WalkFeature.RouteCrossings) ? FieldLinks.ForCrossings(a, b) : null,
            crossings.Usable,
            crossings.Ladders,
            () => settings.Current.IsOn(WalkFeature.RouteMoves));
        // Routes round the props the cells leave walkable (#2189), testing, falling back to the cells alone.
        // and round the spots blocked bumps confirmed (#2198), testing too.
        var bumpSpots = WalkWiring.BumpSpots(w);
        var props = new PropGraphs(floors.Load, PropFootprints.For, bumpSpots);
        IRoutePlanner AroundProps(Func<int, int, Task<WalkGraph?>?> aroundProps, Func<int, int, Task<WalkGraph?>?> cells) =>
            new PropRoutePlanner(Planner(aroundProps), Planner(cells), () => settings.Current.IsOn(WalkFeature.RouteAroundProps));
        // And a step back from the ledges (#2218), testing, but by the game's own drops and jumps, planned as before
        // when the margin changes the way.
        LedgeGraphs Ledges(Func<int, int, Task<WalkGraph?>?> load) =>
            new(load, FieldLedges.For, (a, b) => FieldLedges.Intended(FieldLinks.ForCrossings(a, b)));
        var ledgedProps = Ledges(props.Load);
        var ledged = Ledges(floors.Load);
        var walked = new LedgeRoutePlanner(
            AroundProps(ledgedProps.Load, ledged.Load), AroundProps(props.Load, floors.Load),
            () => settings.Current.IsOn(WalkFeature.RouteAroundLedges));
        // A target none of those reaches is aimed at from inside its prompt box (#2368): round the props and off the
        // ledges as the settings say, and over the cells alone when that reaches no cell of the box.
        Task<WalkGraph?>? Chosen(int a, int b)
        {
            var round = settings.Current.IsOn(WalkFeature.RouteAroundProps);
            return settings.Current.IsOn(WalkFeature.RouteAroundLedges)
                ? (round ? ledgedProps.Load(a, b) : ledged.Load(a, b))
                : round ? props.Load(a, b) : floors.Load(a, b);
        }
        // The beep on the farthest corner a straight walk reaches (#2457), testing, over the cells the routes use, made
        // off the game's thread.
        var straight = new StraightWalks(
            navFiles, Chosen, () => settings.Current.IsOn(WalkFeature.BeaconStraightAim),
            BackgroundRun.On<WalkGraph?>(context.Background), clock);
        stuck = new StuckSpots(
            field, () => settings.Current.IsOn(WalkFeature.RouteAroundStuck), () => w.Controls?.Beeping == true, navFiles,
            straight.Graph, spot => w.Controls?.Replan(spot), w.FieldLog);
        w.Routes = new StraightRoutePlanner(
            new StuckRoutePlanner(
                new PromptBoxRoutePlanner(walked, [Planner(Chosen), Planner(floors.Load)], PromptBoxes.ForMap), stuck),
            straight);
        w.StuckSpots = stuck;
        return w;
    }
}
