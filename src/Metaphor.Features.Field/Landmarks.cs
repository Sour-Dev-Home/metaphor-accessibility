using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Cues;
using Metaphor.Core.Music;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>Landmarks (#905, <see cref="FieldFeature.Landmarks"/>): a quiet chime from each of the map's
/// <see cref="MaxLandmarks"/> nearest named exits, at any distance, one at a time in turn every
/// <see cref="ChimeMilliseconds"/>, placed toward the exit so the player can orient by ear. The exits are the nearby
/// list's (<see cref="Nearby.AllWithin"/>, merged by name), so a map whose unit lists hold no exit has no landmark;
/// whether those lists hold a far exit the game hasn't loaded yet is <c>[NEEDS VERIFICATION]</c>. The chime is
/// <c>landmark.wav</c> from <c>tools/Metaphor.NavSounds</c>, or a sine at <see cref="Hertz"/> with the sound files off.
/// It plays at a fixed <see cref="Volume"/>, quiet, the same near or far: the direction is what it gives. With
/// <see cref="FieldFeature.MusicSync"/> each chime moves to the nearest beat of the playing music (#1615).
/// <para>The idea of landmark sounds comes from Coswars (MERLIN), a blind-accessible shooter, from its public blog
/// pages (coswars.com, read 2026-11-24); idea only, no code involved (CREDITS.md).</para></summary>
[FeatureSetting<FieldFeature>(FieldFeature.Landmarks)]
public sealed class Landmarks
{
    /// <summary>The most exits that chime, nearest first.</summary>
    public const int MaxLandmarks = 4;

    /// <summary>The time from one chime's start to the next one's.</summary>
    public const long ChimeMilliseconds = 2500;

    /// <summary>How long a chime holds its channel.</summary>
    public const long RingMilliseconds = 600;

    /// <summary>The chime's volume, within the sound cue volume: just above the sonar at its edge
    /// (<see cref="Sonar.FarVolume"/>, 18) and far below it near (<see cref="Sonar.NearVolume"/>, 85).</summary>
    public const int Volume = FieldToneVolumes.LandmarkChime;

    /// <summary>The fallback tone with no sound file: C5.</summary>
    public const double Hertz = 523;

    /// <summary>The chime's root as a pitch class: C, the note a key's tonic replaces (#1615).</summary>
    public const int RootPitchClass = 0;

    /// <summary>The least time between two reads of the field's units.</summary>
    public const long ScanMilliseconds = 500;

    /// <summary>How long free roam must have held before the chimes come back, as the sonar.</summary>
    public const long FreeRoamSettleMilliseconds = 1000;

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly ICuePlayer cues;
    private readonly Func<long> milliseconds;
    private readonly Func<bool> on;
    private readonly NamesTable names;
    private readonly NavSamples samples;
    private readonly CuePlacement placement;
    private readonly Func<FieldPose?>? listener;
    private readonly FreeRoamGate roam;
    private readonly MusicSync? music;
    private IReadOnlyList<FieldUnit> exits = [];
    private bool scanned;
    private long scannedAt;
    private long nextChimeAt;
    private long? ringEndsAt;
    private int turn;

    /// <summary>Chimes over <paramref name="field"/> on <paramref name="cues"/>' landmark channel, timed by
    /// <paramref name="milliseconds"/>, while <paramref name="on"/> says so in free roam. <paramref name="listener"/>,
    /// when it gives a pose, is where they are heard from (the map cursor's, #1028). <paramref name="music"/>, when
    /// given, moves each chime to the nearest beat of the playing music and into its key (#1615).</summary>
    public Landmarks(
        IFieldReads field, ICuePlayer cues, Func<long> milliseconds, Func<bool> on, NamesTable? names = null,
        NavSamples? samples = null, CuePlacement? placement = null, Func<FieldPose?>? listener = null,
        MusicSync? music = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(on);
        this.field = field;
        this.cues = cues;
        this.milliseconds = milliseconds;
        this.on = on;
        this.names = names ?? NamesTable.Empty;
        this.samples = samples ?? NavSamples.None;
        this.placement = placement ?? CuePlacement.Plain;
        this.listener = listener;
        this.music = music;
        roam = new FreeRoamGate(field, FreeRoamSettleMilliseconds, milliseconds);
    }

    /// <summary>The chime's notes, for the generator: C5 then G5, soft.</summary>
    public static IReadOnlyList<ToneStep> Steps { get; } = [new(523, 220), new(784, 320)];

    /// <summary>The landmarks <paramref name="view"/> gives: up to <see cref="MaxLandmarks"/> nearest named exits, at
    /// any distance, in name order so the turns keep their order as the player walks.</summary>
    public static IReadOnlyList<FieldUnit> Select(FieldView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return [.. Nearby.AllWithin(view, NearbyCategory.DoorsAndExits, double.PositiveInfinity)
            .Where(thing => thing.Unit is { Says: NearbyKind.Exit, Name: not null })
            .Take(MaxLandmarks)
            .Select(thing => thing.Unit)
            .OrderBy(unit => unit.Name, StringComparer.Ordinal)];
    }

    /// <summary>Starts the next landmark's chime when one is due and ends one that has rung, or goes quiet when off or
    /// out of free roam.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it goes quiet.")]
    public void Tick()
    {
        lock (gate)
        {
            try
            {
                // The music's start is caught whatever the chime does, so a track that began in a scene has its beat.
                music?.Observe(milliseconds());
                if (!on() || !roam.Open() || (listener?.Invoke() ?? field.ReadPose()) is not { } pose)
                {
                    Quiet();
                    return;
                }
                var now = milliseconds();
                if (!scanned || now - scannedAt >= ScanMilliseconds)
                {
                    scanned = true;
                    scannedAt = now;
                    exits = field.Read() is { } raw
                        ? Select(names.Apply(raw) with { X = pose.X, Y = pose.Y, Z = pose.Z })
                        : [];
                }
                if (ringEndsAt is { } end && now >= end)
                {
                    ringEndsAt = null;
                    cues.Silence(ToneChannel.Landmark);
                }
                if (exits.Count == 0 || now < nextChimeAt)
                {
                    return;
                }
                // Following the music, the first chime waits for a beat too; the rest are booked on one.
                if (music is not null && nextChimeAt == 0 && music.Snap(now, now) is var beat && beat > now)
                {
                    nextChimeAt = beat;
                    return;
                }
                var exit = exits[turn++ % exits.Count];
                var due = now + ChimeMilliseconds;
                nextChimeAt = music?.Snap(due, now + RingMilliseconds) ?? due;
                ringEndsAt = now + RingMilliseconds;
                var key = music?.PitchRatio(RootPitchClass, now) ?? 1;
                var chime = new HeldTone(Hertz * key, 0, Volume, samples.Landmark(), Broadband: true, Pitch: key);
                cues.Hold(ToneChannel.Landmark, placement.Toward(chime, pose, exit.X, exit.Y, exit.Z));
            }
            catch (Exception)
            {
                Quiet();
            }
        }
    }

    // Ends a chime and forgets the scan, so the next one starts afresh. Called under the gate.
    private void Quiet()
    {
        scanned = false;
        exits = [];
        nextChimeAt = 0;
        turn = 0;
        if (ringEndsAt is not null)
        {
            ringEndsAt = null;
            cues.Silence(ToneChannel.Landmark);
        }
    }
}
