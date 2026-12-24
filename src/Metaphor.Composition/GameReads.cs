using Metaphor.Core;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Composition;

/// <summary>The game reads the hook layer hands the composition (ADR 0026): each over memory the loader locates, or a
/// fake in a test. The composition builds everything else.</summary>
public sealed record GameReads
{
    /// <summary>The story flags, typed names and name tables (#81, #107), for the speakers and name tags.</summary>
    public required IGameNameMemory Names { get; init; }

    /// <summary>The party as the game data holds it (#247).</summary>
    public required IBattleParty BattleParty { get; init; }

    /// <summary>The battle's units (#253), when they can be read.</summary>
    public IBattleUnits? BattleUnits { get; init; }

    /// <summary>The turn icons (#252), when they can be read.</summary>
    public IBattleTurnIcons? TurnIcons { get; init; }

    /// <summary>The purse (#166), when it can be read.</summary>
    public IBattlePurse? Purse { get; init; }

    /// <summary>The followers' ranks (#199), when they can be read.</summary>
    public IFollowerRanks? FollowerRanks { get; init; }

    /// <summary>The Royal Virtues screen and the virtues it shows (#1917), when they can be read.</summary>
    public IRoyalVirtues? RoyalVirtues { get; init; }

    /// <summary>Whether the area map is open (#2025), when it can be read.</summary>
    public IAreaMap? AreaMap { get; init; }

    /// <summary>The message log's rows (#685), when they can be read.</summary>
    public IMessageLogRows? MessageLogRows { get; init; }

    /// <summary>The party units' EXP (#1092), when it can be read.</summary>
    public IPartyExp? PartyExp { get; init; }

    /// <summary>The in-game date (#192), when it can be read.</summary>
    public IGameCalendar? Calendar { get; init; }

    /// <summary>The party units' archetypes (#935), when they can be read.</summary>
    public IUnitArchetypes? UnitArchetypes { get; init; }

    /// <summary>The playthrough probes' reads (#1598): only dev mode with their opt-in file has them.</summary>
    public Core.Logging.IPlaythroughProbeReads? PlaythroughProbes { get; init; }

    /// <summary>Whether a battle is on (#631).</summary>
    public required IBattleScene BattleScene { get; init; }

    /// <summary>The field reads (#181), made over the names the composition builds.</summary>
    public required Func<GameNames, IFieldReads> Field { get; init; }

    /// <summary>The main mission table's rows (#658).</summary>
    public required MissionRows MissionRows { get; init; }

    /// <summary>The kind of mission the game shows now (#2024), or null when it can't be read.</summary>
    public Func<int?> MissionKind { get; init; } = () => null;

    /// <summary>The game's glyph device (#778), or null when unread.</summary>
    public required Func<int?> GameDevice { get; init; }

    /// <summary>The game's live action bindings (#1229), or null when unread; dev mode logs them per button icon.
    /// </summary>
    public Func<IReadOnlyDictionary<int, ActionBinding>?> ActionBindings { get; init; } = () => null;

    /// <summary>The int message variable slot n holds now (#108), or null when it holds none or can't be read.</summary>
    public Func<int, int?> MessageNumber { get; init; } = _ => null;

    /// <summary>The message serial message variable slot n holds now (#1974), or null when it holds none or can't be
    /// read.</summary>
    public Func<int, int?> MessageSerial { get; init; } = _ => null;

    /// <summary>The game's voice language (#538).</summary>
    public required Func<VoiceLanguage> VoiceLanguage { get; init; }

    /// <summary>The game's text language (#1178); unknown when it can't be read.</summary>
    public Func<TextLanguage> TextLanguage { get; init; } = () => Core.Settings.TextLanguage.Unknown;

    /// <summary>The lip-sync controller (#1091), read only while the dialogue window holds a line; null when no line
    /// is up or it can't be read.</summary>
    public Func<VoiceSample?> Voice { get; init; } = () => null;

    /// <summary>The lip-sync controller with a line up or not (#2495), for a scene's silent opening, before its first
    /// line; null when it can't be read.</summary>
    public Func<VoiceSample?> VoiceWithNoLine { get; init; } = () => null;

    /// <summary>Reads one story flag (#658); null when it can't be read.</summary>
    public required Func<int, bool?> StoryFlag { get; init; }

    /// <summary>The travel map region and point the player is at (#2201); null when unread.</summary>
    public Func<Core.Menus.TravelPlace?> TravelPosition { get; init; } = () => null;

    /// <summary>Reads one pickup's gather bit by number (#1584); null when it can't be read.</summary>
    public Func<int, bool?> PickupTaken { get; init; } = _ => null;

    /// <summary>Reads one quest or bounty's state by id (#2421); null when it can't be read.</summary>
    public Func<int, int?> QuestState { get; init; } = _ => null;

    /// <summary>Reads the game's display mode at an index of its list (#2464); null when it can't be read.</summary>
    public Func<int, Core.Menus.DisplayMode?> DisplayMode { get; init; } = _ => null;

    /// <summary>The BGM object's cue and playback (#1615), for the cues that follow the music; null when unread.
    /// </summary>
    public Func<Core.Logging.BgmState?> Bgm { get; init; } = () => null;

    /// <summary>The labels the Calendar's day panel shows for a month and day, or null when unread (#193).</summary>
    public Func<int, int, IReadOnlyList<string>?> CalendarEventLabels { get; init; } = (_, _) => null;

    /// <summary>Opens the game's archive read-only (#690).</summary>
    public required Func<Stream> OpenArchive { get; init; }

    /// <summary>The save files' slot headers (#773), read from the player's save folder unless a replay or a test
    /// answers instead (#1991).</summary>
    public ISaveSlotHeaders SaveSlots { get; init; } = SaveSlotFiles.FromEnvironment();

    /// <summary>Each answer the cursor events give of whether a screen is still called
    /// (<see cref="CursorEvents.Asked"/>): the live one, unless a replay gives the recording's (#1991).</summary>
    public Func<string, Func<bool>, bool> CursorCalled { get; init; } = (_, live) => live();

    /// <summary>The milliseconds the field's timed features and the voice clock count by (#1871): the hook layer keeps
    /// the default,
    /// <see cref="Environment.TickCount64"/>; a virtual walk of the field steps its own.</summary>
    public Func<long> Clock { get; init; } = () => Environment.TickCount64;

    /// <summary>Where the field's background reads run (#1871): the hook layer keeps the default, the thread pool; a
    /// virtual walk of the field runs them between its frames.</summary>
    public TaskScheduler Background { get; init; } = TaskScheduler.Default;

    /// <summary>Where the mod's timers run (#1872): the hook layer keeps the default, the thread pool; a replay fires
    /// each at the recording's timer entries. Its clock is never read: <see cref="Clock"/> is the mod's time.</summary>
    public TimeProvider Timers { get; init; } = TimeProvider.System;

    /// <summary>Whether the speech backend is speaking (#1872), for the speech policy, the holds and the features
    /// that wait their turn: the composition takes the stoppable announcer's when this is null, and a replay answers
    /// it from the recording.</summary>
    public Core.Announcements.ISpeechProgress? Speech { get; init; }

    /// <summary>A key's name for the player's keyboard layout by its virtual-key code, or null (#589).</summary>
    public Func<int, string?> KeyName { get; init; } = _ => null;

    /// <summary>The pads' motors, driven through XInput by the mod itself (#915); null for no rumble.</summary>
    public IPadMotors? PadMotors { get; init; }
}
