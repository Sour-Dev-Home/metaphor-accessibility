using Metaphor.Core.Logging;

namespace Metaphor.Core.Music;

/// <summary>Times ambient cues to the playing music and moves them into its key (#1615). It watches the BGM object's
/// cue (<see cref="BgmState"/>) on each <see cref="Observe"/> and takes the moment a new cue or a new playback shows up
/// as the track's start, so the start is as late as the poll that saw it; how far the heard music trails that write
/// is <c>[NEEDS VERIFICATION]</c> by ear. A cue already playing at the first look, or when the setting comes back on,
/// has no known start and no grid until the next one. Only ambient cues come here: danger cues never wait for a beat.
/// With the setting off, no grid, or no key, every answer leaves the cue as it was.</summary>
public sealed class MusicSync
{
    /// <summary>The least time between two reads of the BGM object: each walks the sound object list, and a start is
    /// then at most this late.</summary>
    public const long ReadMilliseconds = 20;

    private const int NoCue = -1;

    private readonly IReadOnlyDictionary<int, MusicTrack> tracks;
    private readonly Func<BgmState?> bgm;
    private readonly Func<bool> on;
    private readonly Lock gate = new();
    private BgmState? last;
    private MusicTrack? track;
    private long startedAt;
    private long? readAt;

    /// <summary>Follows the cues in <paramref name="tracks"/> as <paramref name="bgm"/> reads them, while
    /// <paramref name="on"/> says so.</summary>
    public MusicSync(IReadOnlyDictionary<int, MusicTrack> tracks, Func<BgmState?> bgm, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        ArgumentNullException.ThrowIfNull(bgm);
        ArgumentNullException.ThrowIfNull(on);
        this.tracks = tracks;
        this.bgm = bgm;
        this.on = on;
    }

    /// <summary>Reads the BGM object at <paramref name="now"/> (milliseconds, the cues' own clock), at most once every
    /// <see cref="ReadMilliseconds"/>, and notes a track that started. Off, it reads nothing and forgets the track; a
    /// failed read changes nothing.</summary>
    public void Observe(long now)
    {
        lock (gate)
        {
            if (!on())
            {
                last = null;
                track = null;
                readAt = null;
                return;
            }
            if (readAt is { } at && now - at < ReadMilliseconds)
            {
                return;
            }
            readAt = now;
            if (bgm() is not { } state)
            {
                return;
            }
            var seen = last;
            last = state;
            if (seen is not { } before)
            {
                return;
            }
            var restarted = state.Cue != before.Cue ||
                (state.Playback != before.Playback && state.Playback != uint.MaxValue);
            if (!restarted)
            {
                return;
            }
            track = state.Cue != NoCue && tracks.TryGetValue(state.Cue, out var found) && found.Sync ? found : null;
            startedAt = now;
        }
    }

    /// <summary>The beat nearest <paramref name="target"/> and not before <paramref name="notBefore"/>, in the same
    /// milliseconds; <paramref name="target"/> itself when off or with no grid.</summary>
    public long Snap(long target, long notBefore)
    {
        lock (gate)
        {
            if (!on() || track is not { } playing)
            {
                return target;
            }
            var halfBeat = (long)Math.Round(30_000 / playing.Bpm);
            var beat = BeatAfter(playing, target - halfBeat);
            return beat >= notBefore ? beat : BeatAfter(playing, notBefore);
        }
    }

    /// <summary>How much to scale a cue's pitch so its root, pitch class <paramref name="rootPitchClass"/> (0 is C),
    /// becomes the tonic of the key in force at <paramref name="now"/>, moving at most a tritone (down for the tritone
    /// itself) so the cue keeps its register and its own intervals; 1 when off or the key is unknown.</summary>
    public double PitchRatio(int rootPitchClass, long now)
    {
        lock (gate)
        {
            if (!on() || track is not { Keys.Count: > 0 } playing)
            {
                return 1;
            }
            var at = TrackSeconds(playing, now);
            var key = playing.Keys.LastOrDefault(k => k.AtS <= at, playing.Keys[0]);
            var shift = (((key.Tonic - rootPitchClass) % 12) + 12) % 12;
            if (shift >= 6)
            {
                shift -= 12;
            }
            return Math.Pow(2, shift / 12.0);
        }
    }

    // Where the track is at wall time t, in its own seconds: past its loop's end, folded back into the loop.
    private double TrackSeconds(MusicTrack playing, long t)
    {
        var seconds = (t - startedAt) / 1000.0;
        if (playing is { LoopStartS: { } loopStart, LoopEndS: { } loopEnd } && loopEnd > loopStart && seconds >= loopEnd)
        {
            seconds = loopStart + ((seconds - loopStart) % (loopEnd - loopStart));
        }
        return seconds;
    }

    // The wall time of the first beat at or after wall time t, following the loop's jump back.
    private long BeatAfter(MusicTrack playing, long t)
    {
        var period = 60 / playing.Bpm;
        var at = TrackSeconds(playing, t);
        var next = FirstBeatFrom(playing, period, at);
        var ahead = next - at;
        if (playing is { LoopStartS: { } loopStart, LoopEndS: { } loopEnd } && loopEnd > loopStart && next >= loopEnd &&
            at < loopEnd)
        {
            ahead = loopEnd - at + (FirstBeatFrom(playing, period, loopStart) - loopStart);
        }
        return t + (long)Math.Round(ahead * 1000);
    }

    private static double FirstBeatFrom(MusicTrack playing, double period, double seconds) =>
        playing.BeatStartS + (Math.Ceiling(((seconds - playing.BeatStartS) / period) - 1e-9) * period);
}
