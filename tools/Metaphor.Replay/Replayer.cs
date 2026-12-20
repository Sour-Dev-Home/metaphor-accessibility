using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Metaphor.Composition;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Recording;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;
using Metaphor.FieldWalk;

namespace Metaphor.Replay;

/// <summary>Feeds a recording (#1872, ADR 0035) into the composed mod: every feature module, over reads answered from
/// the recording, its events raised and its input handed in order. A read the recording has no value for throws to the
/// feature, is counted and named, and the replay goes on; it never invents a value (#1983).</summary>
public static class Replayer
{
    private static readonly HashSet<string> Inputs = new(StringComparer.Ordinal) { "Pad", "Sticks", "Keys", "WindowMessage" };

    // The game's inputs come within seconds of the mod's start (3 s in the recordings of 2026-12-15), so a first one
    // later than this means the window dropped earlier ones.
    private const long MidRunMilliseconds = 30_000;

    // A timer's callback runs on a thread of its own, so the reads it makes can be written after an input the game's
    // thread raised meanwhile: those this soon after the firing are its own too (#1991).
    private const long TimerReadMilliseconds = 1;

    /// <summary>Replays <paramref name="entries"/>.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A replay reports what stopped it rather than throwing.")]
    public static ReplayResult Run(IReadOnlyList<RecordEntry> entries, ReplayOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        options ??= new ReplayOptions();
        entries = ReplayNames.Plain(entries);
        var boundary = new ReplayBoundary
        {
            // Asked on every input read, so a recording with none was made before they were written (#1991).
            WorkedOut = entries.Any(entry => entry.Name == RecordedReads.CursorCalledRead) ? null : RecordedReads.CursorCalledRead,
            Asks = new RecordedAsks(entries),
            // Another build's recording may lack a read this one added: one named nowhere in it, since the reads that
            // leave the window are kept, is taken as unread (#2309). This build's own is held to every read (#1983).
            Recorded = entries.LastOrDefault(entry => entry is { Kind: RecordKind.Header, Name: "mod" })
                .Value is { } header && RecordJson.Read<string>(header) is { Length: > 0 } made && made != options.Build
                ? entries.Where(entry => entry.Kind is RecordKind.Read or RecordKind.Unrecordable)
                    .Select(entry => entry.Name).ToHashSet(StringComparer.Ordinal)
                : null,
        };
        var speech = new Speech(boundary);
        var pressTime = new RecordedTime();
        var stoppable = new StoppableAnnouncer(speech, () => { }, clock: pressTime);
        var saidAfter = new List<int>();
        var unmatched = new Dictionary<string, UnmatchedRead>(StringComparer.Ordinal);
        var filled = new Dictionary<string, int>(StringComparer.Ordinal);
        // Every line the recording says was said, so a stopped replay is compared with the lines it reached. The line the
        // start-up says as the mod loads, with the opt-ins it names, isn't the composed mod's, so no replay says it
        // (ModEntryPoint).
        var live = entries.Select((entry, at) => (entry, at)).Where(item => item.entry.Kind == RecordKind.Spoken)
            .Select(item => (Line: RecordJson.Read<string>(item.entry.Value ?? "\"\"") ?? "", item.at,
                Interrupts: item.entry.Name == RecordedAnnouncer.Interrupting))
            .Where(item => !item.Line.StartsWith(LoadMessage.Loaded, StringComparison.Ordinal)).ToList();
        List<string> recorded = [.. live.Select(item => ReplayNames.StandIn(item.Line))];
        List<int> recordedAt = [.. live.Select(item => item.at)];
        // The kept state's entries are as old as the run; the window starts at the first event or input.
        var midRun = entries.FirstOrDefault(entry => entry.Kind is RecordKind.Event or RecordKind.Input).Milliseconds
            - (entries.Count > 0 ? entries[0].Milliseconds : 0) > MidRunMilliseconds;
        var testing = entries.Any(entry => entry is { Kind: RecordKind.Header, Name: "testing", Value: "true" });
        var modules = options.Modules();
        var present = entries.LastOrDefault(entry => entry is { Kind: RecordKind.Header, Name: RecordedReads.PresentHeader })
            .Value is { } names ? RecordJson.Read<string[]>(names) ?? [] : [];
        var settings = new SettingsReloader(stoppable, SettingCatalogue.From(modules), _ => { }, testing);
        Mod? mod = null;
        var last = entries.Count > 0 ? entries[0].Milliseconds : 0;
        var hasReads = entries.Any(entry => entry is { Kind: RecordKind.Header, Name: RecordedReads.PresentHeader });
        // The mod's clock is the recording's clock reads, where it has them. An older recording's follows the recording's
        // times: its value at the clock header, plus the time since, taken from the entry being raised. Without the
        // header either, a clock read is a read the recording lacks (the boundary has no value for it), so the replay
        // stops on it even if a feature catches the throw, rather than make up a time.
        var clockReads = entries.Any(entry => entry is { Kind: RecordKind.Read, Name: RecordedReads.ClockRead });
        var clockAt = entries.LastOrDefault(entry => entry is { Kind: RecordKind.Header, Name: RecordedReads.ClockHeader });
        long? clockOffset = clockAt.Value is { } started ? RecordJson.Read<long>(started) - clockAt.Milliseconds : null;
        // The mod's timers fire at the recording's timer entries, not by the replay's clock (#1872).
        var timers = new ReplayTimers(() => last);
        // The types whose timers the recording fired; another's is one it can't tell of.
        var timerOwners = entries.Where(entry => entry.Name.StartsWith(RecordedTimers.Prefix, StringComparison.Ordinal))
            .Select(entry => entry.Name[RecordedTimers.Prefix.Length..]).ToHashSet(StringComparer.Ordinal);
        // The mod's archive reads run between entries, never beside them, so a table is there at the same entry each time.
        var background = new FrameScheduler();
        long Clock() => clockOffset is { } offset
            ? offset + last
            : boundary.Read<long>($"{RecordedReads.ClockHeader} header (not recorded)", null, () => 0);
        using var faults = new ReplayFaults();
        for (var i = 0; i < entries.Count; i++)
        {
            faults.At = i;
            var entry = entries[i];
            options.Wait(Math.Max(0, entry.Milliseconds - last));
            last = entry.Milliseconds;
            pressTime.MoveTo(last);
            // The reads an entry's handling made were recorded after it, up to the next entry that is raised, so they
            // are taken before it is raised; what it said or played in between doesn't end them.
            if (Raised(entry))
            {
                FireDue(i);
                boundary.Arrange(ReadsOf(entries, i));
            }
            try
            {
                switch (entry.Kind)
                {
                    case RecordKind.Header:
                        break;
                    case RecordKind.Cue:
                        break;
                    case RecordKind.Unrecordable when !IsRead(entry) && entry.Name is not ("Hold" or "Play" or "Silence"):
                        return Stop($"{entry.Name} (not recorded)", i);
                    case RecordKind.Event or RecordKind.File or RecordKind.Input when !hasReads:
                        return Stop($"{RecordedReads.PresentHeader} header (not recorded)", i);
                    case RecordKind.Settings:
                        Apply(settings, entry);
                        break;
                    case RecordKind.Spoken:
                        break;
                    // Reads before the first raised entry are the state the recording kept; the rest were taken with
                    // their entry, and taking them again changes nothing.
                    case RecordKind.Read:
                        boundary.Set(entry);
                        break;
                    case RecordKind.Unrecordable:
                        boundary.Set(entry);
                        break;
                    default:
                        mod ??= Mod.Compose(
                            modules, Unreachable(options, present, Clock, timers, background), boundary, stoppable,
                            settings, options, () => last, clockReads, timers);
                        mod.Dispatch(entry);
                        break;
                }
                boundary.Handled();
                background.RunPending();
            }
            catch (Exception failed)
            {
                // A feature that threw on a read the recording lacks, or on that throw as its cause, is counted below and
                // the replay goes on; any other throw is the end of what a replay can do, a missing read before it or not.
                boundary.Handled();
                if (Count(i) == 0 || !IsFromAMissingRead(failed))
                {
                    return Stop(
                        (failed as UnrecordedReadException)?.Read ?? $"{entry.Kind} {entry.Name} threw {failed.GetType().Name}", i);
                }
                Mark(i);
                continue;
            }
            Count(i);
            Mark(i);
        }
        return mod is null ? Stop("a recording with nothing to replay: no event or input in it", entries.Count)
            : Result(null, entries.Count);

        // The timers of types the recording has no firing of, fired when due: worked out, so counted as unmatched.
        void FireDue(int at)
        {
            while (timers.NextDue(timerOwners.Contains) is { } due)
            {
                boundary.Lacks($"{RecordedTimers.Prefix}{due.Owner} (not in the recording: fired when due, can be wrong)");
                try
                {
                    due.Run();
                }
                catch (Exception failed) when (IsFromAMissingRead(failed))
                {
                    // Counted below, as a read an entry's handling misses.
                }
                Count(at);
                Mark(at);
            }
        }

        ReplayResult Stop(string on, int at)
        {
            Mark(at);
            return Result(on, at);
        }

        ReplayResult Result(string? stoppedOn, int at) => new(
            Said(), recorded, stoppedOn, at, saidAfter, Unmatched(), recordedAt, midRun,
            [.. speech.Said.Select(line => line.Interrupt)], [.. live.Select(item => item.Interrupts)], faults.Found,
            [.. filled.OrderBy(member => member.Value).Select(member => new FilledMember(member.Key, member.Value))]);

        // The reads the entry's handling asked that the recording has no value for, and the members it lacks.
        int Count(int at)
        {
            foreach (var member in boundary.TakeFilled())
            {
                filled.TryAdd(member, at);
            }
            var asked = boundary.TakeMissing();
            foreach (var read in asked)
            {
                unmatched[read] = unmatched.TryGetValue(read, out var before)
                    ? before with { Count = before.Count + 1 }
                    : new UnmatchedRead(read, at, 1);
            }
            return asked.Count;
        }

        List<UnmatchedRead> Unmatched() => [.. unmatched.Values.OrderBy(read => read.FirstAt)];

        // The lines said since the last entry were said on entry `at`.
        void Mark(int at)
        {
            while (saidAfter.Count < speech.Said.Count)
            {
                saidAfter.Add(at);
            }
        }

        List<string> Said() => [.. speech.Said.Select(RecordedAnnouncer.Text).Select(ReplayNames.StandIn)];
    }

