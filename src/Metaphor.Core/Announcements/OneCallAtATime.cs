namespace Metaphor.Core.Announcements;

/// <summary>Lets one call into the speech library run at a time (#1334): the speaking thread's, a probe's, and the
/// paced voice's poll. Whether Prism and the readers behind it are thread-safe is <c>[NEEDS VERIFICATION]</c>, so they
/// are treated as unsafe. A probe looking for a screen reader waits as long as it must; a call on a backend waits at
/// most <see cref="Wait"/>, so a stuck probe can't hold up the game, and then gives up with <see cref="Busy"/>.
/// </summary>
public sealed class OneCallAtATime(TimeProvider clock)
{
    /// <summary>How long a call on a backend waits for the one in flight before giving up.</summary>
    public static readonly TimeSpan Wait = TimeSpan.FromMilliseconds(250);

    /// <summary>What a call on a backend returns when it gave up waiting: not a <c>PrismError</c>, which are all 0 or
    /// more.</summary>
    public const int Busy = -1;

    private readonly Lock calls = new();
    private readonly Lock state = new();
    private long? started;

    /// <summary>How long the call in flight has been running, or null when none is.</summary>
    public TimeSpan? InFlightFor
    {
        get
        {
            lock (state)
            {
                return started is { } at ? clock.GetElapsedTime(at) : null;
            }
        }
    }

    /// <summary>The backend, with every call taking its turn; null stays null.</summary>
    public ISpeechBackend? Wrap(ISpeechBackend? backend) => backend is null ? null : new Turned(backend, this);

    /// <summary>Runs a probe's search in its turn, waiting as long as it must, and wraps what it found.</summary>
    public ISpeechBackend? Find(Func<ISpeechBackend?> find)
    {
        ArgumentNullException.ThrowIfNull(find);
        calls.Enter();
        return Wrap(InTurn(find));
    }

    /// <summary>Runs <paramref name="call"/> in its turn, or returns <paramref name="busy"/> after <see cref="Wait"/>;
    /// at once if the call in flight has already run longer than that, so a stuck one doesn't stall every line.
    /// </summary>
    private T Run<T>(Func<T> call, T busy) =>
        calls.TryEnter(InFlightFor > Wait ? TimeSpan.Zero : Wait) ? InTurn(call) : busy;

    /// <summary>Runs <paramref name="call"/>, the turn already taken, and gives the turn back.</summary>
    private T InTurn<T>(Func<T> call)
    {
        try
        {
            lock (state)
            {
                started = clock.GetTimestamp();
            }
            return call();
        }
        finally
        {
            lock (state)
            {
                started = null;
            }
            calls.Exit();
        }
    }

    private sealed class Turned(ISpeechBackend inner, OneCallAtATime turns) : ISpeechBackend
    {
        public string Name => inner.Name;

        public int Output(string text, bool interrupt) => turns.Run(() => inner.Output(text, interrupt), Busy);

        public int Speak(string text, bool interrupt) => turns.Run(() => inner.Speak(text, interrupt), Busy);

        public int StopSpeaking() => turns.Run(inner.StopSpeaking, Busy);

        public bool? IsSpeaking() => turns.Run(inner.IsSpeaking, null);

        /// <summary>Frees it in its turn; one still waiting after <see cref="Wait"/> is left open, as freeing it
        /// alongside a stuck call could do worse.</summary>
        public void Dispose() => turns.Run(() =>
        {
            inner.Dispose();
            return 0;
        }, Busy);
    }
}
