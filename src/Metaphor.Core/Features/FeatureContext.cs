using Metaphor.Core.Announcements;
using Metaphor.Core.Audio;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Features;

/// <summary>What the hook layer hands each <see cref="IFeatureModule"/> (#784, ADR 0022): the services features share,
/// built once, and the places a module leaves what the hooks need. Observers join <see cref="Events"/>,
/// <see cref="Cursors"/> and <see cref="Screens"/> directly, so they hear each event in module order. Controls take
/// each input read in the order they are added (<see cref="AddControls"/>). Anything else crosses by type: the hook
/// layer provides its game reads, a module provides what a hook calls or another module reads
/// (<see cref="Provide{T}"/>), one of each type.</summary>
/// <remarks>Used on the mod's start-up thread only, before any hook goes in.</remarks>
public sealed class FeatureContext
{
    private readonly List<IInputControls> controls = [];
    private readonly List<Func<int>> shoulderHolds = [];
    private readonly List<Func<int>> menuShoulderHolds = [];
    private readonly List<KeyEntry> keys = [];
    private readonly Dictionary<Type, object> ports = [];
    private FeatureOutputs? outputs;
    private TipStore? tips;
    private TimeProvider? time;
    private ISpeechProgress? speechProgress;

    /// <summary>The settings in force, and the gates each feature speaks and takes keys through (#661).</summary>
    public required SettingsReloader Settings { get; init; }

    /// <summary>Where features speak straight away, outside the reader switch; the report log's silent screen list
    /// counts what goes through it (#597).</summary>
    public required IAnnouncer Announcer { get; init; }

    /// <summary>The speech the dialogue window can stop when it closes (#676).</summary>
    public required StoppableAnnouncer Stoppable { get; init; }

    /// <summary>The reader switch (#58, #214): automatic speech goes through it, and the reader binding toggles it.
    /// </summary>
    public required IReaderSwitch Reader { get; init; }

    /// <summary>Where features play the mod's sound cues (#636, ADR 0019).</summary>
    public required ICuePlayer Cues { get; init; }

    /// <summary>The controller's vibration (#915); features take it gated, from <see cref="Output"/>.</summary>
    public IPadRumble Rumble { get; init; } = NoPadRumble.Instance;

    /// <summary>The report log (#188), or null when it couldn't be opened.</summary>
    public required ReportLog? Report { get; init; }

    /// <summary>Each value the mod has no mapping for, written once a session (#824).</summary>
    public UnknownValues Unknowns { get; init; } = UnknownValues.None;

    /// <summary>#55's message log: null without dev mode, or when the file couldn't be opened.</summary>
    public required MessageLog? Log { get; init; }

    /// <summary>Dev mode (ADR 0034), as the entry point read it; off unless handed on.</summary>
    public DevMode DevMode { get; init; } = DevMode.Off;

    /// <summary>The mod's folder, where its data files ship (#687).</summary>
    public required string ModFolder { get; init; }

    /// <summary>The mod's config folder, where the settings file lives and a feature keeps the player's own data, such
    /// as the map bookmarks (#877); null when there is none, so nothing is kept.</summary>
    public string? ConfigFolder { get; init; }

    /// <summary>What the message hooks report (#86).</summary>
    public required MessageEvents Events { get; init; }

    /// <summary>Each input a menu's cursor handled (#94).</summary>
    public required CursorEvents Cursors { get; init; }

    /// <summary>The menu screens (#211).</summary>
    public required MenuScreens Screens { get; init; }

    /// <summary>The animations of the layout classes a feature asks for (#809).</summary>
    public LayoutAnimations Layouts { get; init; } = new();

    /// <summary>The cutscene skip menu's requests, for a feature that hears it open (#809).</summary>
    public MoviePauseRequests MoviePause { get; init; } = new();

    /// <summary>The movie manager's pause calls, for a feature that hears a movie pause (#1540).</summary>
    public MoviePauseCalls MoviePauseCalls { get; init; } = new();

    /// <summary>The game's own sound cues, for a feature that hears them (#809); development builds only.</summary>
    public GameCues GameCues { get; init; } = new();

    /// <summary>The item-get window's opens, for a feature that says its items (#542).</summary>
    public ItemGetWindows ItemGetWindows { get; init; } = new();

    /// <summary>The field reward grants' items, for the field Result line (#696).</summary>
    public FieldRewardGrants FieldRewardGrants { get; init; } = new();

    /// <summary>The message files the game compiled.</summary>
    public required MessageLibrary Library { get; init; }

    /// <summary>The messages the game fetches by serial (#584).</summary>
    public required MessageSerials Serials { get; init; }

    /// <summary>The message files by id (#545).</summary>
    public required MessageFilesById FilesById { get; init; }

