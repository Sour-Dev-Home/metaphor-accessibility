using Metaphor.Composition;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Audio;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Hooks;

/// <summary>What hooks are handed through their constructor (#85, architecture rule 12): the entry point builds it once
/// speech has started and the dev log is open, and the loader passes it to each hook it creates.</summary>
/// <remarks>Not a positional record: its generated <c>Deconstruct</c> writes through <c>out</c> parameters, which
/// architecture rule 8 flags in the hook layer.</remarks>
internal sealed record HookServices
{
    /// <summary>Where the message hooks report what the game compiled and asked for (#86).</summary>
    public required MessageEvents Messages { get; init; }

    /// <summary>Where the menu cursor hook reports each input a menu's cursor handled (#94).</summary>
    public required CursorEvents Cursors { get; init; }

    /// <summary>#55's message log, for the listening hooks that remain: null in Release builds, or when the file
    /// couldn't be opened.</summary>
    public required MessageLog? Log { get; init; }

    /// <summary>The last dialogue lines (#126), for the repeat key (#58) and the backlog fallback (#114). Empty unless
    /// the dialogue feature is feeding it.</summary>
    public DialogueHistory DialogueHistory { get; init; } = new();

    /// <summary>Every feature's controls, each behind its setting's gate (#661), in the order the feature modules added
    /// them (#784): the input hooks' frame (#301) hands each read to the first, what it leaves to the next, and the
    /// dialogue window's message pointer (#232) to those that take it.</summary>
    public IReadOnlyList<IInputControls> Controls { get; init; } = [];

    /// <summary>LB and RB hold-or-tap (#811): the pad hook's frame hands it each read after the controls; none unless a
    /// feature module added a hold.</summary>
    public ShoulderTaps? ShoulderTaps { get; init; }

    /// <summary>What keeps every read from the game while the settings menu is open (#754): the input hooks' frame asks
    /// it after the controls; none unless a feature module provided one.</summary>
    public IInputBlock? InputBlock { get; init; }

    /// <summary>The menu screens (#211): the input hooks' frame (#301) hands them each read of <see cref="MenusOpen"/>
    /// (#268) before the menu controls take the read.</summary>
    public required MenuScreens MenuScreens { get; init; }

    /// <summary>Where the layout animation hook hands the animations of the layout classes features asked for (#809):
    /// none unless a feature module asked.</summary>
    public LayoutAnimations Layouts { get; init; } = new();

    /// <summary>Where the skip menu's request hook hands its requests (#809): none heard unless a feature module asked.
    /// </summary>
    public MoviePauseRequests MoviePause { get; init; } = new();

    /// <summary>The movie start hold probe's state (#1356), shared by the ready-check and play hooks, both Debug-only.
    /// </summary>
    public MovieStartHold MovieHold { get; init; } =
        new(MovieIsReadyHold.HoldMilliseconds, () => Environment.TickCount64);

    /// <summary>Where the UI-sound play hook hands the game's UI sounds (#809): none heard unless a feature asked.
    /// </summary>
    public GameCues GameCues { get; init; } = new();

    /// <summary>Where the item-get window's open hook hands its opens (#542).</summary>
    public ItemGetWindows ItemGetWindows { get; init; } = new();

    /// <summary>Reads whether the game has its menus open (#268); the loader locates what it reads (#300).</summary>
    public MenusOpenRead MenusOpen { get; init; } = new();

    /// <summary>Where the name entry hook reports each update of the box (#585): nowhere unless the menus feature is
    /// speaking it.</summary>
    public INameEntryObserver NameEntry { get; init; } = new NoNameEntry();

    /// <summary>What the input hooks' frame (#301) shows each keyboard read to, unchanged: the name entry's Enter hint
    /// (#585), or nothing.</summary>
    public IKeyWatcher? KeyWatcher { get; init; }

    /// <summary>What the input hooks' frame (#301) shows each pad read to, unchanged: the settings confirm questions
    /// (#562), or nothing.</summary>
    public IPadWatcher? PadWatcher { get; init; }

    /// <summary>What the input hooks' frame (#301) tells which device each read came from (#623), or nothing.</summary>
    public LastInputDevice? LastDevice { get; init; }

    /// <summary>Whether a name entry screen is up (#585), so the keyboard hook's dev log gives a key count, not the
    /// codes of a name being typed, and the input frame keeps those keys from the mod's bindings (#807).</summary>
    public Func<bool> NameEntryUp { get; init; } = () => false;

