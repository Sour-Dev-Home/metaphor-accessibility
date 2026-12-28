using System.Collections.Concurrent;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Cues;

/// <summary>A channel that holds one continuous tone, which a feature starts, changes and stops (ADR 0019).</summary>
public enum ToneChannel
{
    /// <summary>Guidance toward a target (#183).</summary>
    Guidance,

    /// <summary>The wall ahead (#185, #830); the other three directions have their own channels, so all four loop at
    /// once.</summary>
    Wall,

    /// <summary>The field sonar's first continuous voice (#827, #928).</summary>
    Sonar,

    /// <summary>The wall behind (#830).</summary>
    WallBehind,

    /// <summary>The wall on the left (#830).</summary>
    WallLeft,

    /// <summary>The wall on the right (#830).</summary>
    WallRight,

    /// <summary>The route ping toward the place picked in the nearby list (#831).</summary>
    Route,

    /// <summary>The field sonar's second continuous voice (#928).</summary>
    SonarSecond,

    /// <summary>The field sonar's third continuous voice (#928).</summary>
    SonarThird,

    /// <summary>The blocked-bump thud when movement is held in the field with no progress (#929).</summary>
    Bump,

    /// <summary>The quiet chime from an exit far off, so the player can orient by ear (#905).</summary>
    Landmark,

    /// <summary>The first field enemy's drone (#693, #1704, #2487), steady until it can see the player.</summary>
    SightZone,

    /// <summary>The second field enemy's drone (#1704).</summary>
    SightZoneSecond,

    /// <summary>The third field enemy's drone (#1704).</summary>
    SightZoneThird,

    /// <summary>The scan pulse's pings (#2287), taking turns with <see cref="ScanPulseSecond"/>.</summary>
    ScanPulse,

    /// <summary>The scan pulse's second channel (#2287), so one ping rings on while the next starts.</summary>
    ScanPulseSecond,
}

/// <summary>A held tone: a sine at <paramref name="Hertz"/>, placed at <paramref name="Pan"/> from -1 (left) to +1
/// (right), at <paramref name="Volume"/> from 0 to 100 within the sound cue volume. Values out of range are clamped.
/// With a <paramref name="Sample"/> (#841), that sound plays in place of the sine, keeping its own gain (#928): from
/// its start on each <see cref="ICuePlayer.Hold"/> and once through, or, when it <paramref name="Loops"/>, round and
/// round, keeping its place while the same sound is held. A <paramref name="Muffled"/> tone, one behind the listener
/// (#903), passes through a low-pass at <see cref="CueWave.MuffleHertz"/>, and <paramref name="CutoffHertz"/> (#928)
/// sets a finer low-pass for distance or height, gliding in and out over a buffer. <paramref name="Pitch"/> scales a
/// sample's playback speed (1 is unchanged). <paramref name="HeadShadow"/> (#1035) keeps the far ear quieter, slightly
/// delayed and low-passed instead of silent. A <paramref name="Broadband"/> sine carries harmonics up to
/// <see cref="CueWave.BroadbandHertz"/> (#839). An <paramref name="Hrtf"/> tone (#834) on a channel
/// <see cref="CueMixer.Spatialised"/> passes is rendered through the HRTF from <paramref name="Bearing"/> (radians, left
/// positive) and <paramref name="Elevation"/> (radians, up positive) instead of panned; its pan and head shadow are then
/// unused. With <paramref name="ThrobHertz"/> above 0 (#2487) its level throbs that many times a second at the same
/// pitch (<see cref="CueWave.Throb"/>). With <paramref name="GlideMilliseconds"/> above 0 it swells in, fades out and
/// moves to each new volume, side and throb over about that long (the time constant), for a sound held so long that a
/// step ten times a second would be heard; at 0 it moves within one buffer.</summary>
public readonly record struct HeldTone(
    double Hertz, double Pan, int Volume, CueSample? Sample = null, bool Loops = false, bool Muffled = false,
    bool Broadband = false, double? CutoffHertz = null, double Pitch = 1, bool HeadShadow = false, bool Hrtf = false,
    double Bearing = 0, double Elevation = 0, double ThrobHertz = 0, int GlideMilliseconds = 0)
{
    /// <summary>The lowest pitch a held tone plays.</summary>
    public const double MinHertz = 40;

    /// <summary>The highest pitch a held tone plays.</summary>
    public const double MaxHertz = 4000;
}

/// <summary>Where features play sound cues (#636, #637, ADR 0019). Every call returns at once from any thread, the
/// game's included, and never throws for a sound that can't be played.</summary>
public interface ICuePlayer
{
    /// <summary>Plays the cue in the centre.</summary>
    void Play(Cue cue);

    /// <summary>Plays the cue at <paramref name="pan"/>, from -1 (left) to +1 (right).</summary>
    void Play(Cue cue, double pan);