    /// <summary>Messages by file and position (#108, #692).</summary>
    public required MessageFilePositions FilePositions { get; init; }

    /// <summary>The last dialogue lines (#126).</summary>
    public required DialogueHistory History { get; init; }

    /// <summary>Speakers and name tags as the screen shows them (#81, #107).</summary>
    public required GameNames Names { get; init; }

    /// <summary>Cleans a message's text for speech, with its names and terms filled in.</summary>
    public required TextCleaner Cleaner { get; init; }

    /// <summary>Which device the last input came from (#623).</summary>
    public required LastInputDevice LastDevice { get; init; }

    /// <summary>A key's name for the player's keyboard layout by its Windows virtual-key code, or null when it has none
    /// (#589); never null itself.</summary>
    public Func<int, string?> KeyName { get; init; } = _ => null;

    /// <summary>The key a game action is bound to now, as words, from the game's live binding map (#1504, #1506); the
    /// defaults' fixed names when unset.</summary>
    public BoundKeys BoundKeys { get; init; } = BoundKeys.Defaults;

    /// <summary>An item ID's name from the item tables (#83, #166), uncleaned, or null while they load or when it has
    /// none (docs/findings/item-tag-numbers-are-item-ids.md); never null itself.</summary>
    public Func<int, string?> ItemName { get; init; } = _ => null;

    /// <summary>Fills a line's values from the game's message variables as it is asked for or shown (#1974); null when
    /// they can't be read.</summary>
    public MessageValues? LineValues { get; init; }

    /// <summary>The game's tutorial table, once loaded (#118).</summary>
    public required TutorialTableSource Tutorials { get; init; }

    /// <summary>The party as the game data holds it (#247).</summary>
    public required IBattleParty BattleParty { get; init; }

    /// <summary>Whether a battle is on (#631).</summary>
    public required IBattleScene BattleScene { get; init; }

    /// <summary>The game's voice language, read on each line (#538).</summary>
    public required Func<VoiceLanguage> VoiceLanguage { get; init; }

    /// <summary>The game's text language (#1178), read when asked; unknown when it can't be read.</summary>
    public Func<TextLanguage> TextLanguage { get; init; } = () => Core.Settings.TextLanguage.Unknown;

    /// <summary>Reads one story flag (#658); null when it can't be read.</summary>
    public required Func<int, bool?> StoryFlag { get; init; }

    /// <summary>The travel map region and point the player is at, counters 30 and 31 (#2201); null when unread.
    /// </summary>
    public Func<Menus.TravelPlace?> TravelPosition { get; init; } = () => null;

    /// <summary>The kind of mission the game shows now (#2024): 1 the field's, 2 the dungeon's, 3 the battle's, 5 none;
    /// or null when it can't be read.</summary>
    public Func<int?> MissionKind { get; init; } = () => null;

    /// <summary>Whether a pickup's gather bit is set, by number (#1584, <see cref="GatherPoint.Taken"/>); null when it
    /// can't be read.</summary>
    public Func<int, bool?> PickupTaken { get; init; } = _ => null;

    /// <summary>A quest or bounty's state by id (#2421): 0 none, 1 obtained, 2 accepted, 3 ready to debrief, 4 completed,
    /// 5 expired; null when it can't be read.</summary>
    public Func<int, int?> QuestState { get; init; } = _ => null;

    /// <summary>The game's display mode at an index of its list (#2464, <see cref="Menus.DisplayMode"/>), or null when
    /// it can't be read.</summary>
    public Func<int, Menus.DisplayMode?> DisplayMode { get; init; } = _ => null;

    /// <summary>The <c>Calendar_Message</c> labels the Calendar's day panel shows for a month and day (#193,
    /// <see cref="Menus.CalendarEvents"/>), or null when unread; never null itself.</summary>
    public Func<int, int, IReadOnlyList<string>?> CalendarEventLabels { get; init; } = (_, _) => null;

    /// <summary>Opens the game's archive read-only (#690).</summary>
    public required Func<Stream> OpenArchive { get; init; }

    /// <summary>The milliseconds the field's timed features count by (#1871): <see cref="Environment.TickCount64"/> in the game,
    /// a stepped clock in a virtual walk of the field.</summary>
    public Func<long> Clock { get; init; } = () => Environment.TickCount64;

    /// <summary>The time every feature's timing reads and its timers run on (#1872): <see cref="Clock"/> as a time
    /// provider, the composition's (<see cref="ClockTime"/>), so a replay moves it as the recorded run's moved. A
    /// feature never reads the system's clock itself (an architecture test checks).</summary>
    public TimeProvider Time
    {
        get => time ??= new ClockTime(Clock, TimeProvider.System);
        init => time = value;
    }

