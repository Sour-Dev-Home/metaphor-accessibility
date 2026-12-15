using System.Diagnostics.CodeAnalysis;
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

namespace Metaphor.Replay;

/// <summary>How a replay runs.</summary>
public sealed record ReplayOptions
{
    /// <summary>The folder the modules read their data files from: a deployed mod's, or none.</summary>
    public string ModFolder { get; init; } = Path.Combine(Path.GetTempPath(), "metaphor-replay-no-mod-folder");

    /// <summary>Opens the game's archive, when the replay has one; without it, a feature that opens it gets a
    /// <see cref="FileNotFoundException"/>, as it would without the file.</summary>
    public Func<Stream>? OpenArchive { get; init; }

    /// <summary>Waits the given milliseconds between entries, for features that time themselves by the clock; none by
    /// default, so the replay runs as fast as it can.</summary>
    public Action<long> Wait { get; init; } = _ => { };

    /// <summary>The feature modules to compose: every one the mod has, unless a test adds its own.</summary>
    public Func<IReadOnlyList<Core.Features.IFeatureModule>> Modules { get; init; } = FeatureModules.Create;
}

/// <summary>What a replay did: what the mod said, what the recording says it said, and where it stopped.</summary>
/// <param name="Said">Each line the replayed mod said, as a recording keeps it.</param>
/// <param name="Recorded">Each line the recording says was said.</param>
/// <param name="StoppedOn">The entry the replay could not go past, or null when it ran to the end. A read the
/// recording lacks doesn't stop it; it is in <paramref name="Unmatched"/> (#1983).</param>
/// <param name="StoppedAt">The index of the entry it stopped at, or the entry count.</param>
/// <param name="SaidAfter">For each line in <paramref name="Said"/>, the index of the entry it was said on, for the
/// screen-against-speech diff of a replay (#1916); null when not known.</param>
/// <param name="Unmatched">Each read the recording has no value for, with where it was first asked and how many
/// times (#1983); a replay with any is not proven.</param>
public sealed record ReplayResult(
    IReadOnlyList<string> Said, IReadOnlyList<string> Recorded, string? StoppedOn, int StoppedAt,
    IReadOnlyList<int>? SaidAfter = null, IReadOnlyList<UnmatchedRead>? Unmatched = null)
{
    /// <summary>How many times a read had no value in the recording, repeats included.</summary>
    public int UnmatchedCount => Unmatched?.Sum(read => read.Count) ?? 0;
}

/// <summary>A read the replayed mod made that the recording has no value for (#1983): the replay can't know what the
/// game gave the mod there, so what the mod did next is unproven. It threw to the feature and the replay went on.</summary>
/// <param name="Read">The read and its arguments, as the recording names them.</param>
/// <param name="FirstAt">The index of the entry whose handling asked first.</param>
/// <param name="Count">How many times it was asked.</param>
public sealed record UnmatchedRead(string Read, int FirstAt, int Count);

/// <summary>Feeds a recording (#1872, ADR 0035) into the composed mod: every feature module, over reads answered from
/// the recording, its events raised and its input handed in order. A read the recording has no value for throws to the
/// feature, is counted and named, and the replay goes on; it never invents a value (#1983).</summary>
public static class Replayer
{
    private static readonly HashSet<string> Inputs = new(StringComparer.Ordinal) { "Pad", "Sticks", "Keys", "WindowMessage" };