    /// <summary>Plays the cue at <paramref name="pan"/>; with <paramref name="headShadow"/> (#1035) its far ear is
    /// quieter, delayed and low-passed rather than silent (<see cref="CueWave.Stereo(ReadOnlySpan{short}, double, bool)"/>).
    /// A player that can't shade plays it as <see cref="Play(Cue, double)"/>.</summary>
    void Play(Cue cue, double pan, bool headShadow) => Play(cue, pan);

    /// <summary>Plays the cue as <see cref="Play(Cue, double, bool)"/>, but as <paramref name="sample"/> (a designed
    /// sound from <c>data/sounds</c>, #1085) instead of its notes when one is given; the cue's own setting still
    /// decides whether and how loud. A player that can't play samples plays the notes.</summary>
    void Play(Cue cue, double pan, bool headShadow, CueSample? sample) => Play(cue, pan, headShadow);

    /// <summary>Plays the cue in the centre for the settings menu's "Hear the sounds", as <paramref name="sample"/> when
    /// one is given: whether or not the cue's own setting is on, so a row for a sound that is off isn't silent. Its own
    /// volume and the sound cue volume still apply. A player with no settings plays it.</summary>
    void Preview(Cue cue, CueSample? sample) => Play(cue, 0, headShadow: false, sample);

    /// <summary>Starts the tone on <paramref name="channel"/>, or changes the one held there.</summary>
    void Hold(ToneChannel channel, HeldTone tone);

    /// <summary>Fades out the tone held on <paramref name="channel"/>.</summary>
    void Silence(ToneChannel channel);
}

/// <summary>Plays nothing: for features with no player, and for tests that don't listen.</summary>
public sealed class SilentCuePlayer : ICuePlayer
{
    public void Play(Cue cue)
    {
    }

    public void Play(Cue cue, double pan)
    {
    }

    public void Hold(ToneChannel channel, HeldTone tone)
    {
    }

    public void Silence(ToneChannel channel)
    {
    }
}

/// <summary>Plays cues and held tones through a <see cref="CueMixer"/> on a thread of its own, so the caller never
/// waits. The settings are read at each cue and while tones are held: off or volume 0 plays nothing and silences held
/// tones until they're back on. A cue that arrives while <see cref="Backlog"/> are already waiting, or while every cue
/// channel is busy, is dropped, since a cue heard late would describe the wrong moment.</summary>
public sealed class CuePlayer : ICuePlayer, IDisposable
{
    /// <summary>How many cues may wait for the player's thread.</summary>
    public const int Backlog = 4;

    // How often the thread refills buffers while anything plays: well inside the 80 ms the mixer queues.
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(10);
    private static readonly TimeSpan SettingsPoll = TimeSpan.FromMilliseconds(250);

    private readonly CueMixer mixer;
    private readonly Func<ModSettings> settings;
    private readonly ConcurrentQueue<(Cue Cue, double Pan, int Volume, bool HeadShadow, CueSample? Sample)> waiting =
        new();
    private readonly ToneRequest?[] requests = new ToneRequest?[Enum.GetValues<ToneChannel>().Length];
    private readonly HeldTone?[] held = new HeldTone?[Enum.GetValues<ToneChannel>().Length];
    private readonly Dictionary<(Cue Cue, int Volume), short[]> rendered = [];
    private readonly AutoResetEvent wake = new(false);
    private readonly Thread worker;
    private int waitingCount;
    private readonly CueTrail? trail;
    private volatile bool disposing;

    /// <param name="device">Where the mixer opens its stream.</param>
    /// <param name="settings">The settings in force.</param>
    /// <param name="log">Where the first failure to play is reported.</param>
    /// <param name="trail">Told of each one-shot cue accepted for playing (#1671); null without a report log.</param>
    public CuePlayer(IWaveDevice device, Func<ModSettings> settings, Action<string> log, CueTrail? trail = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        this.trail = trail;
        mixer = new CueMixer(device, log);
        this.settings = settings;
        worker = new Thread(Run) { IsBackground = true, Name = "Metaphor sound cues" };
        worker.Start();
    }

    public void Play(Cue cue) => Play(cue, 0);

    /// <summary>The volume <paramref name="cue"/> plays at under <paramref name="now"/>, 0 when it is silent: sound
    /// cues off, its own setting off, or a volume of 0. Each cue's own setting is a share of the sound cue volume
    /// (#661).</summary>
    public static int VolumeOf(ModSettings now, Cue cue)
    {
        ArgumentNullException.ThrowIfNull(now);
        return now.Sound(cue).On ? PreviewVolumeOf(now, cue) : 0;
    }

    /// <summary>The volume a preview of <paramref name="cue"/> plays at under <paramref name="now"/>:
    /// <see cref="VolumeOf"/>, but its own setting being off doesn't silence it.</summary>
    public static int PreviewVolumeOf(ModSettings now, Cue cue)
    {
        ArgumentNullException.ThrowIfNull(now);
        return now.SoundCues ? now.SoundCueVolume * now.Sound(cue).Volume / 100 * CueVolumes.Other.From(now) / 100 : 0;
    }

