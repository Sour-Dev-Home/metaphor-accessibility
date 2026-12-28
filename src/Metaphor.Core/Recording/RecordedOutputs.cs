using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;

namespace Metaphor.Core.Recording;

/// <summary>Records each announcement that reaches the speech backend (#1872), then passes it on. A private one (the
/// name the player types, #585) is recorded by its length only, as the transcript does.</summary>
public sealed class RecordedAnnouncer(IAnnouncer inner, IRecorder recorder) : IAnnouncer
{
    /// <summary>The entry name of an announcement that interrupts.</summary>
    public const string Interrupting = "interrupting";

    /// <summary>The entry name of an announcement that queues.</summary>
    public const string Queued = "queued";

    /// <summary>The text a recording keeps for <paramref name="announcement"/>.</summary>
    public static string Text(Announcement announcement)
    {
        ArgumentNullException.ThrowIfNull(announcement);
        return announcement.Private ? TranscriptAnnouncer.PrivateLine(announcement.Text.Length) : announcement.Text;
    }

    /// <inheritdoc/>
    public void Announce(Announcement announcement)
    {
        ArgumentNullException.ThrowIfNull(announcement);
        recorder.Note(RecordKind.Spoken, announcement.Interrupt ? Interrupting : Queued, Text(announcement));
        inner.Announce(announcement);
    }
}

/// <summary>Records each cue the mod plays (#1872), then passes it on. A held tone is recorded when it changes on its
/// channel, not each frame it's held.</summary>
public sealed class RecordedCues(ICuePlayer inner, IRecorder recorder) : ICuePlayer
{
    private readonly Lock gate = new();
    private readonly Dictionary<ToneChannel, string?> held = [];

    /// <inheritdoc/>
    public void Play(Cue cue)
    {
        recorder.Note(RecordKind.Cue, "Play", cue);
        inner.Play(cue);
    }

    /// <inheritdoc/>
    public void Play(Cue cue, double pan)
    {
        recorder.Note(RecordKind.Cue, "Play", new { cue, pan });
        inner.Play(cue, pan);
    }

    /// <inheritdoc/>
    public void Play(Cue cue, double pan, bool headShadow)
    {
        recorder.Note(RecordKind.Cue, "Play", new { cue, pan, headShadow });
        inner.Play(cue, pan, headShadow);
    }

    /// <inheritdoc/>
    public void Play(Cue cue, double pan, bool headShadow, CueSample? sample)
    {
        recorder.Note(RecordKind.Cue, "Play", new { cue, pan, headShadow, sampled = sample is not null });
        inner.Play(cue, pan, headShadow, sample);
    }

    /// <inheritdoc/>
    public void Preview(Cue cue, CueSample? sample)
    {
        recorder.Note(RecordKind.Cue, "Preview", new { cue, sampled = sample is not null });
        inner.Preview(cue, sample);
    }

    /// <inheritdoc/>
    public void Hold(ToneChannel channel, HeldTone tone)
    {
        // The tone's numbers, and whether it plays a sample: the sample's own data isn't written.
        var json = RecordJson.Of(new
        {
            tone.Hertz,
            tone.Pan,
            tone.Volume,
            Sampled = tone.Sample is not null,
            tone.Loops,
            tone.Muffled,
            tone.Broadband,
            tone.CutoffHertz,
            tone.Pitch,
            tone.HeadShadow,
            tone.Hrtf,
            tone.Bearing,
            tone.Elevation,
            tone.ThrobHertz,
        });
        Changed(channel, json, json is null ? RecordKind.Unrecordable : RecordKind.Cue, "Hold");
        inner.Hold(channel, tone);
    }

    /// <inheritdoc/>
    public void Silence(ToneChannel channel)
    {
        Changed(channel, Silent, RecordKind.Cue, "Silence");
        inner.Silence(channel);
    }

    private const string Silent = "\"silent\"";

    // Under the lock, so a Hold and a Silence on one channel are recorded in the order they were kept.
    private void Changed(ToneChannel channel, string? json, RecordKind kind, string name)
    {
        lock (gate)
        {
            if (held.TryGetValue(channel, out var last) && string.Equals(last, json, StringComparison.Ordinal))
            {
                return;
            }
            held[channel] = json;
            recorder.Add(kind, name, RecordJson.Args(channel), json == Silent ? null : json);
        }
    }
}