    internal static bool IsFromAMissingRead(Exception failed) => failed is UnrecordedReadException
        || (failed is AggregateException many
            ? many.InnerExceptions.All(IsFromAMissingRead)
            : failed.InnerException is { } inner && IsFromAMissingRead(inner));

    // The reads the handling of the entry at `at` made, split where the live run spoke.
    private static List<IReadOnlyList<RecordEntry>> ReadsOf(IReadOnlyList<RecordEntry> entries, int at)
    {
        List<RecordEntry> stretch = [];
        List<IReadOnlyList<RecordEntry>> stretches = [stretch];
        var timer = entries[at].Name.StartsWith(RecordedTimers.Prefix, StringComparison.Ordinal);
        var overlap = entries[at].Milliseconds + TimerReadMilliseconds;
        for (var next = at + 1; next < entries.Count; next++)
        {
            if (Raised(entries[next]))
            {
                if (timer && entries[next].Milliseconds <= overlap)
                {
                    continue;
                }
                break;
            }
            if (entries[next].Kind == RecordKind.Spoken)
            {
                stretches.Add(stretch = []);
            }
            else if (IsRead(entries[next]))
            {
                stretch.Add(entries[next]);
            }
        }
        return stretches;
    }

    // What the replayed mod says, kept, the boundary told of each line.
    private sealed class Speech(ReplayBoundary boundary) : IAnnouncer
    {
        private readonly List<Announcement> said = [];

