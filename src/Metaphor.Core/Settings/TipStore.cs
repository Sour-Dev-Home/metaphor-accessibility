using Metaphor.Core.Announcements;

namespace Metaphor.Core.Settings;

/// <summary>First-time tips (#1109, ADR 0029): one short sentence, queued and never interrupting, said once and
/// remembered in the settings file as <c>"tipsHeard": ["id", ...]</c>, beside <c>welcomed</c>
/// (<see cref="WelcomeFlag"/>). A tip is marked heard only once spoken in full: Prism has no finished event, only a
/// polling "is speaking" on some backends (<c>docs/raw-sources/prism-is-speaking-2026-11-29.md</c>), so
/// <see cref="Tick"/>, on each input read, asks <see cref="ISpeechProgress"/> at most once per
/// <see cref="PollInterval"/> while a tip is pending. The tip is heard once the backend has been quiet for
/// <see cref="QuietTime"/> after speaking with no cut since the tip was queued; a cut (an interrupting line, a stop, a
/// change of backend) within <see cref="EarlyCut"/> of it starting leaves it unheard (a later cut counts as heard, #1567), so a
/// trigger at least <see cref="RetryAfter"/> after it was queued says it once more
/// (a second cut leaves it for the next run), unless the backend had already been quiet for
/// <see cref="CutGrace"/>, when the tip had finished. The quiet time is there because the backend may read "not
/// speaking" in the gap between two queued lines, such as the screen's line and the tip, and how long that gap is
/// wasn't measured <c>[NEEDS VERIFICATION]</c>. Speech the screen reader cuts on its own, such as NVDA's silence key,
/// isn't a cut the mod sees, so a tip cut that way counts as heard. Where the backend can't tell (JAWS, NVDA without
/// <c>NvdaController3</c>), or a tip waits past <see cref="MaxWait"/> as a stuck "speaking" would, it is heard when
/// queued, as before. A write that fails is still remembered for this run, so the tip doesn't repeat on every trigger;
/// it is said again next launch. A tip is a <see cref="SpeechKind.Help"/> line; one the speech policy drops unsaid,
/// such as by a focus move, is re-armed, unheard, so its next trigger says it (#1385). While the voice hold keeps a tip
/// back (#2490), nothing said counts for it or against it: it is timed from when the hold hands it on. Each tip is a
/// <see cref="SpeechSet"/> of its own, so two waiting tips are said in turn rather than one replacing the other. <see cref="Replay"/> forgets every
/// tip. Safe to call from several threads.</summary>
public sealed class TipStore
{
    /// <summary>How often, at most, a pending tip asks the backend whether it is speaking.</summary>
    public static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(150);

    /// <summary>How long the backend must read "not speaking" in a row before a pending tip counts as finished.</summary>
    public static readonly TimeSpan QuietTime = TimeSpan.FromMilliseconds(600);

    /// <summary>How long the backend must already have read "not speaking" for a cut to find the tip finished rather
    /// than cut off: longer than a gap between queued lines is taken to be <c>[NEEDS VERIFICATION]</c>.</summary>
    public static readonly TimeSpan CutGrace = TimeSpan.FromMilliseconds(300);

    /// <summary>How long a tip stays pending at most before it counts as heard.</summary>
    public static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(30);

    /// <summary>How long a tip must have been heard speaking before a cut counts it as said in part, and so heard;
    /// a cut sooner leaves it to be queued once more (#1567).</summary>
    public static readonly TimeSpan EarlyCut = TimeSpan.FromSeconds(1.5);

    /// <summary>How long after a cut tip was queued it may be queued once more; a second cut leaves it for the next
    /// run, so a tip that triggers every loop doesn't repeat (#1243).</summary>
    public static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(60);

    /// <summary>How a marker's id ends (<see cref="Remember"/>): it says a tip was queued once, not heard, so
    /// <see cref="Replay"/> keeps it.</summary>
    public const string MarkerSuffix = "-started";

    private readonly Func<ModSettings> settings;
    private readonly Func<IReadOnlyList<string>, string, bool> set;
    private readonly ISpeechProgress progress;
    private readonly TimeProvider clock;
    private readonly Lock gate = new();
    private readonly HashSet<string> saidThisRun = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> retryFrom = new(StringComparer.Ordinal);
    private readonly HashSet<string> retried = new(StringComparer.Ordinal);
    private readonly List<Pending> pending = [];
    // Each tip's last queued line, the only one whose drop re-arms it.
    private readonly Dictionary<string, Pending> latest = new(StringComparer.Ordinal);
    private int pendingCount;
    private long lastPoll;

