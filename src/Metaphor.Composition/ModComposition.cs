using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Audio;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Music;
using Metaphor.Core.Recording;
using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Dialogue;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Composition;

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
        ISettingsStore? store = null, IVolumeDuck? gameVolume = null, string? configFolder = null,
        IRecorder? recorder = null, DevMode? devMode = null)
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(reads);
        ArgumentNullException.ThrowIfNull(stoppable);
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(settings);
        // The speech backend's state is read as the game's is (#1872): the policy holds and drops by it.
        reads = reads with { Speech = reads.Speech ?? stoppable.Progress };
        // Dev mode's recording (#1872, ADR 0035): every game read through the recorder, at the boundary, so no feature
        // changes; with dev mode off the reads are the hook layer's own. Each timer's firing is written as an event.
        recorder ??= NoRecorder.Instance;
        if (recorder.IsOn)
        {
            recorder.Note(RecordKind.Header, RecordedReads.PresentHeader, RecordedReads.Present(reads));
            recorder.Note(RecordKind.Header, RecordedReads.ClockHeader, reads.Clock());
            reads = RecordedReads.Over(
                reads, new RecordingBoundary(recorder), modLog is null ? null : modLog.Scrubber.AddName);
            reads = reads with { Timers = new RecordedTimers(reads.Timers, recorder) };
        }
        // The mod's time (#1872): the clock read as a game read, the timers where the reads say. Every hold, wait and
        // feature counts by it, so a replay moves it as the recorded run's moved.
        var time = new ClockTime(reads.Clock, reads.Timers);
        var progress = reads.Speech!;
        // Each unmapped value is written once a session, and each typed name read is cleaned from the logs (#824).
        var unknowns = modLog?.Unknowns ?? UnknownValues.None;
        // The speech policy (#1326), testing: each line's kind, not its call, decides whether it cuts or waits. A stop
        // drops its waiting lines.
        // The speech timing log (#1462), in every build: each line's queue, start, end, cut and drop, and the presses.
        var timing = SpeechTimingWiring.Open(modFolder, stoppable.Progress, modLog, cues);
        stoppable.Timing = timing;
        // The scene hold (#1705), behind the voice hold's setting, between the policy and the speech: status lines wait
        // while a scene runs, until the player roams with the controls unlocked. The field reads come later, below.
        IFieldReads? roamReads = null;
        var sceneHold = new SceneHold(
            stoppable, () => roamReads is { } roam && roam.InFreeRoam() && !roam.InputLocked(),
            () => settings.Current.IsOn(SpeechPolicySetting.VoiceHold), time)
        {
            Log = modLog is null ? _ => { } : modLog.For(LogArea.Speech),
        };
        var policy = new SpeechPolicy(
            sceneHold, progress, () => settings.Current.IsOn(SpeechPolicySetting.Policy), time)
        {
            Timing = timing,
            // #1699: NVDA's end of speech comes late or only on a press, so its waits are capped by an estimate.
            Estimates = () => progress.EstimatesEnd,
        };
        // The voice hold (#1091), testing, in front of the policy: the mod's notices wait while a voiced line plays, timed
        // from the lip-sync controller; no line up, or no read, holds nothing. While it's on, the shown line's VOICE tag
        // bounds the timing: no clip holds nothing, and a field bark holds for its clip's length from partvoice.acb, not
        // the text-timed length word (docs/findings/lip-sync-length-word.md).
        var library = new MessageLibrary();
        var barks = new PartVoiceLengthSource(
            reads.OpenArchive, line => log?.Requested("BarkLengths", line), reads.Background);
        var voiceClock = new DialogueVoiceClock(reads.Clock, reads.Voice)
        {
            Clip = hash => settings.Current.IsOn(SpeechPolicySetting.VoiceHold) &&
                library.FindByLabelHash(hash) is { } message ? barks.Clip(reads.VoiceLanguage(), message.Text) : null,
        };
        var voiceHold = new VoiceHold(
            policy, VoiceHold.Signal(reads.Voice, voiceClock.Playing),
            () => settings.Current.IsOn(SpeechPolicySetting.VoiceHold), time)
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
        var cursors = new CursorEvents(reads.Clock) { Asked = reads.CursorCalled };
        // The recorder hears each event first, so its entry comes before the reads the event's handling makes (#1872).
        RecordedEvents.Observe(recorder, events, cursors);
        // Speakers and name tags are named as the screen shows them (#81, #107), read from the game when a line is
        // shown; a read that fails falls back to the file's speaker, and drops the tag as before.
        var names = new GameNames(reads.Names, library)
        {
            TypedNameRead = modLog is null ? null : modLog.Scrubber.AddName,
        };
        // Game terms and icons (#108, #109): a skill or condition named by its place in its file as build 548ddc95
        // compiles it (and, while "more term names" is tested, an Archetype, enemy or Royal Virtue), anything else said
        // as a stand-in for its kind, logged in dev mode (#83). The battle banners'
        // situation file (#692) is kept by the same store: one "file + position" key.
        var filePositions = new MessageFilePositions([
            .. GameTerms.Steam18330018, BattleBanners.Steam18330018, StoryListFocus.Steam18330018,
            MemorandumListFocus.Steam18330018, MemorandumEntryFocus.Steam18330018,
        ]);
        // The game's own glyph device names the device when it can (#778); the mod's reads are the fallback. Button
        // icons follow it (#109).
        var lastDevice = new LastInputDevice(reads.GameDevice);
        // Dev mode logs each button icon with the game's live bindings, to settle which action an icon number
        // follows (#1229, docs/findings/live-action-bindings-static.md).
        var bindingsProbe = log is null ? null : new ActionBindingsProbe(reads.ActionBindings, log.PadIconBindings);
        // An item tag's number is an item ID, named by the item tables' label hash (#83), read once "more term names"
        // is on and the game reads input. An item or attribute numbered 65535 or 65534 is message variable slot 0 or
        // 1's int, read as the line is cleaned (#108).
        var itemTables = new ItemTableSource(
            reads.OpenArchive, line => log?.Requested("ItemTables", line), reads.Background);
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
        var reader = new DialogueReader(
            announcer,
            now => now ? ReaderSwitchWords.OnLine : ReaderSwitchWords.OffLine(settings.Current, lastDevice.Known));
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
            DevMode = devMode ?? DevMode.Off,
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
            // Archetypes in a line follow the same settings as the cleaner's fixed ones (#1974).
            LineValues = new MessageValues(
                reads.MessageNumber, reads.MessageSerial, serials,
                () => settings.Current.IsOn(DialogueFeature.TermNames)
                    && settings.Current.IsOn(DialogueFeature.MoreTermNames)),
            Tutorials = tutorials,
            BattleParty = reads.BattleParty,
            BattleScene = reads.BattleScene,
            VoiceLanguage = reads.VoiceLanguage,
            TextLanguage = reads.TextLanguage,
            StoryFlag = reads.StoryFlag,
            TravelPosition = reads.TravelPosition,
            MissionKind = reads.MissionKind,
            PickupTaken = reads.PickupTaken,
            QuestState = reads.QuestState,
            DisplayMode = reads.DisplayMode,
            CalendarEventLabels = reads.CalendarEventLabels,
            OpenArchive = reads.OpenArchive,
            Clock = reads.Clock,
            FieldRewardGrants = new(reads.Clock),
            Time = time,
            SpeechProgress = progress,
            Background = reads.Background,
            SettingsStore = store ?? new NoSettingsStore(),
            GameVolume = gameVolume ?? NoVolumeDuck.Instance,
            Rumble = reads.PadMotors is { } motors
                ? new RumblePulse(motors, time, modLog?.ErrorsFor(LogArea.Sounds))
                : NoPadRumble.Instance,
        };
        context.Provide(field);
        // The dialogue reads free roam too, to end its scene (#1408); it can't see the field's types.
        context.Provide(new FreeRoamNow(field.InFreeRoam));
        // For a scene's silent opening (#2495): the controller's playing byte, or the length it gives a clip, since either
        // alone has missed voices (docs/findings/event-start-and-voice-end-signals.md). Its own clock, told no lines, as the
        // opening has none; it is read only while a summary waits or is said there. Unread counts as a voice.
        var openingVoice = new DialogueVoiceClock(reads.Clock, reads.VoiceWithNoLine);
        context.Provide(new VoicePlayingNow(() => openingVoice.Playing() || reads.VoiceWithNoLine() is not { Playing: false }));
        // The key list closes when the player loses the controls or the map changes (#2074).
        context.Provide(new FieldControlNow(() => field.InFreeRoam() && !field.InputLocked(), field.MapId));
        // The playing BGM, for the cues that follow the music (#1615).
        context.Provide(new BgmNow(reads.Bgm));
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
        if (reads.RoyalVirtues is not null)
        {
            context.Provide(reads.RoyalVirtues);
        }
        if (reads.AreaMap is not null)
        {
            context.Provide(reads.AreaMap);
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
        context.Provide(reads.SaveSlots);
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
        // So are the items of the Purify list, the appraisal results and the cooking quantity step (#2124).
        context.AddControls(settings.Input(MenusFeature.ShopPurify, new StartOnFirstInput(itemTables.Start)));
        context.AddControls(settings.Input(MenusFeature.ShopResults, new StartOnFirstInput(itemTables.Start)));
        context.AddControls(settings.Input(CampMenusFeature.CookingQuantity, new StartOnFirstInput(itemTables.Start)));
        context.AddControls(
            settings.Input(CampMenusFeature.SpecialExperiments, new StartOnFirstInput(itemTables.Start)));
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
            events.ObserveChoicesById(log);
            cursors.Observe(log);
        }
        // A choice the scripts open by number goes on as one opened by label (#1952), after the log's record of it.
        events.ObserveChoicesById(new ChoicesById(filesById, events));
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
            // The hooks' calls into the modules, each recorded where it enters in dev mode (#1872).
            Ports = recorder.IsOn ? RecordedPorts.Over(ModPorts.Of(context), recorder) : ModPorts.Of(context),
            SpeechTiming = timing,
        };
    }
}