    /// <summary>The pad's A on name entry as one Enter (#1106, ADR 0028), shared by the pad and keyboard hooks' frames,
    /// or nothing.</summary>
    public NameEntryEnter? NameEntryEnter { get; init; }

    /// <summary>The on-screen keyboard's characters (#870, ADR 0028), which the game window's hook posts, or nothing.
    /// </summary>
    public NameEntryCharacters? NameEntryCharacters { get; init; }

    /// <summary>Reads the message the dialogue window holds (#232); the loader locates what it reads (#300).</summary>
    public DialogueWindowPointer DialogueWindow { get; init; } = new();

    /// <summary>Reads the story flags and typed names (#81, #107); the loader locates what it reads.</summary>
    public GameDataRead GameData { get; init; } = new();

    /// <summary>Reads the character name table (#81); the loader locates what it reads.</summary>
    public DataTableRead CharacterTable { get; init; } = DataTableRead.Characters();

    /// <summary>Reads the follower table (#107); the loader locates what it reads.</summary>
    public DataTableRead FollowerTable { get; init; } = DataTableRead.Followers();

    /// <summary>Every reader of a game global, which the loader hands each global it locates before any hook goes in.
    /// </summary>
    public IReadOnlyList<IReadsGlobal> Globals =>
        [MenusOpen, DialogueWindow, GameData, CharacterTable, FollowerTable, Voice, BattleScene, FieldWorld, FieldScene,
            FieldDatabase, FieldFollowers, PersonTable, MissionTable, InputDevice, ActionBindings, CalendarTable, CalendarGate];

    /// <summary>Reads the calendar data's day events (#193); the loader locates what it reads.</summary>
    public CalendarTableRead CalendarTable { get; init; } = new();

    /// <summary>Reads the main-quest calendar's gate on those events (#193); the loader locates what it reads.</summary>
    public CalendarGateRead CalendarGate { get; init; } = new();

    /// <summary>Reads whether a battle is on, for the status key (#631); the loader locates what it reads.</summary>
    public BattleSceneRead BattleScene { get; init; } = new();

    /// <summary>Reads <c>fldWorld</c> for the nearby list (#181); the loader locates it.</summary>
    public FieldGlobal FieldWorld { get; init; } = FieldGlobal.World();

    /// <summary>Reads the field's scene root for free roam (#181); the loader locates it.</summary>
    public FieldGlobal FieldScene { get; init; } = FieldGlobal.SceneRoot();

    /// <summary>Reads the field database for the map id (#181); the loader locates it.</summary>
    public FieldGlobal FieldDatabase { get; init; } = FieldGlobal.Database();

    /// <summary>Reads the follower layout for kind-5 people's names (#1404); the loader locates it.</summary>
    public FieldGlobal FieldFollowers { get; init; } = FieldGlobal.FollowerLayout();

    /// <summary>Reads the person table for people's names (#181); the loader locates it.</summary>
    public DataTableRead PersonTable { get; init; } = DataTableRead.People();

    /// <summary>The place names "where am I" says (#181): the message lookup hook feeds it.</summary>
    public FieldPlace? FieldPlace { get; init; }

    /// <summary>Reads the main mission table (#658); the loader locates what it reads.</summary>
    public MissionTableRead MissionTable { get; init; } = new();

    /// <summary>Reads the game's glyph device for the button names (#778); the loader locates what it reads.</summary>
    public InputDeviceRead InputDevice { get; init; } = new();

    /// <summary>Reads the game's live action bindings for the Debug probe (#1229); the loader locates what it reads.
    /// </summary>
    public ActionBindingsRead ActionBindings { get; init; } = new();

    /// <summary>The field reads (#181), for the map id beside each place-name lookup.</summary>
    public FieldMemory? Field { get; init; }

    /// <summary>Reads the game's voice language for the auto voiced-lines mode (#538); the loader locates what it reads
    /// (#300).</summary>
    public VoiceLanguageRead Voice { get; init; } = new();

    /// <summary>Names each cursor manager's screen class (#208): the choice cursor getter hook feeds it, and the menu
    /// cursor hook asks it for each input.</summary>
    public ScreenClassLookup ScreenClasses { get; init; } = new();

    /// <summary>The Key Configuration choice the menu cursor hook last saw, for the capture poll (#564).</summary>
    public KeyConfigChoice KeyConfigChoice { get; init; } = new();