    /// <param name="settings">The settings in force now.</param>
    /// <param name="set">Writes one setting's JSON value at a path, as <see cref="SettingsEditor.Set"/> does; false
    /// when it couldn't.</param>
    /// <param name="progress">What the speech layer tells of its progress; by default nothing, so a tip is heard
    /// when queued.</param>
    /// <param name="clock">Times the poll, the quiet time and the cap.</param>
    public TipStore(
        Func<ModSettings> settings, Func<IReadOnlyList<string>, string, bool> set,
        ISpeechProgress? progress = null, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(set);
        this.settings = settings;
        this.set = set;
        this.progress = progress ?? SpeechProgress.CantTell;
        this.clock = clock ?? TimeProvider.System;
    }

    /// <summary>Says <paramref name="text"/> queued through <paramref name="announcer"/> if the tip
    /// <paramref name="id"/> is still due, and remembers it once heard. False when it was already heard, is pending, was cut
    /// and is not yet due a retry (or has had it), or the text is empty. With <paramref name="inFull"/>, a cut at any
    /// point leaves it unheard, not only one within <see cref="EarlyCut"/>: for a tip whose point comes last.
    /// <paramref name="fits"/> is <see cref="TipLine.Fits"/>, for a tip tied to a screen: when a hold hands the tip on
    /// after the screen closed, it is dropped unheard, for the next trigger (#2490).</summary>
    public bool Say(string id, string? text, IAnnouncer announcer, bool inFull = false, Func<bool>? fits = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(announcer);
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }
        lock (gate)
        {
            if (settings().HasHeardTip(id))
            {
                return false;
            }
            if (!saidThisRun.Add(id))
            {
                // Only a cut tip, once, and not before RetryAfter since it was queued, is said again.
                if (!retryFrom.TryGetValue(id, out var queuedAt)
                    || clock.GetElapsedTime(queuedAt, clock.GetTimestamp()) < RetryAfter)
                {
                    return false;
                }
                retryFrom.Remove(id);
                retried.Add(id);
            }
            // Before the tip is queued, so a cut that lands between the two counts against it.
            var cuts = progress.Cuts;
            var canTell = progress.IsSpeaking() is not null;
            var tip = new Pending(id, cuts, clock.GetTimestamp(), inFull, Mark) { Fits = fits ?? (() => true) };
            latest[id] = tip;
            pending.Add(tip);
            Volatile.Write(ref pendingCount, pending.Count);
            announcer.Announce(new Announcement(text, Interrupt: false)
            {
                Kind = SpeechKind.Help,
                OnDropped = () => Rearm(tip),
                Tip = tip,
                Set = new SpeechSet($"tip {id}"),
            });
            if (!canTell && !tip.Waiting && pending.Remove(tip))
            {
                Volatile.Write(ref pendingCount, pending.Count);
                MarkHeard(id);
            }
            return true;
        }
    }

    // Where the speech stands as a hold hands a tip on. No lock of ours: a hold's thread calls it.
    private (long Cuts, long At) Mark() => (progress.Cuts, clock.GetTimestamp());

    // The speech policy or a hold dropped the tip unsaid (#1385: a focus move drops waiting help): it isn't heard, so the next
    // trigger says it, with no wait and not counted as a retry.
    private void Rearm(Pending tip)
    {
        lock (gate)
        {
            if (tip.Dropped || !latest.TryGetValue(tip.Id, out var last) || last != tip)
            {
                return; // Told already, or a newer queue of the same tip (after a replay) stands for it.
            }
            tip.Dropped = true;
            pending.Remove(tip);
            Volatile.Write(ref pendingCount, pending.Count);
            saidThisRun.Remove(tip.Id);
            retryFrom.Remove(tip.Id);
            if (settings().HasHeardTip(tip.Id))
            {
                // Marked heard when queued, as a backend that can't tell does, or by a poll that read a gap as the end.
                set([ModSettings.TipsHeardKey],
                    ModSettings.TipsJson(settings().HeardTips.Where(heard => heard != tip.Id)));
            }
        }
    }

    /// <summary>One input read: while a tip is pending, asks the backend at most once per <see cref="PollInterval"/>
    /// and marks the tip heard, or forgets it when cut. Costs one read when nothing is pending.</summary>
    public void Tick()
    {
        if (Volatile.Read(ref pendingCount) == 0)
        {
            return;
        }
        lock (gate)
        {
            var now = clock.GetTimestamp();
            if (pending.Count == 0 || clock.GetElapsedTime(lastPoll, now) < PollInterval)
            {
                return;
            }
            lastPoll = now;
            var cuts = progress.Cuts;
            var speaking = progress.IsSpeaking();
            for (var i = pending.Count - 1; i >= 0; i--)
            {
                var tip = pending[i];
                if (tip.Waiting)
                {
                    continue; // Held back: whatever is said or cut now isn't it.
                }
                tip.Restart();
                if (cuts != tip.Cuts)
                {
                    if (tip.SpokeAt is { } last && tip.QuietAt is { } quiet && clock.GetElapsedTime(last, quiet) >= CutGrace)
                    {
                        MarkHeard(tip.Id); // Already quiet a while before the cut: it had finished.
                    }
                    else if (!tip.InFull && tip.StartedAt is { } began && tip.SpokeAt is { } lastSpoke
                        && clock.GetElapsedTime(began, lastSpoke) >= EarlyCut)
                    {
                        MarkHeard(tip.Id); // Said in part for a while: heard, never again (#1567).
                    }
                    else
                    {
                        // Cut off in its first moments: said again once, after RetryAfter; then left for the next
                        // run (#1243).
                        if (!retried.Contains(tip.Id))
                        {
                            retryFrom[tip.Id] = tip.Queued;
                        }
                    }
                }
                else if (speaking is null || clock.GetElapsedTime(tip.Queued, now) >= MaxWait)
                {
                    MarkHeard(tip.Id); // Can't tell any more, or stuck: as before, heard.
                }
                else if (speaking.Value)
                {
                    tip.StartedAt ??= now;
                    tip.SpokeAt = now;
                    tip.QuietAt = null;
                    continue;
                }
                else if (tip.SpokeAt is not { } spoke || clock.GetElapsedTime(spoke, now) < QuietTime)
                {
                    tip.QuietAt = tip.SpokeAt is null ? null : now;
                    continue; // Not started yet, or perhaps the gap before the next queued line.
                }
                else
                {
                    MarkHeard(tip.Id);
                }
                pending.RemoveAt(i);
            }
            Volatile.Write(ref pendingCount, pending.Count);
        }
    }

    /// <summary>Forgets every tip, so each is said again at its trigger (the settings menu's "Replay tips"); a marker
    /// (<see cref="MarkerSuffix"/>) stays, and so does what's new (<see cref="WhatsNewFile.IdPrefix"/>, #2078): it
    /// says what changed in one version, which a replayed tip would say again at every launch. False when the file couldn't be written.</summary>
    public bool Replay()
    {
        lock (gate)
        {
            saidThisRun.Clear();
            retryFrom.Clear();
            retried.Clear();
            pending.Clear();
            Volatile.Write(ref pendingCount, 0);
            return set([ModSettings.TipsHeardKey], ModSettings.TipsJson(
                settings().HeardTips.Where(id => id.EndsWith(MarkerSuffix, StringComparison.Ordinal)
                    || id.StartsWith(WhatsNewFile.IdPrefix, StringComparison.Ordinal))));
        }
    }

    /// <summary>Writes <paramref name="id"/> to the tips heard now, for a marker that is no spoken tip (the welcome's
    /// "queued once"); its id ends in <see cref="MarkerSuffix"/>, so <see cref="Replay"/> keeps it.</summary>
    public void Remember(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        lock (gate)
        {
            if (!settings().HasHeardTip(id))
            {
                MarkHeard(id);
            }
        }
    }

    /// <summary>Forgets that <paramref name="id"/> was heard, so it is said again at its next trigger (the welcome,
    /// when the player resets <c>welcomed</c>).</summary>
    public void Forget(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        lock (gate)
        {
            saidThisRun.Remove(id);
            retryFrom.Remove(id);
            retried.Remove(id);
            if (settings().HasHeardTip(id))
            {
                set([ModSettings.TipsHeardKey], ModSettings.TipsJson(settings().HeardTips.Where(heard => heard != id)));
            }
        }
    }

    // A failed write is said again next launch; saidThisRun keeps this run from repeating it.
    private void MarkHeard(string id) =>
        set([ModSettings.TipsHeardKey], ModSettings.TipsJson(settings().HeardTips.Append(id)));

    /// <summary>A tip queued and not yet heard: the cuts when it was queued, or when a hold handed it on, when, and the
    /// last poll that read "speaking".</summary>
    private sealed class Pending(string id, long cuts, long queued, bool inFull, Func<(long Cuts, long At)> mark) : TipLine
    {
        private (long Cuts, long At) released;
        private volatile bool restart;
        private volatile bool waiting;

        /// <summary>Whether a hold keeps it back.</summary>
        public bool Waiting => waiting;

        public string Id { get; } = id;
        public long Cuts { get; private set; } = cuts;
        public long Queued { get; private set; } = queued;
        public bool InFull { get; } = inFull;
        public long? StartedAt { get; set; }
        public long? SpokeAt { get; set; }
        public long? QuietAt { get; set; }
        public bool Dropped { get; set; }

        public override void Held() => waiting = true;

        public override void Released()
        {
            released = mark();
            restart = true;
            waiting = false; // Last: whoever reads it false reads the rest.
        }

        /// <summary>Times the tip from when a hold handed it on, once, if one did.</summary>
        public void Restart()
        {
            if (restart)
            {
                restart = false;
                (Cuts, Queued) = released;
            }
        }
    }
}
