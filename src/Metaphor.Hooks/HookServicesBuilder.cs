using Metaphor.Composition;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Audio;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Recording;
using Metaphor.Core.Settings;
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
        IVolumeDuck? gameVolume = null, string? configFolder = null, DevMode? devMode = null,
        IRecorder? recorder = null)
    {
        devMode ??= DevMode.Off;
        recorder ??= NoRecorder.Instance;
        // The game reads the features use; the loader locates what each reads (#300).
        var gameData = new GameDataRead();
        var weather = new WeatherRead();
        var party = new BattlePartyMemory(gameData);
        var characterTable = DataTableRead.Characters();
        var followerTable = DataTableRead.Followers();
        // The game's own glyph device names the device when it can (#778).
        var inputDevice = new InputDeviceRead();
        var actionBindings = new ActionBindingsRead();
        // The Display page's Resolution (#2464): one entry of the game's display-mode list per read.
        var displayModes = new DisplayModeRead();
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
        // The Royal Virtues' thresholds (#1917).
        var virtueTable = DataTableRead.VirtueTable();
        // Dev mode only: the "where am I" record lists the main-mission flags, read through the build-checked flag
        // global (#658, docs/findings/mission-box-text-source-static.md).
        var missionTable = new MissionTableRead(log is null ? null : log.FieldRead);
        // Which mission kind is shown (#2024), for the battle objective; dev mode logs each change.
        var missionKind = new MissionKindRead(log is null ? null : log.FieldRead);
        // The status key acts only in a battle (#631); dev mode logs the scene each press read.
        var battleScene = new BattleSceneRead { Log = log };
        // A Calendar day's events (#193); dev mode logs each change in what the reads found.
        var calendarTable = new CalendarTableRead();
        var calendarGate = new CalendarGateRead();
        // The BGM object (#1615), read by the dev-mode playthrough probes and the music-synced cues.
        var bgmObject = new BgmObjectRead();
        // The lip-sync controller, for the voice hold (#1091), which reads it only while the dialogue window holds a line,
        // and for a scene's silent opening (#2495), which has none yet.
        var voiceController = new VoiceControllerRead();
        var calendarEvents = new CalendarEventLabels(
            calendarTable, calendarGate, gameData.StoryFlag, log is null ? null : log.MenuNote);
        // The cursors' owners, shared with the message log's rows, which find the log from its cursor (#685).
        var screenClasses = new ScreenClassLookup();
        FieldMemory? fieldMemory = null;
        var sceneClass = new FieldSceneClass(fieldScene);
        var reads = new GameReads
        {
            Names = new GameNameMemory(gameData, characterTable, followerTable),
            BattleParty = party,
            BattleUnits = party,
            TurnIcons = new BattleTurnIconsMemory(gameData),
            Purse = new BattlePurseMemory(gameData),
            FollowerRanks = new FollowerRanksMemory(gameData),
            RoyalVirtues = new RoyalVirtuesMemory(gameData, virtueTable, sceneClass),
            AreaMap = new AreaMapMemory(sceneClass),
            MessageLogRows = new MessageLogRowsMemory(screenClasses.Owners),
            PartyExp = new PartyExpMemory(gameData),
            Calendar = new CalendarRead(gameData, weather),
            UnitArchetypes = CaptureProbes.Archetypes(new UnitArchetypesMemory(gameData), devMode, log),
            BattleScene = battleScene,
            // Kept as built: the composition's may be the recorded one (#1872), and the hooks need this one.
            Field = names => fieldMemory = new FieldMemory(
                fieldWorld, fieldScene, fieldDatabase, fieldFollowers, fieldQuestPeople, personTable, names, menusOpen, window,
                gameData, devMode),
            MissionRows = new MissionRows(missionTable.Rows),
            MissionKind = missionKind.Kind,
            GameDevice = inputDevice.Value,
            ActionBindings = actionBindings.Read,
            MessageNumber = window.ReadMessageNumber,
            MessageSerial = window.ReadMessageSerial,
            VoiceLanguage = voiceLanguage.Read,
            TextLanguage = textLanguage.Read,
            Voice = () => window.Read() is > 0 ? voiceController.Read() : null,
            VoiceWithNoLine = voiceController.Read,
            StoryFlag = gameData.StoryFlag,
            TravelPosition = () => gameData.WeatherKeys() is { } keys
                ? new Core.Menus.TravelPlace(keys.Counter30, keys.Counter31)
                : null,
            PickupTaken = gameData.PickupTaken,
            QuestState = gameData.QuestState,
            DisplayMode = displayModes.Read,
            // Read only, never hooked; each call walks the sound object list afresh (BgmObjectRead).
            Bgm = bgmObject.State,
            CalendarEventLabels = calendarEvents.Shown,
            OpenArchive = OpenArchive,
            KeyName = WindowsKeyNames.Of,
            // The mod's own rumble (#915), in every build: XInput called directly, no game code patched.
            PadMotors = new XInputMotors(),
            // The playthrough probes (#1598), dev mode and opt-in only: read-only copies for the trail.
            PlaythroughProbes = PlaythroughProbeMemory.OptedIn(modFolder, devMode, gameData, bgmObject, fieldFollowers),
        };
        var composed = ModComposition.Compose(
            modules, reads, stoppable, cues, settings, report, log, modFolder, modLog, store, gameVolume, configFolder,
            recorder, devMode);
        var context = composed.Context;
        var events = composed.Events;
        var cursors = composed.Cursors;
        var screens = composed.Screens;
        var field = fieldMemory ?? throw new InvalidOperationException("the composition made no field reads");
        var controls = context.Controls;
        // The dialogue hold probe (#1512), dev mode and opt-in only: last, so it gets what F2 and the menus hand on.
        controls = DialogueHoldProbe.With(
            controls, modFolder, devMode, events, stoppable, menusOpen, window, context.Find<IInputBlock>(), log);
        // The Synthesis hold probe (#1547), dev mode and opt-in only: its release press comes last, as the dialogue
        // hold's.
        (controls, var synthesisHold) = SynthesisHoldProbe.With(controls, modFolder, devMode, log);
        // What the hooks call on, as the modules provided it; in dev mode each port records its calls (#1872).
        var ports = composed.Ports;
        var nameEntry = context.Find<NameEntrySpeech>();
        // The enemy list, kept for the name fetch hook's stack search (#253) on its way to the battle module.
        var enemyRecords = new LatestEnemyRecords(ports.BattleEnemies ?? new NoBattleEnemies());
        return new()
        {
            Messages = events,
            Cursors = cursors,
            ScreenClasses = screenClasses,
            Log = log,
            ModFolder = modFolder,
            DevMode = devMode,
            Recorder = recorder,
            Serials = composed.Serials,
            BattleHits = ports.BattleHits ?? new NoBattleHits(),
            BattleEnemies = enemyRecords,
            EnemyRecords = enemyRecords,
            BattleRounds = ports.BattleRounds,
            BattleTarget = ports.BattleTarget ?? new NoBattleTarget(),
            TargetMoveProbe = log is null ? null : new TargetMoveProbe(log, battleScene),
            BattleParty = party,
            BattleBanners = ports.BattleBanners,
            BattleCommandPanel = ports.BattleCommandPanel,
            BattleResults = ports.BattleResults,
            ArchetypeLearns = ports.ArchetypeLearns,
            ShopQuantity = ports.ShopQuantity,
            CookingQuantity = ports.CookingQuantity,
            ExperimentCount = ports.ExperimentCount,
            BattleScene = battleScene,
            SynthesisHold = synthesisHold,
            Controls = controls,
            InputBlock = context.Find<IInputBlock>(),
            ShoulderTaps = context.ShoulderHolds.Count == 0
                ? null
                : new ShoulderTaps(
                    context.ShoulderHolds, () => Environment.TickCount64,
                    () => ShoulderTapLimits.From(context.Settings.Current), ShoulderTaps.MenuOpen(screens, cursors),
                    context.MenuShoulderHolds),
            TravelMap = ports.TravelMap ?? throw Missing(nameof(TravelMapDestination)),
            FieldMapName = ports.FieldMapName ?? throw Missing(nameof(FieldMapName)),
            SaveSlotRows = ports.SaveSlotRows ?? throw Missing(nameof(SaveSlotRows)),
            DialogueHistory = composed.History,
            MenuScreens = screens,
            Layouts = ports.Layouts,
            MoviePause = ports.MoviePause,
            MoviePauseCalls = ports.MoviePauseCalls,
            GameCues = ports.GameCues,
            ItemGetWindows = ports.ItemGetWindows,
            FieldRewardGrants = ports.FieldRewardGrants,
            NameEntry = ports.NameEntry ?? new NoNameEntry(),
            KeyWatcher = nameEntry,
            PadWatcher = context.Find<IPadWatcher>(),
            LastDevice = composed.LastDevice,
            Tips = context.Tips,
            NameEntryUp = nameEntry is null ? () => false : nameEntry.OnScreen,
            NameEntryEnter = context.Find<NameEntryEnter>(),
            NameEntryCharacters = context.Find<NameEntryCharacters>(),
            GameData = gameData,
            Weather = weather,
            CharacterTable = characterTable,
            FollowerTable = followerTable,
            Voice = voiceLanguage,
            TextLanguage = textLanguage,
            Tutorials = composed.Tutorials,
            FieldTables = context.Find<FieldTablesSource>() ?? new(),
            CornerAdvice = ports.CornerAdvice,
            TutorialPopups = ports.TutorialPopups ?? throw Missing(nameof(TutorialPopups)),
            StoryPopups = ports.StoryPopups ?? throw Missing(nameof(StoryPopups)),
            MenusOpen = menusOpen,
            DialogueWindow = window,
            FieldWorld = fieldWorld,
            FieldScene = fieldScene,
            FieldDatabase = fieldDatabase,
            FieldFollowers = fieldFollowers,
            FieldQuestPeople = fieldQuestPeople,
            PersonTable = personTable,
            VirtueTable = virtueTable,
            Field = field,
            FieldPlace = ports.FieldPlace,
            FieldPause = ports.FieldPause,
            // Dev mode only (ADR 0034, #1919): a player's run never hands the frame hook anything to write.
            StoryFlagWrites = devMode.IsOn ? ports.StoryFlagWrites : null,
            MapJumps = devMode.IsOn ? ports.MapJumps : null,
            MovieCuePause = ports.MovieCuePause,
            TravelMapList = ports.TravelMapList,
            TravelDays = ports.TravelDays,
            ArchetypeTreeList = ports.ArchetypeTreeList,
            MissionKind = missionKind,
            MissionTable = missionTable,
            CalendarTable = calendarTable,
            CalendarGate = calendarGate,
            BgmObject = bgmObject,
            VoiceController = voiceController,
            InputDevice = inputDevice,
            DisplayModes = displayModes,
            ActionBindings = actionBindings,
            Cues = cues,
        };
    }

    private static InvalidOperationException Missing(string port) => new($"no feature module provided a {port}");

    // The game's archive, base.cpk beside the exe, opened read-only; a throw is logged by the navmesh source.
    private static FileStream OpenArchive() => File.OpenRead(Path.Combine(
        Path.GetDirectoryName(Environment.ProcessPath) ?? throw new FileNotFoundException("no game folder"),
        "base.cpk"));
}