    /// <summary>The messages the game fetches by serial (#584), from the files it compiled; empty unless the message
    /// file hook is feeding it.</summary>
    public MessageSerials Serials { get; init; } = new([]);

    /// <summary>Where the battle hit hook reports each target an action hit (#247).</summary>
    public IBattleHitObserver BattleHits { get; init; } = new NoBattleHits();

    /// <summary>Where the battle package hook reports the enemy list (#750).</summary>
    public IBattleEnemyObserver BattleEnemies { get; init; } = new NoBattleEnemies();

    /// <summary>The package hook's latest enemy records, which the name fetch hook looks for on its stack (#253).
    /// </summary>
    public LatestEnemyRecords EnemyRecords { get; init; } = new(new NoBattleEnemies());

    /// <summary>Where a target hook will report each slot the cursor focuses (#253). No hook does yet: the cursor's
    /// vtable slot never ran in play, and <see cref="TargetMoveProbe"/> looks for the real read.</summary>
    public IBattleTargetObserver BattleTarget { get; init; } = new NoBattleTarget();

    /// <summary>Debug builds only: the target-move probe the package and cue hooks share (#253); null in Release.
    /// </summary>
    public TargetMoveProbe? TargetMoveProbe { get; init; }

    /// <summary>Says the battle's situation banners (#692): the banner hooks hand it each one shown; null for none.
    /// </summary>
    public BattleBanners? BattleBanners { get; init; }

    /// <summary>Hears the command panel each frame (#252): the panel hook hands it the state and member; null for none.
    /// </summary>
    public IBattleCommandPanelObserver? BattleCommandPanel { get; init; }

    /// <summary>Hears the results screen's numbers (#1092): the results lines hook hands it each screen's; null for none.
    /// </summary>
    public IBattleResultsObserver? BattleResults { get; init; }

    /// <summary>Hears a member gain an archetype (#625): the learn hook hands it each new one; null for none.</summary>
    public IArchetypeLearnObserver? ArchetypeLearns { get; init; }

    /// <summary>Hears the shop's quantity step (#197): the step hook hands it each press's count and unit price; null
    /// for none.</summary>
    public IShopQuantityObserver? ShopQuantity { get; init; }

    /// <summary>Pauses the field while the settings menu is open (#955): the field frame hook runs it each frame; null
    /// for none.</summary>
    public SettingsFieldPause? FieldPause { get; init; }

    /// <summary>The party as the game data holds it (#247), for the battle hit hook's sides and the status key.</summary>
    public required BattlePartyMemory BattleParty { get; init; }

    /// <summary>The game's tutorial table (#118), which the entry point loads from the game's archive once the hooks
    /// are in.</summary>
    public TutorialTableSource Tutorials { get; init; } = new();

    /// <summary>The field's map and objective tables (#742, #743), which the entry point loads from the game's archive
    /// once the hooks are in.</summary>
    public FieldTablesSource FieldTables { get; init; } = new();

    /// <summary>Says the corner advice (#587): the report-open hook hands it each line's key; null for none.</summary>
    public CornerAdvice? CornerAdvice { get; init; }

    /// <summary>Speaks tutorial pop-ups as they open (#118); silent unless built by <see cref="Speaking"/>.</summary>
    public TutorialPopups TutorialPopups { get; init; } =
        new(new MessageLibrary(), new SilentAnnouncer(), new TextCleaner(TextCleanerRules.None), () => null);

    /// <summary>Where features play the mod's sound cues (#636, ADR 0019); silent unless the entry point starts one.
    /// </summary>
    public ICuePlayer Cues { get; init; } = new SilentCuePlayer();

    /// <summary>The travel map's destination panel (#545): the panel hook hands it each destination shown.</summary>
    public required TravelMapDestination TravelMap { get; init; }

    /// <summary>The field map's name strip (#586): its composer and set hooks hand it each place's name and showing.
    /// </summary>
    public required FieldMapName FieldMapName { get; init; }

    /// <summary>The save and load lists' places (#622): the row hook hands it each row record the game builds.</summary>
    public required SaveSlotRows SaveSlotRows { get; init; }

    /// <summary>The mod's folder, outside the repository, where a development run leaves files for its hooks.</summary>
    public required string ModFolder { get; init; }

