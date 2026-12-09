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
using Metaphor.Features.Dialogue;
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

    /// <summary>The message log's rows (#685), when they can be read.</summary>
    public IMessageLogRows? MessageLogRows { get; init; }

    /// <summary>The party units' EXP (#1092), when it can be read.</summary>
    public IPartyExp? PartyExp { get; init; }

    /// <summary>The in-game date (#192), when it can be read.</summary>
    public IGameCalendar? Calendar { get; init; }

    /// <summary>The party units' archetypes (#935), when they can be read.</summary>
    public IUnitArchetypes? UnitArchetypes { get; init; }

    /// <summary>The playthrough probes' reads (#1598): only a Debug build with their opt-in file has them.</summary>
    public Core.Logging.IPlaythroughProbeReads? PlaythroughProbes { get; init; }

    /// <summary>Whether a battle is on (#631).</summary>
    public required IBattleScene BattleScene { get; init; }

    /// <summary>The field reads (#181), made over the names the composition builds.</summary>
    public required Func<GameNames, IFieldReads> Field { get; init; }

    /// <summary>The main mission table's rows (#658).</summary>
    public required MissionRows MissionRows { get; init; }

    /// <summary>The game's glyph device (#778), or null when unread.</summary>
    public required Func<int?> GameDevice { get; init; }

    /// <summary>The game's live action bindings (#1229), or null when unread; Debug builds log them per button icon.
    /// </summary>
    public Func<IReadOnlyDictionary<int, ActionBinding>?> ActionBindings { get; init; } = () => null;

    /// <summary>The int message variable slot n holds now (#108), or null when it holds none or can't be read.</summary>
    public Func<int, int?> MessageNumber { get; init; } = _ => null;

    /// <summary>The game's voice language (#538).</summary>
    public required Func<VoiceLanguage> VoiceLanguage { get; init; }

    /// <summary>The game's text language (#1178); unknown when it can't be read.</summary>
    public Func<TextLanguage> TextLanguage { get; init; } = () => Core.Settings.TextLanguage.Unknown;

    /// <summary>The lip-sync controller (#1091), read only while the dialogue window holds a line; null when no line
    /// is up or it can't be read.</summary>
    public Func<VoiceSample?> Voice { get; init; } = () => null;

    /// <summary>Reads one story flag (#658); null when it can't be read.</summary>
    public required Func<int, bool?> StoryFlag { get; init; }

    /// <summary>Reads one pickup's gather bit by number (#1584); null when it can't be read.</summary>
    public Func<int, bool?> PickupTaken { get; init; } = _ => null;

    /// <summary>The labels the Calendar's day panel shows for a month and day, or null when unread (#193).</summary>
    public Func<int, int, IReadOnlyList<string>?> CalendarEventLabels { get; init; } = (_, _) => null;

    /// <summary>Opens the game's archive read-only (#690).</summary>
    public required Func<Stream> OpenArchive { get; init; }

    /// <summary>A key's name for the player's keyboard layout by its virtual-key code, or null (#589).</summary>
    public Func<int, string?> KeyName { get; init; } = _ => null;

    /// <summary>The pads' motors, driven through XInput by the mod itself (#915); null for no rumble.</summary>
    public IPadMotors? PadMotors { get; init; }
}

/// <summary>What the composition hands back to the hook layer: the stores and event sources the hooks feed, and the
/// context whose ports the modules provided.</summary>
public sealed record ComposedMod
{
    /// <summary>What the message hooks report (#86).</summary>
    public required MessageEvents Events { get; init; }

    /// <summary>Each input a menu's cursor handled (#94).</summary>
    public required CursorEvents Cursors { get; init; }

    /// <summary>The menu screens (#211).</summary>
    public required MenuScreens Screens { get; init; }

    /// <summary>The messages the game fetches by serial (#584).</summary>
    public required MessageSerials Serials { get; init; }

    /// <summary>The last dialogue lines (#126).</summary>
    public required DialogueHistory History { get; init; }

    /// <summary>Which device the last input came from (#623).</summary>
    public required LastInputDevice LastDevice { get; init; }

    /// <summary>The game's tutorial table, once loaded (#118).</summary>
    public required TutorialTableSource Tutorials { get; init; }

    /// <summary>The field reads made over the composition's names.</summary>
    public required IFieldReads Field { get; init; }

    /// <summary>The context the modules registered into: its controls, holds, layouts and ports.</summary>
    public required FeatureContext Context { get; init; }

    /// <summary>The speech timing log (#1462); it lives as long as the game.</summary>
    public SpeechTiming SpeechTiming { get; init; } = SpeechTiming.None;
}