        public List<Announcement> Said => said;

        public void Announce(Announcement announcement)
        {
            said.Add(announcement);
            boundary.Spoke();
        }
    }

    // An unrecordable entry is a read unless it names an input or an event; an unrecordable cue is an output, and
    // counts as neither.
    private static bool IsRead(RecordEntry entry) =>
        entry.Kind == RecordKind.Read
        || (entry.Kind == RecordKind.Unrecordable && !Inputs.Contains(entry.Name) && !Events.Contains(entry.Name)
            && !PortCalls.Is(entry) && entry.Name is not ("Hold" or "Play" or "Silence"));

    // Entries the replay raises into the mod, which the reads after them belong to.
    private static bool Raised(RecordEntry entry) =>
        entry.Kind is RecordKind.Event or RecordKind.File or RecordKind.Input or RecordKind.Settings;

    private static readonly HashSet<string> Events = new(StringComparer.Ordinal)
    {
        RecordedEvents.Compiled, RecordedEvents.Requested, RecordedEvents.Shown, RecordedEvents.ChoiceOpened,
        RecordedEvents.SelectOpened, RecordedEvents.Resolved, RecordedEvents.Cursor,
    };

    private static void Apply(SettingsReloader settings, RecordEntry entry)
    {
        var text = entry.Value is null ? null : RecordJson.Read<string>(entry.Value);
        if (entry.Name == nameof(SettingsReloader.Reload))
        {
            settings.Reload(text);
        }
        else
        {
            settings.Load(text);
        }
    }

