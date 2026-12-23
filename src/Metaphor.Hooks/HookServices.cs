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
using Metaphor.Core.Recording;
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

    /// <summary>#55's message log, for the listening hooks that remain: null without dev mode, or when the file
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
    public ILayoutAnimations Layouts { get; init; } = new LayoutAnimations();

    /// <summary>Where the skip menu's request hook hands its requests (#809): none heard unless a feature module asked.
    /// </summary>
    public IMoviePauseRequests MoviePause { get; init; } = new MoviePauseRequests();

    /// <summary>Where the movie pause hook hands the movie manager's pause calls (#1540): none heard unless a feature
    /// asked.</summary>
    public IMoviePauseCalls MoviePauseCalls { get; init; } = new MoviePauseCalls();

    /// <summary>The movie start hold probe's state (#1356), shared by the ready-check and play hooks, both dev only.
    /// </summary>
    public MovieStartHold MovieHold { get; init; } =
        new(MovieIsReadyHold.HoldMilliseconds, () => Environment.TickCount64);

    /// <summary>Where the UI-sound play hook hands the game's UI sounds (#809): none heard unless a feature asked.
    /// </summary>
    public IGameCues GameCues { get; init; } = new GameCues();

    /// <summary>Where the item-get window's open hook hands its opens (#542).</summary>
    public IItemGetWindows ItemGetWindows { get; init; } = new ItemGetWindows();

    /// <summary>Where the field reward grant hook hands each grant's items (#696).</summary>
    public IFieldRewardGrants FieldRewardGrants { get; init; } = new FieldRewardGrants();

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

    /// <summary>The first-time tips' one store (#1109), which the first-launch welcome says itself through (#2066).
    /// </summary>
    public TipStore? Tips { get; init; }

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

    /// <summary>Reads the weather getter's cache (#192); the loader locates the calendar object it lives in.</summary>
    public WeatherRead Weather { get; init; } = new();

    /// <summary>Reads the character name table (#81); the loader locates what it reads.</summary>
    public DataTableRead CharacterTable { get; init; } = DataTableRead.Characters();

    /// <summary>Reads the follower table (#107); the loader locates what it reads.</summary>
    public DataTableRead FollowerTable { get; init; } = DataTableRead.Followers();

    /// <summary>Every reader of a game global, which the loader hands each global it locates before any hook goes in.
    /// One per line, alphabetical (#1657): the order changes only the order they're logged and
    /// listed missing in.</summary>
    public IReadOnlyList<IReadsGlobal> Globals =>
    [
        ActionBindings,
        BattleScene,
        BgmObject,
        CalendarGate,
        CalendarTable,
        CharacterTable,
        DialogueWindow,
        DisplayModes,
        FieldDatabase,
        FieldFollowers,
        FieldQuestPeople,
        FieldScene,
        FieldWorld,
        FollowerTable,
        GameData,
        InputDevice,
        MenusOpen,
        MissionKind,
        MissionTable,
        PersonTable,
        TaskList,
        TextLanguage,
        VirtueTable,
        Voice,
        VoiceController,
        Weather,
    ];

    /// <summary>Reads the lip-sync controller for the voice hold (#1091); the loader locates what it reads.</summary>
    public VoiceControllerRead VoiceController { get; init; } = new();

    /// <summary>Reads the BGM object for the dev-mode playthrough probes and the music-synced cues (#1615); the loader
    /// locates what it reads.
    /// </summary>
    public BgmObjectRead BgmObject { get; init; } = new();

    /// <summary>Where the engine's task list starts, for the live inspector (#2058); the loader locates what it reads.</summary>
    public TaskListGlobal TaskList { get; init; } = new();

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

    /// <summary>Reads the quest NPC layout for kind-1 people's names (#687); the loader locates it.</summary>
    public FieldGlobal FieldQuestPeople { get; init; } = FieldGlobal.QuestNpcLayout();

    /// <summary>Reads the person table for people's names (#181); the loader locates it.</summary>
    public DataTableRead PersonTable { get; init; } = DataTableRead.People();

    /// <summary>Reads the Royal Virtues' rank thresholds (#1917); the loader locates what it reads.</summary>
    public DataTableRead VirtueTable { get; init; } = DataTableRead.VirtueTable();

    /// <summary>The place names "where am I" says (#181): the message lookup hook feeds it.</summary>
    public IFieldPlace? FieldPlace { get; init; }

    /// <summary>Reads the kind of mission shown now (#2024); the loader locates what it reads.</summary>
    public MissionKindRead MissionKind { get; init; } = new();

    /// <summary>Reads the main mission table (#658); the loader locates what it reads.</summary>
    public MissionTableRead MissionTable { get; init; } = new();

    /// <summary>Reads the game's display-mode list for the Resolution row (#2464); the loader locates what it reads.
    /// </summary>
    public DisplayModeRead DisplayModes { get; init; } = new();

    /// <summary>Reads the game's glyph device for the button names (#778); the loader locates what it reads.</summary>
    public InputDeviceRead InputDevice { get; init; } = new();

    /// <summary>Reads the game's live action bindings for the dev-mode probe (#1229); the loader locates what it reads.
    /// </summary>
    public ActionBindingsRead ActionBindings { get; init; } = new();

    /// <summary>The field reads (#181), for the map id beside each place-name lookup.</summary>
    public FieldMemory? Field { get; init; }

    /// <summary>Reads the game's voice language for the auto voiced-lines mode (#538); the loader locates what it reads
    /// (#300).</summary>
    public VoiceLanguageRead Voice { get; init; } = new();

    /// <summary>Reads the game's text language for the movie subtitles (#1178); the loader locates what it reads (#300).
    /// </summary>
    public TextLanguageRead TextLanguage { get; init; } = new();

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

    /// <summary>Where the battle package hook reports each change of the battle's round (#257, #262): Auto Battle, the
    /// retry flag and the player-turn count. None when no feature asked.</summary>
    public IBattleRoundObserver? BattleRounds { get; init; }

    /// <summary>The package hook's latest enemy records, which the name fetch hook looks for on its stack (#253).
    /// </summary>
    public LatestEnemyRecords EnemyRecords { get; init; } = new(new NoBattleEnemies());

    /// <summary>Where a target hook will report each slot the cursor focuses (#253). No hook does yet: the cursor's
    /// vtable slot never ran in play, and <see cref="TargetMoveProbe"/> looks for the real read.</summary>
    public IBattleTargetObserver BattleTarget { get; init; } = new NoBattleTarget();

    /// <summary>Dev mode only: the target-move probe the package and cue hooks share (#253); null without it.
    /// </summary>
    public TargetMoveProbe? TargetMoveProbe { get; init; }

    /// <summary>Dev mode with <c>opt-in-synthesis-hold.txt</c> only: the Synthesis hold probe (#1547), which the
    /// banner hooks and <see cref="SynthesisHoldHook"/> share; null otherwise.</summary>
    public SynthesisHold? SynthesisHold { get; init; }

    /// <summary>Says the battle's situation banners (#692): the banner hooks hand it each one shown; null for none.
    /// </summary>
    public IBattleBanners? BattleBanners { get; init; }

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

    /// <summary>Hears the cooking quantity step (#2124): the step hook hands it each press's dish, count and limit; null
    /// for none.</summary>
    public ICookingQuantityObserver? CookingQuantity { get; init; }

    /// <summary>Hears Special Experiments' how many to make (#2124): the step hook hands it each press's recipe, count and
    /// limit; null for none.</summary>
    public IExperimentCountObserver? ExperimentCount { get; init; }

    /// <summary>Pauses the field while the settings menu is open (#955): the field frame hook runs it each frame; null
    /// for none.</summary>
    public ISettingsFieldPause? FieldPause { get; init; }

    /// <summary>The dev-mode story jump's pending flag change (#1919): the field frame hook writes it; null without dev
    /// mode (ADR 0034) or when no feature asks.</summary>
    public IStoryFlagWrites? StoryFlagWrites { get; init; }

    /// <summary>The dev-mode map jump's request (#2055, ADR 0036): the field frame hook makes its one call; null without
    /// dev mode.</summary>
    public IMapJumps? MapJumps { get; init; }

    /// <summary>Pauses a movie at its described moments (#1018): the movie playing step hook runs it each frame; null
    /// for none.</summary>
    public IMovieCuePause? MovieCuePause { get; init; }

    /// <summary>The party as the game data holds it (#247), for the battle hit hook's sides and the status key.</summary>
    public required BattlePartyMemory BattleParty { get; init; }

    /// <summary>The game's tutorial table (#118), which the entry point loads from the game's archive once the hooks
    /// are in.</summary>
    public TutorialTableSource Tutorials { get; init; } = new();

    /// <summary>The field's map and objective tables (#742, #743), which the entry point loads from the game's archive
    /// once the hooks are in.</summary>
    public FieldTablesSource FieldTables { get; init; } = new();

    /// <summary>Says the corner advice (#587): the report-open hook hands it each line's key; null for none.</summary>
    public ICornerAdvice? CornerAdvice { get; init; }

    /// <summary>Speaks tutorial pop-ups as they open (#118); silent unless built by <see cref="Speaking"/>.</summary>
    public ITutorialPopups TutorialPopups { get; init; } =
        new TutorialPopups(new MessageLibrary(), new SilentAnnouncer(), new TextCleaner(TextCleanerRules.None), () => null);

    /// <summary>Speaks a Story entry's pop-up as it opens and turns pages (#1454); silent unless built by
    /// <see cref="Speaking"/>.</summary>
    public IStoryPopups StoryPopups { get; init; } =
        new StoryPopups(new MessageLibrary(), new SilentAnnouncer(), new TextCleaner(TextCleanerRules.None), () => null);

    /// <summary>Where features play the mod's sound cues (#636, ADR 0019); silent unless the entry point starts one.
    /// </summary>
    public ICuePlayer Cues { get; init; } = new SilentCuePlayer();

    /// <summary>The travel map's destination panel (#545): the panel hook hands it each destination shown.</summary>
    public required ITravelMapDestination TravelMap { get; init; }

    /// <summary>The travel map's destination list (#1579): the pointer-step hook hands it each map frame; null for none.
    /// </summary>
    public ITravelMapList? TravelMapList { get; init; }

    /// <summary>The dev-mode travel days check (#2201): its development-only hooks log through it; null for none.
    /// </summary>
    public ITravelDaysCheck? TravelDays { get; init; }

    /// <summary>The Archetype Tree's list (#1728): the tree's frame hook hands it each frame; null for none.</summary>
    public IArchetypeTreeList? ArchetypeTreeList { get; init; }

    /// <summary>The field map's name strip (#586): its composer and set hooks hand it each place's name and showing.
    /// </summary>
    public required IFieldMapName FieldMapName { get; init; }

    /// <summary>The save and load lists' places (#622): the row hook hands it each row record the game builds.</summary>
    public required ISaveSlotRows SaveSlotRows { get; init; }

    /// <summary>The mod's folder, outside the repository, where a development run leaves files for its hooks.</summary>
    public required string ModFolder { get; init; }

    /// <summary>Dev mode as the entry point read it (ADR 0034); off unless handed on.</summary>
    public DevMode DevMode { get; init; } = DevMode.Off;

    /// <summary>Dev mode's recorder (#1872), which the input frame records each read to; none unless handed on.
    /// </summary>
    public IRecorder Recorder { get; init; } = NoRecorder.Instance;

    /// <summary>Services for the mod in <paramref name="modFolder"/>; see <see cref="HookServicesBuilder.Speaking"/>.
    /// </summary>
    public static HookServices Speaking(
        IReadOnlyList<IFeatureModule> modules, StoppableAnnouncer stoppable, ICuePlayer cues, SettingsReloader settings,
        ReportLog? report, MessageLog? log, string modFolder, ModLog? modLog = null, ISettingsStore? store = null,
        IVolumeDuck? gameVolume = null, string? configFolder = null, DevMode? devMode = null,
        IRecorder? recorder = null) => HookServicesBuilder.Speaking(
        modules, stoppable, cues, settings, report, log, modFolder, modLog, store, gameVolume, configFolder, devMode,
        recorder);
}

/// <summary>A name entry observer that ignores every update: what the hook reports to when no feature listens.</summary>
internal sealed class NoNameEntry : INameEntryObserver
{
    public void Observe(NameEntryFrame frame)
    {
    }
}