    public void Play(Cue cue, double pan) => Play(cue, pan, headShadow: false);

    public void Play(Cue cue, double pan, bool headShadow) => Play(cue, pan, headShadow, sample: null);

    public void Play(Cue cue, double pan, bool headShadow, CueSample? sample) =>
        Enqueue(cue, pan, VolumeOf(settings(), cue), headShadow, sample);

    public void Preview(Cue cue, CueSample? sample) =>
        Enqueue(cue, 0, PreviewVolumeOf(settings(), cue), headShadow: false, sample);

    private void Enqueue(Cue cue, double pan, int volume, bool headShadow, CueSample? sample)
    {
        if (disposing || volume == 0)
        {
            return;
        }
        // Never blocks: a full backlog drops the cue.
        if (Interlocked.Increment(ref waitingCount) > Backlog)
        {
            Interlocked.Decrement(ref waitingCount);
            return;
        }
        waiting.Enqueue((cue, pan, volume, headShadow, sample));
        trail?.Played(cue, pan, volume, sample);
        Wake();
    }

    public void Hold(ToneChannel channel, HeldTone tone) => Send(channel, new ToneRequest(tone));

    public void Silence(ToneChannel channel) => Send(channel, new ToneRequest(null));

    /// <summary>Plays the cues still waiting, fades out held tones, then stops the thread and closes the stream.
    /// </summary>
    public void Dispose()
    {
        disposing = true;
        Wake();
        worker.Join();
        mixer.Dispose();
        wake.Dispose();
    }

    private void Send(ToneChannel channel, ToneRequest request)
    {
        if (disposing)
        {
            return;
        }
        // The latest request wins, so a feature that updates a tone every frame never builds a queue.
        Interlocked.Exchange(ref requests[(int)channel], request);
        Wake();
    }

    private void Wake()
    {
        try
        {
            wake.Set();
        }
        catch (ObjectDisposedException)
        {
            // Disposed between the check and the call.
        }
    }

    private void Run()
    {
        while (true)
        {
            var stopping = disposing;
            while (waiting.TryDequeue(out var next))
            {
                Interlocked.Decrement(ref waitingCount);
                try
                {
                    var samples = next.Sample is { } designed
                        ? Scaled(designed, next.Volume)
                        : Rendered(next.Cue, next.Volume);
                    mixer.Play(CueWave.Stereo(samples, next.Pan, next.HeadShadow));
                }
#pragma warning disable CA1031 // An exception ending this thread would end the game: a bad cue is logged and skipped.
                catch (Exception e)
#pragma warning restore CA1031
                {
                    mixer.Report(e);
                }
            }
            ApplyTones(stopping);
            var busy = mixer.Pump();
            if (stopping && !busy && waiting.IsEmpty)
            {
                return;
            }
            // A tone held while the settings silence it is checked again now and then, to come back when they allow.
            wake.WaitOne(busy ? Tick : held.Any(tone => tone is not null) ? SettingsPoll : Timeout.InfiniteTimeSpan);
        }
    }

    private void ApplyTones(bool stopping)
    {
        var now = settings();
        var audible = !stopping && now.SoundCues && now.SoundCueVolume > 0;
        for (var i = 0; i < held.Length; i++)
        {
            // A new request starts a sound that doesn't loop from its beginning (#841).
            var fresh = false;
            if (Interlocked.Exchange(ref requests[i], null) is { } request)
            {
                held[i] = request.Tone;
                fresh = true;
            }
            // The master volume scaled by the tone's kind (#852).
            var kindVolume = now.SoundCueVolume * CueVolumes.For((ToneChannel)i, now) / 100;
            if (audible && kindVolume > 0 && held[i] is { } tone)
            {
                mixer.Hold((ToneChannel)i, tone, kindVolume, fresh);
            }
            else
            {
                mixer.Silence((ToneChannel)i);
            }
        }
    }

    private short[] Rendered(Cue cue, int volume)
    {
        if (!rendered.TryGetValue((cue, volume), out var samples))
        {
            samples = CueWave.Samples(CueCatalogue.For(cue), volume);
            rendered[(cue, volume)] = samples;
        }
        return samples;
    }

    // A designed sound (#1085) at the volume's square, as CueWave.Peak, without MaxPeak: the file carries its own peak.
    private static short[] Scaled(CueSample sample, int volume)
    {
        var gain = short.MaxValue * (volume / 100.0) * (volume / 100.0);
        var source = sample.Samples;
        var scaled = new short[source.Length];
        for (var i = 0; i < source.Length; i++)
        {
            scaled[i] = (short)Math.Clamp(Math.Round(source[i] * gain), short.MinValue, short.MaxValue);
        }
        return scaled;
    }
}

/// <summary>A held tone's latest request: the tone, or null to stop.</summary>
internal sealed record ToneRequest(HeldTone? Tone);
