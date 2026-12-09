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
using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Hooks;

/// <summary>Builds <see cref="HookServices"/> (#85): the game reads the loader locates, the plain composition
/// (<see cref="ModComposition.Compose"/>, ADR 0026), and the copy out of what the hooks call on. Split from the record
/// so the record stays a plain description of what hooks are handed.</summary>
internal static class HookServicesBuilder
{
    /// <summary>Services for the mod in <paramref name="modFolder"/>, speaking through <paramref name="stoppable"/>
    /// as <paramref name="settings"/> say. This builds the game reads, whose globals the loader locates (#300), and
    /// hands them to the plain composition (<see cref="ModComposition.Compose"/>, ADR 0026), which builds what the
    /// features share and registers <paramref name="modules"/> in their order; this copies back out what the hooks
    /// call on.</summary>
    public static HookServices Speaking(
        IReadOnlyList<IFeatureModule> modules, StoppableAnnouncer stoppable, ICuePlayer cues, SettingsReloader settings,
        ReportLog? report, MessageLog? log, string modFolder, ModLog? modLog = null, ISettingsStore? store = null,
        IVolumeDuck? gameVolume = null, string? configFolder = null, DevMode? devMode = null)
    {
        devMode ??= DevMode.Off;
        // The game reads the features use; the loader locates what each reads (#300).
        var gameData = new GameDataRead();
        var party = new BattlePartyMemory(gameData);
        var characterTable = DataTableRead.Characters();
        var followerTable = DataTableRead.Followers();
        // The game's own glyph device names the device when it can (#778).
        var inputDevice = new InputDeviceRead();
        var actionBindings = new ActionBindingsRead();
        var voiceLanguage = new VoiceLanguageRead();
        var textLanguage = new TextLanguageRead();
        var menusOpen = new MenusOpenRead();
        var window = new DialogueWindowPointer();
        var fieldWorld = FieldGlobal.World();
        var fieldScene = FieldGlobal.SceneRoot();
        var fieldDatabase = FieldGlobal.Database();
        var fieldFollowers = FieldGlobal.FollowerLayout();
        var fieldQuestPeople = FieldGlobal.QuestNpcLayout();
        var personTable = DataTableRead.People();
        // Debug builds only: the "where am I" record lists the main-mission flags, read through the build-checked flag
        // global (#658, docs/findings/mission-box-text-source-static.md).
        var missionTable = new MissionTableRead(log is null ? null : log.FieldRead);
        // The status key acts only in a battle (#631); a Debug build logs the scene each press read.
        var battleScene = new BattleSceneRead { Log = log };
        // A Calendar day's events (#193); a Debug build logs each change in what the reads found.
        var calendarTable = new CalendarTableRead();
        var calendarGate = new CalendarGateRead();
        // The BGM object, read only by the Debug playthrough probes (#1615).
        var bgmObject = new BgmObjectRead();
        // The lip-sync controller, for the voice hold (#1091); read only while the dialogue window holds a line.
        var voiceController = new VoiceControllerRead();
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
                fieldWorld, fieldScene, fieldDatabase, fieldFollowers, fieldQuestPeople, personTable, names, menusOpen, window,
                gameData),
            MissionRows = new MissionRows(missionTable.Rows),
            GameDevice = inputDevice.Value,
            ActionBindings = actionBindings.Read,
            MessageNumber = window.ReadMessageNumber,
            VoiceLanguage = voiceLanguage.Read,
            TextLanguage = textLanguage.Read,
            Voice = () => window.Read() is > 0 ? voiceController.Read() : null,
            StoryFlag = gameData.StoryFlag,
            PickupTaken = gameData.PickupTaken,
            CalendarEventLabels = calendarEvents.Shown,
            OpenArchive = OpenArchive,
            KeyName = WindowsKeyNames.Of,
            // The mod's own rumble (#915), in every build: XInput called directly, no game code patched.
            PadMotors = new XInputMotors(),
#if DEBUG
            // The playthrough probes (#1598), Debug and opt-in only: read-only copies for the trail.
            PlaythroughProbes = PlaythroughProbeMemory.OptedIn(modFolder, devMode, gameData, bgmObject, fieldFollowers),
#endif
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
            controls, modFolder, devMode, events, stoppable, menusOpen, window, context.Find<IInputBlock>(), log);
#endif
        SynthesisHold? synthesisHold = null;
#if DEBUG
        // The Synthesis hold probe (#1547), Debug and opt-in only: its release press comes last, as the dialogue hold's.
        (controls, synthesisHold) = SynthesisHoldProbe.With(controls, modFolder, devMode, log);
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
            DevMode = devMode,
            Serials = composed.Serials,
            BattleHits = context.Find<IBattleHitObserver>() ?? new NoBattleHits(),
            BattleEnemies = enemyRecords,
            EnemyRecords = enemyRecords,
            BattleRounds = context.Find<IBattleRoundObserver>(),
            BattleTarget = context.Find<IBattleTargetObserver>() ?? new NoBattleTarget(),
            TargetMoveProbe = log is null ? null : new TargetMoveProbe(log, battleScene),
            BattleParty = party,
            BattleBanners = context.Find<BattleBanners>(),
            BattleCommandPanel = context.Find<IBattleCommandPanelObserver>(),
            BattleResults = context.Find<IBattleResultsObserver>(),
            ArchetypeLearns = context.Find<IArchetypeLearnObserver>(),
            ShopQuantity = context.Find<IShopQuantityObserver>(),
            BattleScene = battleScene,
            SynthesisHold = synthesisHold,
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
            MoviePauseCalls = context.MoviePauseCalls,
            GameCues = context.GameCues,
            ItemGetWindows = context.ItemGetWindows,
            FieldRewardGrants = context.FieldRewardGrants,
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
            TextLanguage = textLanguage,
            Tutorials = composed.Tutorials,
            FieldTables = context.Find<FieldTablesSource>() ?? new(),
            CornerAdvice = context.Find<CornerAdvice>(),
            TutorialPopups = context.Find<TutorialPopups>() ?? throw Missing(nameof(TutorialPopups)),
            StoryPopups = context.Find<StoryPopups>() ?? throw Missing(nameof(StoryPopups)),
            MenusOpen = menusOpen,
            DialogueWindow = window,
            FieldWorld = fieldWorld,
            FieldScene = fieldScene,
            FieldDatabase = fieldDatabase,
            FieldFollowers = fieldFollowers,
            FieldQuestPeople = fieldQuestPeople,
            PersonTable = personTable,
            Field = field,
            FieldPlace = context.Find<FieldPlace>(),
            FieldPause = context.Find<SettingsFieldPause>(),
            MovieCuePause = context.Find<MovieCuePause>(),
            TravelMapList = context.Find<TravelMapList>(),
            ArchetypeTreeList = context.Find<ArchetypeTreeList>(),
            MissionTable = missionTable,
            CalendarTable = calendarTable,
            CalendarGate = calendarGate,
            BgmObject = bgmObject,
            VoiceController = voiceController,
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
