using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Core.Announcements;

/// <summary>Judges each probe's answer for <see cref="SwitchingAnnouncer"/>, logs it, and words the spoken notice of a
/// move (#1331). A reader that failed a line is left only when two probes in a row, <see cref="Confirmations"/>, find no
/// screen reader: on 2026-12-01d one failed interrupting line and one probe 21 ms later moved NVDA's player to OneCore
/// while NVDA kept running. A failed line's status can't tell NVDA gone from braille failing after the speech
/// (<c>docs/raw-sources/prism-backend-redetection-2026-11-20.md</c>), so a reader that still answers keeps the line as
/// said. Not thread-safe: the announcer calls it under its lock.</summary>
public sealed class SpeechMoves
{
    /// <summary>How many probes in a row must find no screen reader before the one in use counts as gone.</summary>
    public const int Confirmations = 2;

    /// <summary>The notice of a move to the Windows voice.</summary>
    public const string ToWindowsVoice = "Speech moved to the Windows voice";

    private const string NoReader = "no screen reader";

    private readonly Action<string> log;
    private int failures;
    private string? lastFailure;
    private int misses;
    private string? lastAnswer;
    private string? lastLoggedFailure;
    private string? lastReader;

    /// <param name="log">Where each probe's answer goes; a throw is ignored.</param>
    /// <param name="reader">The screen reader in use at load, or null.</param>
    public SpeechMoves(Action<string> log, string? reader)
    {
        this.log = log;
        lastReader = reader;
    }

    /// <summary>Whether a move is said aloud on the backend moved to: the setting, read at each move.</summary>
    public Func<bool> SaysMoves { get; set; } = () => true;

    /// <summary>True while a probe found no screen reader and the one in use hasn't yet been confirmed gone.</summary>
    public bool Unconfirmed => misses > 0;

    /// <summary>Records what <paramref name="call"/> on <paramref name="backend"/> returned and says whether the line
    /// was said. A failure is kept for the next probe's log line; a line said shows the backend answers, so a missed
    /// probe is forgotten.</summary>
    public bool Result(string backend, string call, int status)
    {
        if (status != 0)
        {
            failures++;
            lastFailure = $"{backend} {call} returned {status}";
            return false;
        }
        misses = 0;
        return true;
    }

    /// <summary>Logs a probe's answer and says whether to act on it: move to <paramref name="found"/>, or, on a reader
    /// that is confirmed gone, to the fallback. An answer is logged when it or the last failed call changes, or when it
    /// finds the reader in use gone, so a long stay on the fallback or a braille display failing every line doesn't
    /// fill the log.</summary>
    /// <param name="onReader">Whether a screen reader is in use.</param>
    /// <param name="current">The name of the backend in use, for the log.</param>
    /// <param name="found">The name of the screen reader the probe started, or null.</param>
    public bool Acts(bool onReader, string? current, string? found)
    {
        var answer = found ?? NoReader;
        var line = $"probe: {answer}";
        if (failures > 0)
        {
            line += $" after {failures} failed line{(failures == 1 ? "" : "s")} ({lastFailure})";
        }
        var acts = found is not null || !onReader || ++misses >= Confirmations;
        if (!acts)
        {
            line += $"; keeping {current} until a second probe";
        }
        var failure = failures > 0 ? lastFailure : null;
        if ((onReader && found is null) || answer != lastAnswer || (failure is not null && failure != lastLoggedFailure))
        {
            Write(line);
        }
        failures = 0;
        lastAnswer = answer;
        lastLoggedFailure = failure ?? lastLoggedFailure;
        if (acts)
        {
            misses = 0;
        }
        return acts && (found is not null || onReader);
    }

    /// <summary>The notice for a move to <paramref name="next"/>, or null when there is none to say or the setting is
    /// off. A move to a reader used before says it is back. Called once per change of backend name.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A broken setting read must not stop the move.")]
    public Announcement? Notice(ISpeechBackend? next, bool isFallback)
    {
        lastLoggedFailure = null; // A failure on the new backend is news.
        if (next is null)
        {
            return null;
        }
        var back = next.Name == lastReader;
        if (!isFallback)
        {
            lastReader = next.Name;
        }
        bool says;
        try
        {
            says = SaysMoves();
        }
        catch (Exception)
        {
            says = true;
        }
        if (!says)
        {
            return null;
        }
        var text = isFallback ? ToWindowsVoice : back ? $"Speech is back on {next.Name}" : $"Speech moved to {next.Name}";
        return new Announcement(text, Interrupt: false);
    }

    /// <summary>Stops <paramref name="previous"/>'s voice on a move to <paramref name="next"/>, and logs it (#1413), so
    /// a cut line can be traced. Never throws.</summary>
    public void Silence(ISpeechBackend previous, string? next)
    {
        ArgumentNullException.ThrowIfNull(previous);
        BackendRelease.Silence(previous);
        Write($"stop: backend switch, {previous.Name} to {next}");
    }

    [SuppressMessage("Design", "CA1031", Justification = "A log failing must not change what speech does.")]
    private void Write(string line)
    {
        try
        {
            log(line);
        }
        catch (Exception)
        {
            // The probe's answer still counts.
        }
    }
}