    /// <summary>Services for the mod in <paramref name="modFolder"/>, speaking through <paramref name="stoppable"/>
    /// as <paramref name="settings"/> say. This builds the game reads, whose globals the loader locates (#300), and
    /// hands them to the plain composition (<see cref="ModComposition.Compose"/>, ADR 0026), which builds what the
    /// features share and registers <paramref name="modules"/> in their order; this copies back out what the hooks
    /// call on.</summary>
    public static HookServices Speaking(
        IReadOnlyList<IFeatureModule> modules, StoppableAnnouncer stoppable, ICuePlayer cues, SettingsReloader settings,
        ReportLog? report, MessageLog? log, string modFolder, ModLog? modLog = null, ISettingsStore? store = null,
        IVolumeDuck? gameVolume = null, string? configFolder = null)
    {
        // The game reads the features use; the loader locates what each reads (#300).
        var gameData = new GameDataRead();
        var party = new BattlePartyMemory(gameData);
        var characterTable = DataTableRead.Characters();
        var followerTable = DataTableRead.Followers();
        // The game's own glyph device names the device when it can (#778).
        var inputDevice = new InputDeviceRead();
        var actionBindings = new ActionBindingsRead();
        var voiceLanguage = new VoiceLanguageRead();
        var menusOpen = new MenusOpenRead();
        var window = new DialogueWindowPointer();
        var fieldWorld = FieldGlobal.World();
        var fieldScene = FieldGlobal.SceneRoot();
        var fieldDatabase = FieldGlobal.Database();
        var fieldFollowers = FieldGlobal.FollowerLayout();
        var personTable = DataTableRead.People();
        // Debug builds only: the "where am I" record lists the main-mission flags, read through the build-checked flag
        // global (#658, docs/findings/mission-box-text-source-static.md).
        var missionTable = new MissionTableRead(log is null ? null : log.FieldRead);
        // The status key acts only in a battle (#631); a Debug build logs the scene each press read.
        var battleScene = new BattleSceneRead { Log = log };
        // A Calendar day's events (#193); a Debug build logs each change in what the reads found.
        var calendarTable = new CalendarTableRead();
        var calendarGate = new CalendarGateRead();
        var calendarEvents = new CalendarEventLabels(
            calendarTable, calendarGate, gameData.StoryFlag, log is null ? null : log.MenuNote);
        // The cursors' owners, shared with the message log's rows, which find the log from its cursor (#685).
        var screenClasses = new ScreenClassLookup();
        var reads = new GameReads
        {
            Names = new GameNameMemory(gameData, characterTable, followerTable),
            BattleParty = party,
            BattleUnits = party,
            TurnIcons = new BattleTurnIconsMemory(gameData),
            Purse = new BattlePurseMemory(gameData),
            FollowerRanks = new FollowerRanksMemory(gameData),
            MessageLogRows = new MessageLogRowsMemory(screenClasses.Owners),
            PartyExp = new PartyExpMemory(gameData),
            Calendar = gameData,
            UnitArchetypes = ArchetypeReads(gameData, log),
            BattleScene = battleScene,
            Field = names => new FieldMemory(
                fieldWorld, fieldScene, fieldDatabase, fieldFollowers, personTable, names, menusOpen, window, gameData),
            MissionRows = new MissionRows(missionTable.Rows),
            GameDevice = inputDevice.Value,
            ActionBindings = actionBindings.Read,
            VoiceLanguage = voiceLanguage.Read,
            StoryFlag = gameData.StoryFlag,
            CalendarEventLabels = calendarEvents.Shown,
            OpenArchive = OpenArchive,
            KeyName = WindowsKeyNames.Of,
        };
        var composed = ModComposition.Compose(
            modules, reads, stoppable, cues, settings, report, log, modFolder, modLog, store, gameVolume, configFolder);
        var context = composed.Context;
        var events = composed.Events;
        var cursors = composed.Cursors;
        var screens = composed.Screens;
        var field = (FieldMemory)composed.Field;
        var controls = context.Controls;
#if DEBUG
        // The dialogue hold probe (#1512), Debug and opt-in only: last, so it gets what F2 and the menus hand on.
        controls = DialogueHoldProbe.With(
            controls, modFolder, events, stoppable, menusOpen, context.Find<IInputBlock>(), log);
#endif
        // What the hooks call on, as the modules provided it.
        var nameEntry = context.Find<NameEntrySpeech>();
        // The enemy list, kept for the name fetch hook's stack search (#253) on its way to the battle module.
        var enemyRecords = new LatestEnemyRecords(context.Find<IBattleEnemyObserver>() ?? new NoBattleEnemies());
        return new()
        {
            Messages = events,
            Cursors = cursors,
            ScreenClasses = screenClasses,
            Log = log,
            ModFolder = modFolder,
            Serials = composed.Serials,
            BattleHits = context.Find<IBattleHitObserver>() ?? new NoBattleHits(),
            BattleEnemies = enemyRecords,
            EnemyRecords = enemyRecords,
            BattleTarget = context.Find<IBattleTargetObserver>() ?? new NoBattleTarget(),
            TargetMoveProbe = log is null ? null : new TargetMoveProbe(log, battleScene),
            BattleParty = party,
            BattleBanners = context.Find<BattleBanners>(),
            BattleCommandPanel = context.Find<IBattleCommandPanelObserver>(),
            BattleResults = context.Find<IBattleResultsObserver>(),
            ArchetypeLearns = context.Find<IArchetypeLearnObserver>(),
            ShopQuantity = context.Find<IShopQuantityObserver>(),
            BattleScene = battleScene,
            Controls = controls,
            InputBlock = context.Find<IInputBlock>(),
            ShoulderTaps = context.ShoulderHolds.Count == 0
                ? null
                : new ShoulderTaps(
                    context.ShoulderHolds, () => Environment.TickCount64,
                    () => ShoulderTapLimits.From(context.Settings.Current), ShoulderTaps.MenuOpen(screens, cursors)),
            TravelMap = context.Find<TravelMapDestination>() ?? throw Missing(nameof(TravelMapDestination)),
            FieldMapName = context.Find<FieldMapName>() ?? throw Missing(nameof(FieldMapName)),
            SaveSlotRows = context.Find<SaveSlotRows>() ?? throw Missing(nameof(SaveSlotRows)),
            DialogueHistory = composed.History,
            MenuScreens = screens,
            Layouts = context.Layouts,
            MoviePause = context.MoviePause,
            GameCues = context.GameCues,
            ItemGetWindows = context.ItemGetWindows,
            NameEntry = (INameEntryObserver?)nameEntry ?? new NoNameEntry(),
            KeyWatcher = nameEntry,
            PadWatcher = context.Find<IPadWatcher>(),
            LastDevice = composed.LastDevice,
            NameEntryUp = nameEntry is null ? () => false : nameEntry.OnScreen,
            NameEntryEnter = context.Find<NameEntryEnter>(),
            NameEntryCharacters = context.Find<NameEntryCharacters>(),
            GameData = gameData,
            CharacterTable = characterTable,
            FollowerTable = followerTable,
            Voice = voiceLanguage,
            Tutorials = composed.Tutorials,
            FieldTables = context.Find<FieldTablesSource>() ?? new(),
            CornerAdvice = context.Find<CornerAdvice>(),
            TutorialPopups = context.Find<TutorialPopups>() ?? throw Missing(nameof(TutorialPopups)),
            MenusOpen = menusOpen,
            DialogueWindow = window,
            FieldWorld = fieldWorld,
            FieldScene = fieldScene,
            FieldDatabase = fieldDatabase,
            FieldFollowers = fieldFollowers,
            PersonTable = personTable,
            Field = field,
            FieldPlace = context.Find<FieldPlace>(),
            FieldPause = context.Find<SettingsFieldPause>(),
            MissionTable = missionTable,
            CalendarTable = calendarTable,
            CalendarGate = calendarGate,
            InputDevice = inputDevice,
            ActionBindings = actionBindings,
            Cues = cues,
        };
    }

    private static InvalidOperationException Missing(string port) => new($"no feature module provided a {port}");

    // The R3 rank's unit reads (#935); a Debug build with a message log also logs what each read (ArchetypeCapture).
    private static IUnitArchetypes ArchetypeReads(GameDataRead data, MessageLog? log)
    {
        IUnitArchetypes units = new UnitArchetypesMemory(data);
#if DEBUG
        if (log is not null)
        {
            units = new ArchetypeCapture(units, log.Capture);
        }
#endif
        return units;
    }

    // The game's archive, base.cpk beside the exe, opened read-only; a throw is logged by the navmesh source.
    private static FileStream OpenArchive() => File.OpenRead(Path.Combine(
        Path.GetDirectoryName(Environment.ProcessPath) ?? throw new FileNotFoundException("no game folder"),
        "base.cpk"));
}

/// <summary>A name entry observer that ignores every update: what the hook reports to when no feature listens.</summary>
internal sealed class NoNameEntry : INameEntryObserver
{
    public void Observe(NameEntryFrame frame)
    {
    }
}
