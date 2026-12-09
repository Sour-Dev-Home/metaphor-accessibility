using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>What the report message hook calls on <see cref="CornerAdvice"/>: a port the recording decorates (#1872).
/// </summary>
public interface ICornerAdvice
{
    /// <inheritdoc cref="CornerAdvice.Wanted"/>
    Func<bool> Wanted { get; }

    /// <inheritdoc cref="CornerAdvice.Opened"/>
    void Opened(string? label, string? labelHash);
}

/// <summary>Says the top-left corner advice (#587): Gallica's, and the party's corner lines, as the game opens each
/// one, with the speaker's name, queued so it never cuts a line; a voiced line follows the "Voiced lines" setting
/// (#1245). The hook layer hands it each open's key, a label or the
/// label's 16-byte hash, and the text comes from the compiled report file in the <see cref="IMessageLookup"/>.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): every corner line is a <c>message/report/*.msg</c> entry, opened
/// through <c>0xf81cd0</c>, whose key is a label or a 16-byte label hash
/// (docs/findings/corner-advice-report-message-open-static.md). That the hash is the label's MD5, and that the other
/// kind's key is the label's name, are [NEEDS VERIFICATION]: a miss is logged with its key. The game queues a line and
/// shows it later, so a line opened outside free roam waits for free roam (rule 19), up to
/// <see cref="HoldMilliseconds"/>, checked on each input read.</remarks>
[FeatureSetting<FieldFeature>(FieldFeature.CornerAdvice)]
public sealed class CornerAdvice : IInputControls, ICornerAdvice
{
    /// <summary>How long a line opened outside free roam waits for it before it is dropped.</summary>
    public const long HoldMilliseconds = 10_000;

    /// <summary>Two opens this close, in milliseconds, are one event when they are the same label, or a scripted
    /// <c>MES_</c> line and a party <c>Dpv_PC_</c> bark: the second is not said (#926). Two scripted lines with
    /// different labels are an exchange and both are said (#1325).</summary>
    public const long SameEventMilliseconds = 5;

    // A few lines at most queue in the game's corner at once; more waiting means free roam is long gone.
    private const int MostHeld = 4;

    private readonly IMessageLookup messages;
    private readonly TextCleaner cleaner;
    private readonly IAnnouncer announcer;
    private readonly FreeRoamGate gate;
    private readonly Func<long> milliseconds;
    private readonly Action<string>? log;
    private readonly Queue<(long At, string Line)> held = new();
    private readonly Lock heldGate = new();
    private long? lastTaken;
    private string? lastLabel;

    /// <param name="messages">The compiled message files, report files among them.</param>
    /// <param name="cleaner">Cleans the line and the name for speech.</param>
    /// <param name="announcer">Where a line is said, behind its setting.</param>
    /// <param name="gate">The free-roam gate (rule 19).</param>
    /// <param name="milliseconds">The clock.</param>
    /// <param name="log">The dev-mode log, or null.</param>
    public CornerAdvice(
        IMessageLookup messages, TextCleaner cleaner, IAnnouncer announcer, FreeRoamGate gate, Func<long> milliseconds,
        Action<string>? log = null)
    {
        this.messages = messages ?? throw new ArgumentNullException(nameof(messages));
        this.cleaner = cleaner ?? throw new ArgumentNullException(nameof(cleaner));
        this.announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
        this.gate = gate ?? throw new ArgumentNullException(nameof(gate));
        this.milliseconds = milliseconds ?? throw new ArgumentNullException(nameof(milliseconds));
        this.log = log;
    }

    /// <summary>Whether the hook should read an open's key: the setting, which the module sets. Always, when unset.
    /// </summary>
    public Func<bool> Wanted { get; init; } = () => true;

    /// <summary>The "Voiced lines" mode now, read on every line. The full line, when unset.</summary>
    public Func<VoicedLinesMode> VoicedLines { get; init; } = () => VoicedLinesMode.FullLine;

    /// <summary>The game's voice language now, which settles <see cref="VoicedLinesMode.Auto"/>.</summary>
    public Func<VoiceLanguage> VoiceLanguage { get; init; } = () => Core.Settings.VoiceLanguage.Unknown;

    /// <summary>The game opened a report line by its <paramref name="label"/> or by its label's hash,
    /// <paramref name="labelHash"/> as 32 hex digits; either may be null. Said now in free roam, else held.</summary>
    public void Opened(string? label, string? labelHash)
    {
        var message = label is not null ? messages.Find(label)
            : labelHash is not null ? messages.FindByLabelHash(labelHash) : null;
        if (message is null)
        {
            log?.Invoke($"corner advice: no message for {(label is not null ? "label " + label : "hash " + labelHash)}");
            return;
        }
        log?.Invoke($"corner advice: matched label {message.Label}");
        if (SameEvent(message.Label))
        {
            log?.Invoke($"corner advice: {message.Label} is the same line as the one before, not said");
            return;
        }
        var text = cleaner.Clean(message.Text);
        if (text.Length == 0)
        {
            return;
        }
        var name = cleaner.Clean(message.Speaker ?? "");
        var line = Spoken(message, name, text);
        if (line is null)
        {
            log?.Invoke($"corner advice: {message.Label} is voiced, not said");
            return;
        }
        if (gate.Open())
        {
            Say(line);
            return;
        }
        lock (heldGate)
        {
            if (held.Count == MostHeld)
            {
                held.Dequeue();
            }
            held.Enqueue((milliseconds(), line));
        }
    }

    /// <summary>Says the held lines once free roam is back; hands the buttons on unchanged.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        SayHeld();
        return buttons;
    }

    /// <summary>Says the held lines once free roam is back; hands the keys on unchanged.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        SayHeld();
        return keys;
    }

    // One event can open a scripted line and a party bark a millisecond apart (#926, 17 pairs, MES_ first each time;
    // the other order is [NEEDS VERIFICATION], treated the same), and can open the same line twice: only the first is
    // said. Two different scripted labels are an exchange (#1325: talk_01_1 then talk_01_2, 1 ms apart) and both are
    // said. Compares with the last line taken, not the last one dropped.
    // A party bark, as opposed to a scripted MES_ line.
    private static bool IsBark(string label) => label.StartsWith("Dpv_PC_", StringComparison.Ordinal);

    private bool SameEvent(string label)
    {
        var now = milliseconds();
        lock (heldGate)
        {
            var close = lastTaken is { } at && now - at >= 0 && now - at <= SameEventMilliseconds;
            var same = close && lastLabel is { } last && (last == label || IsBark(last) != IsBark(label));
            if (!same)
            {
                lastTaken = now;
                lastLabel = label;
            }
            return same;
        }
    }

    private void SayHeld()
    {
        List<string> due;
        lock (heldGate)
        {
            if (held.Count == 0 || !gate.Open())
            {
                return;
            }
            var now = milliseconds();
            due = [.. held.Where(entry => now - entry.At <= HoldMilliseconds).Select(entry => entry.Line)];
            held.Clear();
        }
        foreach (var line in due)
        {
            Say(line);
        }
    }

    // A voiced bark follows the "Voiced lines" setting as dialogue does (#1245, maintainer's decision 2026-12-01): voiced
    // means a full-reading VOICE clip in the message (VoiceClips, #551). Build 548ddc95… (Steam build 18330018): the
    // maintainer's 2026-12-01 Debug message-log (grep only) prints the compiled report entry @Dpv_PC_Stroll_found_03,
    // Strohl's "We've been spotted!", with <VOICE "v_du_Dpv_PC_Stroll_found_03_c002">, matched at 923072 ms. Auto skips it for English voice so the voice plays, and reads it in full for
    // any other voice, as dialogue reads a Japanese-voiced line. Null when nothing is said.
    private string? Spoken(GameMessage message, string name, string text)
    {
        var full = name.Length == 0 ? text : $"{name}: {text}";
        if (!VoiceClips.ReadsTheWholeLine(message.Text))
        {
            return full;
        }
        var mode = VoicedLines();
        if (mode == VoicedLinesMode.Auto)
        {
            mode = VoiceLanguage() == Core.Settings.VoiceLanguage.English ? VoicedLinesMode.Nothing
                : VoicedLinesMode.FullLine;
        }
        return mode switch
        {
            VoicedLinesMode.Nothing => null,
            VoicedLinesMode.NameOnly => name.Length == 0 ? null : name,
            _ => full,
        };
    }

    private void Say(string line) => announcer.Announce(new Announcement(line, Interrupt: false));
}