    // The composed mod and the input frame the input hooks would make over it (InputHooks.Frame,
    // HookServicesBuilder), without the hook layer's opt-in probes.
    private sealed class Mod(ComposedMod composed, InputFrame frame, ReplayBoundary boundary, ReplayTimers timers)
    {
        public static Mod Compose(
            IReadOnlyList<Core.Features.IFeatureModule> modules, GameReads game, ReplayBoundary boundary,
            StoppableAnnouncer stoppable, SettingsReloader settings, ReplayOptions options, Func<long> now,
            bool clockReads, ReplayTimers timers)
        {
            var reads = RecordedReads.Over(game, boundary);
            if (!clockReads)
            {
                reads = reads with { Clock = game.Clock };
            }
            var composed = ModComposition.Compose(
                modules, reads, stoppable, new SilentCuePlayer(), settings, report: null, log: null, options.ModFolder);
            var context = composed.Context;
            // The hook layer reads these two tables from the archive as the mod loads (ModEntryPoint), outside the
            // composition; without the archive they stay empty, as in the game.
            if (options.OpenArchive is { } archive)
            {
                composed.Tutorials.LoadInBackground(archive, _ => { }).GetAwaiter().GetResult();
                context.Find<FieldTablesSource>()?.LoadInBackground(archive, _ => { }).GetAwaiter().GetResult();
            }
            // The hook layer attaches the game window's sender at start (GameWindowProcHook). What it posts is the
            // typed name, never recorded, so a post stops the replay rather than make up whether it went out.
            context.Find<NameEntryCharacters>()?.Attach(_ => throw new UnrecordedReadException("not recorded")
            {
                Read = "NameEntryCharacters.Post (not recorded)",
            });
            var nameEntry = context.Find<NameEntrySpeech>();
            var taps = context.ShoulderHolds.Count == 0
                ? null
                : new ShoulderTaps(
                    // Timed by the recording, not the replay's own clock.
                    context.ShoulderHolds, now,
                    () => ShoulderTapLimits.From(context.Settings.Current),
                    ShoulderTaps.MenuOpen(composed.Screens, composed.Cursors), context.MenuShoulderHolds);
            var frame = new InputFrame(
                new RecordedGameInputState(new NoGameState(), boundary), composed.Screens, context.Controls, nameEntry,
                context.Find<IPadWatcher>(), composed.LastDevice, nameEntry is null ? () => false : nameEntry.OnScreen,
                taps, context.Find<IInputBlock>(), context.Find<NameEntryEnter>());
            return new Mod(composed, frame, boundary, timers);
        }

        public void Dispatch(RecordEntry entry)
        {
            if (PortCalls.Is(entry))
            {
                PortCalls.Raise(composed.Ports, entry, boundary);
                return;
            }
            if (entry.Name.StartsWith(RecordedTimers.Prefix, StringComparison.Ordinal))
            {
                timers.Fire(entry.Name[RecordedTimers.Prefix.Length..]);
                return;
            }
            switch (entry.Name)
            {
                case RecordedEvents.Compiled:
                    composed.Events.Compiled(Payload<MessageFileCompiled>(entry)!);
                    break;
                case RecordedEvents.Requested:
                    composed.Events.Requested(Payload<LineRequested>(entry)!);
                    break;
                case RecordedEvents.Shown:
                    composed.Events.Shown(Payload<LineShown>(entry)!);
                    break;
                case RecordedEvents.ChoiceOpened:
                    composed.Events.ChoiceOpened(Payload<ChoiceRequested>(entry)!);
                    break;
                case RecordedEvents.SelectOpened:
                    composed.Events.SelectOpened(Payload<SelectRequested>(entry)!);
                    break;
                case RecordedEvents.Resolved:
                    composed.Events.Resolved(Payload<SerialResolved>(entry));
                    break;
                case RecordedEvents.Cursor:
                    composed.Cursors.Handled(Payload<CursorInput>(entry)!);
                    break;
                case "Pad":
                    var (pad, buttons, made) = Arguments<(int, int, bool)>(entry);
                    frame.Pad(pad, buttons, made);
                    break;
                case "Sticks":
                    var sticks = Arguments<(int, int, PadSticks, bool)>(entry);
                    frame.Sticks(sticks.Item1, sticks.Item2, sticks.Item3, sticks.Item4);
                    break;
                case "Keys":
                    var keys = Arguments<(int[], bool)>(entry);
                    frame.Keys(keys.Item1, keys.Item2);
                    break;
                case "WindowMessage":
                    frame.PassesWindowMessage(RecordJson.Read<long[]>(entry.Args ?? "[0]")![0]);
                    break;
                default:
                    throw new InvalidDataException($"a {entry.Kind} entry named {entry.Name} that a replay can't raise");
            }
        }