/// <summary>Composes the mod (ADR 0026, #726): builds what the features share, the message stores, names and terms,
/// cleaner, reader switch and screens, over the hook layer's <see cref="GameReads"/>, and hands them to the feature
/// modules in their order (#784, ADR 0022); each module builds its own features. The stores hear each compiled file
/// first, the features each event next, and the report log (#188) and the message log, when there are, every event
/// last.</summary>
/// <remarks>Features that play sound cues (#636) are handed the cue player through the speech factory (#723).
/// Each feature speaks and takes keys through its own setting's gate (#661), read live, so a changed file applies
/// without a restart. Used on the mod's start-up thread only.</remarks>
public static class ModComposition
{
    /// <summary>Composes <paramref name="modules"/> over <paramref name="reads"/>, speaking through
    /// <paramref name="stoppable"/> as <paramref name="settings"/> say.</summary>
    public static ComposedMod Compose(
        IReadOnlyList<IFeatureModule> modules, GameReads reads, StoppableAnnouncer stoppable, ICuePlayer cues,
        SettingsReloader settings, ReportLog? report, MessageLog? log, string modFolder, ModLog? modLog = null,
        ISettingsStore? store = null, IVolumeDuck? gameVolume = null, string? configFolder = null)
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(reads);
        ArgumentNullException.ThrowIfNull(stoppable);
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(settings);
        // Each unmapped value is written once a session, and each typed name read is cleaned from the logs (#824).
        var unknowns = modLog?.Unknowns ?? UnknownValues.None;
        // The speech policy (#1326), testing: each line's kind, not its call, decides whether it cuts or waits. A stop
        // drops its waiting lines.
        // The speech timing log (#1462), in every build: each line's queue, start, end, cut and drop, and the presses.
        var timing = SpeechTimingWiring.Open(modFolder, stoppable.Progress, modLog);
        stoppable.Timing = timing;
        // The scene hold (#1705), behind the voice hold's setting, between the policy and the speech: status lines wait
        // while a scene runs, until the player roams with the controls unlocked. The field reads come later, below.
        IFieldReads? roamReads = null;
        var sceneHold = new SceneHold(
            stoppable, () => roamReads is { } roam && roam.InFreeRoam() && !roam.InputLocked(),
            () => settings.Current.IsOn(SpeechPolicySetting.VoiceHold), TimeProvider.System)
        {
            Log = modLog is null ? _ => { } : modLog.For(LogArea.Speech),
        };
        var policy = new SpeechPolicy(
            sceneHold, stoppable.Progress, () => settings.Current.IsOn(SpeechPolicySetting.Policy), TimeProvider.System)
        {
            Timing = timing,
            // #1699: NVDA's end of speech comes late or only on a press, so its waits are capped by an estimate.
            Estimates = () => SpeakingEstimate.Applies(stoppable.Progress),
        };
        // The voice hold (#1091), testing, in front of the policy: the mod's notices wait while a voiced line plays, timed
        // from the lip-sync controller; no line up, or no read, holds nothing. While it's on, the shown line's VOICE tag
        // bounds the timing: no clip holds nothing, and a field bark holds for its clip's length from partvoice.acb, not
        // the text-timed length word (docs/findings/lip-sync-length-word.md).
        var library = new MessageLibrary();
        var barks = new PartVoiceLengthSource(reads.OpenArchive, line => log?.Requested("BarkLengths", line));
        var voiceClock = new DialogueVoiceClock(() => Environment.TickCount64, reads.Voice)
        {
            Clip = hash => settings.Current.IsOn(SpeechPolicySetting.VoiceHold) &&
                library.FindByLabelHash(hash) is { } message ? barks.Clip(reads.VoiceLanguage(), message.Text) : null,
        };
        var voiceHold = new VoiceHold(
            policy, VoiceHold.Signal(reads.Voice, voiceClock.Playing),
            () => settings.Current.IsOn(SpeechPolicySetting.VoiceHold), TimeProvider.System)
        {
            Log = modLog is null ? _ => { } : modLog.For(LogArea.Speech),
        };
        stoppable.Stopped = () =>
        {
            voiceHold.Clear();
            policy.Clear();
            sceneHold.Clear();
        };
        if (modLog is not null)
        {
            stoppable.Log = modLog.For(LogArea.Speech); // Each stop and its cause (#1413).
        }
        IAnnouncer announcer = voiceHold;
        // The silent screen list (#597) counts everything the features below say, so it hears each screen event after
        // them; its entries go to the report log only.
        var silence = report is null ? null : new SilentScreens(announcer, report, () => settings.Current);
        announcer = (IAnnouncer?)silence ?? announcer;
        // Serials as build 548ddc95 numbers them; the message file hook that feeds it installs on that build only.
        var serials = new MessageSerials(MessageSerials.Steam18330018);
        var filesById = new MessageFilesById();
        var history = new DialogueHistory();
        var events = new MessageEvents();
        var cursors = new CursorEvents();
        // Speakers and name tags are named as the screen shows them (#81, #107), read from the game when a line is
        // shown; a read that fails falls back to the file's speaker, and drops the tag as before.
        var names = new GameNames(reads.Names, library)
        {
            TypedNameRead = modLog is null ? null : modLog.Scrubber.AddName,
        };
        // Game terms and icons (#108, #109): a skill or condition named by its place in its file as build 548ddc95
        // compiles it (and, while "more term names" is tested, an Archetype, enemy or Royal Virtue), anything else said
        // as a stand-in for its kind, logged in Debug builds (#83). The battle banners'
        // situation file (#692) is kept by the same store: one "file + position" key.
        var filePositions = new MessageFilePositions([
            .. GameTerms.Steam18330018, BattleBanners.Steam18330018, StoryListFocus.Steam18330018,
            MemorandumListFocus.Steam18330018, MemorandumEntryFocus.Steam18330018,
        ]);
        // The game's own glyph device names the device when it can (#778); the mod's reads are the fallback. Button
        // icons follow it (#109).
        var lastDevice = new LastInputDevice(reads.GameDevice);
        // Debug builds log each button icon with the game's live bindings, to settle which action an icon number
        // follows (#1229, docs/findings/live-action-bindings-static.md).
        var bindingsProbe = log is null ? null : new ActionBindingsProbe(reads.ActionBindings, log.PadIconBindings);
        // An item tag's number is an item ID, named by the item tables' label hash (#83), read once "more term names"
        // is on and the game reads input. An item or attribute numbered 65535 or 65534 is message variable slot 0 or
        // 1's int, read as the line is cleaned (#108).
        var itemTables = new ItemTableSource(reads.OpenArchive, line => log?.Requested("ItemTables", line));
        var terms = new GameTerms(
            filePositions, log is null ? null : log.PlaceholderMissing, unknowns,
            // Before any press names a device, an icon says the neutral "button" (#1508).
            () => settings.Current.IsOn(DialogueFeature.ButtonNames) ? lastDevice.Known : null,
            () => settings.Current.IsOn(DialogueFeature.MoreTermNames),
            bindingsProbe is null ? null : bindingsProbe.Seen, reads.ActionBindings,
            NameOfItem, reads.MessageNumber);
        string? NameOfItem(int id) => itemTables.LabelHashOf(id) is { } hash ? library.FindByLabelHash(hash)?.Text : null;
        Action<string, string>? nameMissing = log is null ? null : log.PlaceholderMissing;
        var cleaner = new TextCleaner(
            GameNames.Rules.With(GameTerms.Rules),
            (key, arguments) => (settings.Current.IsOn(DialogueFeature.NameStandIn)
                    ? names.PlaceholderOrStandIn(key, arguments, nameMissing)
                    : names.Placeholder(key, arguments))
                ?? (settings.Current.IsOn(DialogueFeature.TermNames) ? terms.Placeholder(key, arguments) : null));
        // The reader switch (#58): automatic speech goes through it, and the dialogue's and the menus' reader binding
        // toggles it (#214).
        var reader = new DialogueReader(announcer);
        var tutorials = new TutorialTableSource();
        var screens = new MenuScreens(KnownScreens.All, new PositionSpeech(() => settings.Current).Say);
        events.ObserveFiles(library);
        events.ObserveFiles(serials);
        events.ObserveFiles(filesById);
        events.ObserveFiles(filePositions);
        events.ObserveShownLines(voiceClock); // A voice counts only for the line shown (#1512's clock).
        var field = reads.Field(names);
        roamReads = field;
        var context = new FeatureContext
        {
            Settings = settings,
            Announcer = announcer,
            Stoppable = stoppable,
            Reader = reader,
            Cues = cues,
            Report = report,
            Unknowns = unknowns,
            Log = log,
            ModFolder = modFolder,
            ConfigFolder = configFolder,
            Events = events,
            Cursors = cursors,
            Screens = screens,
            Library = library,
            Serials = serials,
            FilesById = filesById,
            FilePositions = filePositions,
            History = history,
            Names = names,
            Cleaner = cleaner,
            LastDevice = lastDevice,
            KeyName = reads.KeyName,
            BoundKeys = new BoundKeys(reads.ActionBindings, reads.KeyName),
            ItemName = NameOfItem,
            Tutorials = tutorials,
            BattleParty = reads.BattleParty,
            BattleScene = reads.BattleScene,
            VoiceLanguage = reads.VoiceLanguage,
            TextLanguage = reads.TextLanguage,
            StoryFlag = reads.StoryFlag,
            PickupTaken = reads.PickupTaken,
            CalendarEventLabels = reads.CalendarEventLabels,
            OpenArchive = reads.OpenArchive,
            SettingsStore = store ?? new NoSettingsStore(),
            GameVolume = gameVolume ?? NoVolumeDuck.Instance,
            Rumble = reads.PadMotors is { } motors
                ? new RumblePulse(motors, TimeProvider.System, modLog?.ErrorsFor(LogArea.Sounds))
                : NoPadRumble.Instance,
        };
        context.Provide(field);
        // The dialogue reads free roam too, to end its scene (#1408); it can't see the field's types.
        context.Provide(new FreeRoamNow(field.InFreeRoam));
        if (reads.TurnIcons is not null)
        {
            context.Provide(reads.TurnIcons);
        }
        if (reads.Purse is not null)
        {
            context.Provide(reads.Purse);
        }
        if (reads.FollowerRanks is not null)
        {
            context.Provide(reads.FollowerRanks);
        }
        if (reads.MessageLogRows is not null)
        {
            context.Provide(reads.MessageLogRows);
        }
        if (reads.PartyExp is not null)
        {
            context.Provide(reads.PartyExp);
        }
        if (reads.Calendar is not null)
        {
            context.Provide(reads.Calendar);
        }
        if (reads.UnitArchetypes is not null)
        {
            context.Provide(reads.UnitArchetypes);
        }
        if (reads.PlaythroughProbes is not null)
        {
            context.Provide(reads.PlaythroughProbes);
        }
        if (reads.BattleUnits is not null)
        {
            context.Provide(reads.BattleUnits);
        }
        context.Provide(reads.MissionRows);
        // Each line's context, and the presses counted first, before any control takes them (#1462).
        timing.Context = line => SpeechContexts.Of(
            line.Kind, reads.BattleScene.InBattle, field.InFreeRoam, line.FromSettingsMenu);
        context.AddControls(new PressCounter(timing.Pressed));
        // The player's own pad chords (#1188), handed on as their actions' bindings ahead of every feature's controls;
        // paused while the settings menu (or the first-launch setup) keeps the pad, so a chord can be captured there.
        // A chord works only where its action does (#1754): a battle action's chord must not take the field's.
        var chordMenuOpen = ShoulderTaps.MenuOpen(screens, cursors);
        context.AddControls(settings.Input(SettingsMenuFeature.KeyRebinding, new PadChordAliases(
            () => context.Keys, () => settings.Current, () => context.Find<IInputBlock>()?.BlocksPad == true,
            () => (reads.BattleScene.InBattle() ? KeyPlaces.Battle : KeyPlaces.None) |
                (chordMenuOpen() ? KeyPlaces.Menu : KeyPlaces.None) |
                (field.InFreeRoam() ? KeyPlaces.Field : KeyPlaces.None))));
        // The voice clock samples the controller on each keys read while the voice hold is on, so it sees a voice start.
        context.AddControls(settings.Input(SpeechPolicySetting.VoiceHold, new EveryKeysRead(() => voiceClock.Playing())));
        context.AddControls(settings.Input(DialogueFeature.MoreTermNames, new StartOnFirstInput(itemTables.Start)));
        // The results screen's spoils are named by the same tables (#166).
        context.AddControls(settings.Input(BattleFeature.BattleResultsScreen, new StartOnFirstInput(itemTables.Start)));
        // Each module builds its features, in the list's order: their observers hear each event, and their controls
        // take each input read, in that order (#784, ADR 0022).
        foreach (var module in modules)
        {
            module.Register(context);
        }
        if (silence is not null)
        {
            screens.Observe(silence);
        }
        if (report is not null)
        {
            events.ObserveFiles(report);
            events.ObserveLines(report);
            events.ObserveChoices(report);
            cursors.Observe(report);
        }
        if (log is not null)
        {
            events.ObserveFiles(log);
            events.ObserveLines(log);
            events.ObserveChoices(log);
            events.ObserveSelects(log);
            cursors.Observe(log);
        }
        return new()
        {
            Events = events,
            Cursors = cursors,
            Screens = screens,
            Serials = serials,
            History = history,
            LastDevice = lastDevice,
            Tutorials = tutorials,
            Field = field,
            Context = context,
            SpeechTiming = timing,
        };
    }
}
