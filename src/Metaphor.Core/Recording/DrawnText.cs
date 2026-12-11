using System.Globalization;

namespace Metaphor.Core.Recording;

/// <summary>The text the game draws, recorded in dev mode (#1916): the opt-in UI text pane hook hands each pane's text
/// here, and it is written as the read <see cref="Read"/> keyed by the pane's address, so the recorder writes it only
/// when it changes, a rolling window keeps each pane's last text in its kept state, and a replay answers it like any
/// read. A pane that stops being drawn is written as null, so a null read means the pane shows no text the recording
/// knows. The screen-against-speech diff (<c>Metaphor.Replay diff</c>) reads it. The text is the game's: it stays in
/// raw recordings, which never leave the maintainer's machine (ADR 0035). Safe to call from any thread.</summary>
public sealed class DrawnText
{
    /// <summary>The read's name; its one argument is the pane's address in hex.</summary>
    public const string Read = "Screen.Text";

    /// <summary>How often a pane whose draw state hasn't changed has its text looked at again, in milliseconds: a
    /// number on a detail pane can change with no change to how the pane is drawn.</summary>
    public const long RecheckMs = 250;

    /// <summary>How long a pane goes undrawn before it is written as gone, in milliseconds. The hook sees each draw but
    /// no frame that skips a pane, so the panes are swept for it on a draw of any pane, at most this often: a pane is
    /// written as gone between <see cref="GoneMs"/> and twice that after its last draw, or at the next draw of any
    /// pane if none is drawn by then.</summary>
    public const long GoneMs = 500;

    // The most panes remembered; past it the times are forgotten and every pane is due again, as ChangeGate does.
    private const int MaxPanes = 4096;

    private readonly IRecorder recorder;
    private readonly Lock gate = new();
    private readonly Dictionary<long, long> lastProbe = [];
    private readonly Dictionary<long, long> lastSeen = [];
    private long? lastSweep;

    private DrawnText(IRecorder recorder) => this.recorder = recorder;

    /// <summary>A recorder of drawn text into <paramref name="recorder"/>, or null when it keeps nothing (dev mode off),
    /// so the hook probes nothing for it.</summary>
    public static DrawnText? For(IRecorder recorder)
    {
        ArgumentNullException.ThrowIfNull(recorder);
        return recorder.IsOn ? new DrawnText(recorder) : null;
    }

    /// <summary>The read's arguments for <paramref name="pane"/>.</summary>
    public static string Args(long pane) => RecordJson.Args("0x" + pane.ToString("x", CultureInfo.InvariantCulture));

    /// <summary>Whether <paramref name="pane"/>, drawn now, should have its text looked at: its draw state changed, it
    /// was gone, or <see cref="RecheckMs"/> passed since it was last looked at. A true answer starts the wait again.
    /// The hook calls it on every draw, so it also writes as gone (a null text) each pane not drawn for
    /// <see cref="GoneMs"/>.</summary>
    public bool Due(long pane, bool stateChanged, long nowMs)
    {
        List<long> gone = [];
        bool due;
        lock (gate)
        {
            if (lastSeen.Count >= MaxPanes)
            {
                lastProbe.Clear();
                lastSeen.Clear();
            }
            lastSeen[pane] = nowMs;
            due = stateChanged || !lastProbe.TryGetValue(pane, out var last) || nowMs - last >= RecheckMs;
            if (due)
            {
                lastProbe[pane] = nowMs;
            }
            if (lastSweep is not { } swept || nowMs - swept >= GoneMs)
            {
                lastSweep = nowMs;
                gone.AddRange(lastSeen.Where(seen => nowMs - seen.Value >= GoneMs).Select(seen => seen.Key));
                foreach (var undrawn in gone)
                {
                    // Forgotten, so its next draw is due and writes its text again.
                    lastSeen.Remove(undrawn);
                    lastProbe.Remove(undrawn);
                }
            }
        }
        foreach (var undrawn in gone)
        {
            Drawn(undrawn, null);
        }
        return due;
    }

    /// <summary>Records <paramref name="text"/> as <paramref name="pane"/>'s, or null for a pane whose text wasn't
    /// found or that stopped being drawn.</summary>
    public void Drawn(long pane, string? text) => recorder.Read(Read, Args(pane), text);
}