        // An event's payload. One that can't be read back, as an older recording's level-up points (#2008), is counted as
        // a read the recording lacks and the event isn't raised: what it told the mod is never made up.
        private T? Payload<T>(RecordEntry entry) => boundary.ReadBack<T>(entry.Value ?? "null", entry.Name + " event");

        // An input's arguments, held to the same rule.
        private T? Arguments<T>(RecordEntry entry) => boundary.ReadBack<T>(Tuple(entry.Args), entry.Name + " input");

        // A JSON array of arguments as the fields of a value tuple.
        private static string Tuple(string? args)
        {
            using var document = JsonDocument.Parse(args ?? "[]");
            var items = document.RootElement.EnumerateArray().Select((item, i) => $"\"Item{i + 1}\":{item.GetRawText()}");
            return "{" + string.Join(',', items) + "}";
        }
    }

    private sealed class NoGameState : IGameInputState
    {
        public long? DialogueWindow() => throw new InvalidOperationException("a replay reads no game");

        public bool MenusOpen() => throw new InvalidOperationException("a replay reads no game");
    }

    // Game reads a replay never calls, every optional one present as the game's are: the boundary answers each read
    // from the recording. The dev probes' reads stay absent, as they are without their opt-in file.
    private static GameReads Unreachable(
        ReplayOptions options, IReadOnlyCollection<string> present, Func<long> clock, TimeProvider timers,
        TaskScheduler background)
    {
        return new()
        {
            Clock = clock,
            Timers = timers,
            Background = background,
            // The speech backend's state as the recorded run read it (#1872); an older recording has none, and the
            // replay's own speech can't tell.
            Speech = If<ISpeechProgress>(nameof(GameReads.Speech)),
            Names = Unreached<IGameNameMemory>(),
            BattleParty = Unreached<IBattleParty>(),
            BattleUnits = If<IBattleUnits>(nameof(GameReads.BattleUnits)),
            TurnIcons = If<IBattleTurnIcons>(nameof(GameReads.TurnIcons)),
            Purse = If<IBattlePurse>(nameof(GameReads.Purse)),
            FollowerRanks = If<IFollowerRanks>(nameof(GameReads.FollowerRanks)),
            RoyalVirtues = If<IRoyalVirtues>(nameof(GameReads.RoyalVirtues)),
            AreaMap = If<IAreaMap>(nameof(GameReads.AreaMap)),
            // Never this machine's save files: they have moved on since the recording (#1991).
            SaveSlots = Unreached<ISaveSlotHeaders>(),
            MessageLogRows = If<IMessageLogRows>(nameof(GameReads.MessageLogRows)),
            PartyExp = If<IPartyExp>(nameof(GameReads.PartyExp)),
            Calendar = If<IGameCalendar>(nameof(GameReads.Calendar)),
            UnitArchetypes = If<IUnitArchetypes>(nameof(GameReads.UnitArchetypes)),
            PlaythroughProbes = If<Core.Logging.IPlaythroughProbeReads>(nameof(GameReads.PlaythroughProbes)),
            PadMotors = null,
            BattleScene = Unreached<IBattleScene>(),
            Field = _ => Unreached<IFieldReads>(),
            MissionRows = new MissionRows(() => throw new InvalidOperationException("a replay reads no game")),
            GameDevice = () => throw new InvalidOperationException("a replay reads no game"),
            VoiceLanguage = () => throw new InvalidOperationException("a replay reads no game"),
            StoryFlag = _ => throw new InvalidOperationException("a replay reads no game"),
            OpenArchive = options.OpenArchive ?? (() => throw new FileNotFoundException("no archive in this replay")),
        };

        // An optional read, there only when the recorded run had it.
        T? If<T>(string name)
            where T : class => present.Contains(name) ? Unreached<T>() : null;
    }

    private static T Unreached<T>()
        where T : class => System.Reflection.DispatchProxy.Create<T, NoGame>();

    /// <summary>A read interface no replay calls: the boundary answers before it would.</summary>
    public class NoGame : System.Reflection.DispatchProxy
    {
        protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException($"a replay reads no game ({targetMethod?.Name})");
    }
}