    /// <summary>Whether the speech backend is speaking (#1872): the stoppable announcer's, through dev mode's
    /// recording when it records, so a replay holds what the recorded run held.</summary>
    public ISpeechProgress SpeechProgress
    {
        get => speechProgress ?? Stoppable.Progress;
        init => speechProgress = value;
    }

    /// <summary>Where the field's background reads run (#1871): the thread pool in the game (as <c>Task.Run</c>), a
    /// scheduler a virtual walk of the field drains between its frames, so no read races a key press.</summary>
    public TaskScheduler Background { get; init; } = TaskScheduler.Default;

    /// <summary>The settings file, for the settings menu to change (#754); none unless the hook layer has one.</summary>
    public ISettingsStore SettingsStore { get; init; } = new NoSettingsStore();

    /// <summary>The first-time tips' one store (#1109, #1099), shared by every module so a tip is said once whoever
    /// says it; it writes through <see cref="SettingsStore"/>.</summary>
    public TipStore Tips => tips ??= new TipStore(
        () => Settings.Current, new SettingsEditor(SettingsStore, Settings).Set, SpeechProgress, Time);

    /// <summary>The game's own volume, for the settings menu to lower while open (#927); none unless the hook layer
    /// has one.</summary>
    public IVolumeDuck GameVolume { get; init; } = NoVolumeDuck.Instance;

    /// <summary>Every mod key the modules registered, in the order they were added (<see cref="AddKeys"/>).</summary>
    public IReadOnlyList<KeyEntry> Keys => keys;

    /// <summary>Lists mod keys for the help key and the settings menu's key list (#868, #754), each said only while
    /// its feature is on and the player is where it works. A module lists every key its controls read, so the help
    /// can't drift from the bindings.</summary>
    public void AddKeys(IEnumerable<KeyEntry> added)
    {
        ArgumentNullException.ThrowIfNull(added);
        keys.AddRange(added);
    }

    /// <summary>The controls, in the order each input read reaches them.</summary>
    public IReadOnlyList<IInputControls> Controls => controls;

    /// <summary>What a feature adds to keep every read from the game for a while, as a held movie does (#2160); the
    /// provided <see cref="IInputBlock"/> asks them, after the controls have taken each read.</summary>
    public AddedInputBlocks InputBlocks { get; } = new();

    /// <summary>Adds controls after those already added: each input read reaches them with what the earlier ones
    /// handed on.</summary>
    public void AddControls(IInputControls added)
    {
        ArgumentNullException.ThrowIfNull(added);
        controls.Add(added);
    }

    /// <summary>The shoulder holds that work while a menu is open too (#1996), each also in
    /// <see cref="ShoulderHolds"/>.</summary>
    public IReadOnlyList<Func<int>> MenuShoulderHolds => menuShoulderHolds;

    /// <summary>The shoulder holds, in the order they were added (<see cref="AddShoulderHold"/>).</summary>
    public IReadOnlyList<Func<int>> ShoulderHolds => shoulderHolds;

    /// <summary>Adds a hold for the shoulder taps (#811, <see cref="ShoulderTaps"/>): <paramref name="held"/> says
    /// which of LB, RB, LT and RT (#754) the feature's chords use right now, 0 for none, asked as a shoulder goes down and as it's let
    /// go. A feature gates it on its own setting. In a menu the shoulders reach the game at once (#835), unless
    /// <paramref name="inMenus"/> says this hold is for a chord on a menu's own screen (#1996); it then says 0 off that
    /// screen.</summary>
    public void AddShoulderHold(Func<int> held, bool inMenus = false)
    {
        ArgumentNullException.ThrowIfNull(held);
        shoulderHolds.Add(held);
        if (inMenus)
        {
            menuShoulderHolds.Add(held);
        }
    }

    /// <summary>The outputs of a feature class that serves <paramref name="features"/> (#723): its speech, through
    /// the reader switch or straight away, and its cue player, each behind those features' settings
    /// (<see cref="FeatureOutputs.For"/>). A module takes every announcer and cue player it hands a feature from here.
    /// </summary>
    public FeatureOutput Output(params Enum[] features) =>
        (outputs ??= new FeatureOutputs(Settings, Announcer, Reader, Cues, Rumble)).For(features);

    /// <summary>Leaves <paramref name="port"/> for whoever asks for a <typeparamref name="T"/>. A second one of the
    /// same type is a wiring mistake and throws.</summary>
    public void Provide<T>(T port)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(port);
        if (!ports.TryAdd(typeof(T), port))
        {
            throw new InvalidOperationException($"a {typeof(T).Name} was already provided");
        }
    }

    /// <summary>The <typeparamref name="T"/> provided so far, or null for none.</summary>
    public T? Find<T>()
        where T : class => ports.TryGetValue(typeof(T), out var port) ? (T)port : null;
}