    /// <summary>Replays <paramref name="entries"/>.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A replay reports what stopped it rather than throwing.")]
    public static ReplayResult Run(IReadOnlyList<RecordEntry> entries, ReplayOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        options ??= new ReplayOptions();
        var boundary = new ReplayBoundary();
        var speech = new RecordingAnnouncer();
        var stoppable = new StoppableAnnouncer(speech, () => { });
        var saidAfter = new List<int>();
        var unmatched = new Dictionary<string, UnmatchedRead>(StringComparer.Ordinal);
        // Every line the recording says was said, so a stopped replay is compared with the lines it reached. The line the
        // start-up says as the mod loads isn't the composed mod's, so no replay says it (ModEntryPoint).
        List<string> recorded = [.. entries.Where(entry => entry.Kind == RecordKind.Spoken)
            .Select(entry => RecordJson.Read<string>(entry.Value ?? "\"\"") ?? "")
            .Where(line => line != LoadMessage.Loaded)];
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
        long Clock() => clockOffset is { } offset
            ? offset + last
            : boundary.Read<long>($"{RecordedReads.ClockHeader} header (not recorded)", null, () => 0);
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            options.Wait(Math.Max(0, entry.Milliseconds - last));
            last = entry.Milliseconds;
            // The reads an entry's handling made were recorded after it, up to the next entry that is raised, so they
            // are taken before it is raised; what it said or played in between doesn't end them.
            if (Raised(entry))
            {
                for (var next = i + 1; next < entries.Count && !Raised(entries[next]); next++)
                {
                    if (IsRead(entries[next]))
                    {
                        boundary.Set(entries[next]);
                    }
                }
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
                    case RecordKind.Read:
                        boundary.Set(entry);
                        break;
                    case RecordKind.Unrecordable:
                        boundary.Set(entry);
                        break;
                    default:
                        mod ??= Mod.Compose(
                            modules, Unreachable(options, present, Clock, timers), boundary, stoppable, settings, options,
                            () => last, clockReads, timers);
                        mod.Dispatch(entry);
                        break;
                }
            }
            catch (Exception failed)
            {
                // A feature that threw on a read the recording lacks (or threw on it as something else) is counted
                // below and the replay goes on; any other throw is the end of what a replay can do.
                if (Count(i) == 0)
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
        return new ReplayResult(Said(), recorded, null, entries.Count, saidAfter, Unmatched());

        ReplayResult Stop(string on, int at)
        {
            Mark(at);
            return new(Said(), recorded, on, at, saidAfter, Unmatched());
        }

        // The reads the entry's handling asked that the recording has no value for.
        int Count(int at)
        {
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

        List<string> Said() => [.. speech.Said.Select(RecordedAnnouncer.Text)];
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
                    ShoulderTaps.MenuOpen(composed.Screens, composed.Cursors));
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
            var value = entry.Value ?? "null";
            switch (entry.Name)
            {
                case RecordedEvents.Compiled:
                    composed.Events.Compiled(RecordJson.Read<MessageFileCompiled>(value)!);
                    break;
                case RecordedEvents.Requested:
                    composed.Events.Requested(RecordJson.Read<LineRequested>(value)!);
                    break;
                case RecordedEvents.Shown:
                    composed.Events.Shown(RecordJson.Read<LineShown>(value)!);
                    break;
                case RecordedEvents.ChoiceOpened:
                    composed.Events.ChoiceOpened(RecordJson.Read<ChoiceRequested>(value)!);
                    break;
                case RecordedEvents.SelectOpened:
                    composed.Events.SelectOpened(RecordJson.Read<SelectRequested>(value)!);
                    break;
                case RecordedEvents.Resolved:
                    composed.Events.Resolved(RecordJson.Read<SerialResolved>(value));
                    break;
                case RecordedEvents.Cursor:
                    composed.Cursors.Handled(RecordJson.Read<CursorInput>(value)!);
                    break;
                case "Pad":
                    var (pad, buttons, made) = RecordJson.Read<(int, int, bool)>(Tuple(entry.Args));
                    frame.Pad(pad, buttons, made);
                    break;
                case "Sticks":
                    var sticks = RecordJson.Read<(int, int, PadSticks, bool)>(Tuple(entry.Args));
                    frame.Sticks(sticks.Item1, sticks.Item2, sticks.Item3, sticks.Item4);
                    break;
                case "Keys":
                    var keys = RecordJson.Read<(int[], bool)>(Tuple(entry.Args));
                    frame.Keys(keys.Item1, keys.Item2);
                    break;
                case "WindowMessage":
                    frame.PassesWindowMessage(RecordJson.Read<long[]>(entry.Args ?? "[0]")![0]);
                    break;
                default:
                    throw new InvalidDataException($"a {entry.Kind} entry named {entry.Name} that a replay can't raise");
            }
        }

        // A JSON array of arguments as the fields of a value tuple.
        private static string Tuple(string? args)
        {
            using var document = System.Text.Json.JsonDocument.Parse(args ?? "[]");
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
        ReplayOptions options, IReadOnlyCollection<string> present, Func<long> clock, TimeProvider timers)
    {
        return new()
        {
            Clock = clock,
            Timers = timers,
            // The speech backend's state as the recorded run read it (#1872); an older recording has none, and the
            // replay's own speech can't tell.
            Speech = If<ISpeechProgress>(nameof(GameReads.Speech)),
            Names = Unreached<IGameNameMemory>(),
            BattleParty = Unreached<IBattleParty>(),
            BattleUnits = If<IBattleUnits>(nameof(GameReads.BattleUnits)),
            TurnIcons = If<IBattleTurnIcons>(nameof(GameReads.TurnIcons)),
            Purse = If<IBattlePurse>(nameof(GameReads.Purse)),
            FollowerRanks = If<IFollowerRanks>(nameof(GameReads.FollowerRanks)),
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
