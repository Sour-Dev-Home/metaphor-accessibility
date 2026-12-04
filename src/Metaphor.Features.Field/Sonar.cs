using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>What the sonar sounds a thing as (#827, #928): one steady timbre per kind.</summary>
public enum SonarKind
{
    People,
    Objects,
    Exits,
}

/// <summary>The redesigned field sonar (#827, #928, maintainer decisions 2026-11-24): continuous per-thing steady
/// voices fixed in the stereo field, up to <see cref="MaxVoices"/> nearest things at once and at most
/// <see cref="SonarLimits.PerKind"/> (two) of the same kind within the nearby list's radius (#931), each sounding once
/// per loop (#1110, <see cref="SonarLimits"/>: every pacing and volume value is a setting). People play a synthesized
/// voice-like murmur, objects a gentle shimmer and exits a soft filtered breeze (<see cref="NavSamples"/>; distinct
/// fallback pitches when sound files are off). Farther things play both quieter and duller (a distance low-pass), and
/// things on another floor (#650, moved into #928) shift higher and brighter above the player or lower and duller below
/// (<see cref="Nearby.HeightThreshold"/>). Path-finding beeps (<see cref="Beacon"/>, <see cref="RoutePings"/>) sit
/// outside the 3-voice cap on their own channels, while the sonar ducks to <see cref="NavFloor.DuckedPercent"/> under
/// them. Modes (<see cref="SonarMode"/>): always on (default), only while the sonar chord is held, or off.
/// <para>The idea of a field sonar comes from Arcana, the Persona 3 Reload accessibility mod
/// (https://github.com/ChipsAhoiMcCoy/arcana, ChipsAhoiMcCoy, Zlib); idea only, no code copied (CREDITS.md).</para>
/// </summary>
[FeatureSetting<FieldFeature>(FieldFeature.Sonar, FieldFeature.SonarGrid)]
public sealed partial class Sonar
{
    /// <summary>The most things the sonar voices at once (#928).</summary>
    public const int MaxVoices = 3;

    /// <summary>Length of each generated sonar loop in milliseconds: the default of the loop setting
    /// (<see cref="SonarLimits.LoopSeconds"/>, #1110, from 2 s).</summary>
    public const long LoopMilliseconds = 3000;

    /// <summary>How long free roam must have held before the voices come back, as the guidance beep (#709).</summary>
    public const long FreeRoamSettleMilliseconds = 1000;

    /// <summary>The least time between two full field unit scans; pose updates between scans keep pan smooth.</summary>
    public const long ScanMilliseconds = 100;

    /// <summary>The settings file's <c>limits.field.sonarMode</c> (#928): 0 off, 1 always (default), 2 while held.
    /// </summary>
    public static SliderLimit ModeLimit { get; } = new("field", "sonarMode", (int)SonarMode.Always, 0, 2, 1)
    {
        Spoken = "Sonar mode",
        Description = "When the field sonar (`sonar`) plays: 0 is off, 1 is always on in free roam, and 2 plays only " +
            "while the sonar key or pad chord is held. The settings menu's Sonar row says it as Off, Always or While " +
            "held, from this and `sonar`.",
        Order = 90,
        FoldedInto = FieldFeature.Sonar,
        Words = ["off", "always", "while held"],
    };

    private static readonly ToneChannel[] VoiceChannels =
        [ToneChannel.Sonar, ToneChannel.SonarSecond, ToneChannel.SonarThird];

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly ICuePlayer cues;
    private readonly Func<long> milliseconds;
    private readonly Func<bool> on;
    private readonly Func<SonarMode> mode;
    private readonly Func<bool> chordHeld;
    private readonly Func<double> radius;
    private readonly Func<FieldPose?>? listener;
    private readonly Func<SonarLimits> limits;
    private readonly Action<string>? log;
    private readonly NamesTable names;
    private readonly FreeRoamGate roam;
    private readonly NavFloor? floor;
    private readonly NavSamples samples;
    private readonly CuePlacement placement;
    private readonly Slot[] slots = [new(), new(), new()];
    private readonly HashSet<string> heard = new(StringComparer.Ordinal);
    private readonly Action<SonarKind>? sounded;
    private readonly Func<FieldView, FieldUnit?>? leadsOn;
    private readonly List<SonarKind> soundedNow = [];
    private List<FieldUnit> active = [];
    private int? heardMap;
    private bool scanned;
    private long scannedAt;

    /// <summary>Continuous sonar over <paramref name="field"/> on <paramref name="cues"/>' three sonar channels, timed
    /// by <paramref name="milliseconds"/>, gated by <paramref name="on"/> and <paramref name="mode"/> (with
    /// <paramref name="chordHeld"/> for <see cref="SonarMode.Held"/>), looking out to <paramref name="radius"/> game
    /// units (#931). <paramref name="listener"/>, when it gives a pose, is where it is heard from instead of the player:
    /// the map cursor's (#1028, <see cref="MapCursor.Listener"/>). <paramref name="leadsOn"/>, asked on each scan, gives
    /// the exit that leads on to sound ahead of nearer exits (#1215, <see cref="ObjectiveGuide.ExitLeadingOn"/>).</summary>
    public Sonar(
        IFieldReads field, ICuePlayer cues, Func<long> milliseconds, Func<bool> on, Action<string>? log = null,
        NamesTable? names = null, NavFloor? floor = null, NavSamples? samples = null, CuePlacement? placement = null,
        Func<SonarMode>? mode = null, Func<bool>? chordHeld = null, Func<double>? radius = null,
        Func<FieldPose?>? listener = null, Func<SonarLimits>? limits = null,
        Action<SonarKind>? sounded = null, Func<FieldView, FieldUnit?>? leadsOn = null)
    {
        this.leadsOn = leadsOn;
        this.sounded = sounded;
        this.limits = limits ?? (() => SonarLimits.Default);
        this.listener = listener;
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(on);
        this.field = field;
        this.cues = cues;
        this.milliseconds = milliseconds;
        this.on = on;
        this.log = log;
        this.names = names ?? NamesTable.Empty;
        this.floor = floor;
        this.samples = samples ?? NavSamples.None;
        this.placement = placement ?? CuePlacement.Plain;
        this.mode = mode ?? (() => SonarMode.Always);
        this.chordHeld = chordHeld ?? (() => false);
        this.radius = radius ?? (() => Nearby.Radius);
        roam = new FreeRoamGate(field, FreeRoamSettleMilliseconds, milliseconds);
    }

    /// <summary>The sonar channels, one per voice.</summary>
    public static IReadOnlyList<ToneChannel> Channels => VoiceChannels;

    /// <summary>The sonar's kind for a thing the nearby list calls <paramref name="kind"/>, or null for one it doesn't
    /// sound (enemies).</summary>
    public static SonarKind? KindOf(NearbyKind kind) => kind switch
    {
        NearbyKind.Person => SonarKind.People,
        NearbyKind.Chest or NearbyKind.Item or NearbyKind.Examine or NearbyKind.Obstacle => SonarKind.Objects,
        NearbyKind.Door or NearbyKind.Exit => SonarKind.Exits,
        _ => null,
    };

    /// <summary>Picks up to <paramref name="voices"/> (at most <see cref="MaxVoices"/>) nearest sonar-eligible things
    /// within <paramref name="maxRadius"/> of <paramref name="view"/>, with at most <paramref name="perKind"/> of any
    /// one <see cref="SonarKind"/> (#928, #1110). <paramref name="first"/>, the exit that leads on (#1215), comes before
    /// everything nearer while it is within range.</summary>
    public static IReadOnlyList<FieldUnit> Select(
        FieldView view, double maxRadius, int perKind, int voices, FieldUnit? first = null)
    {
        ArgumentNullException.ThrowIfNull(view);
        voices = Math.Clamp(voices, 0, MaxVoices);
        var picked = new List<FieldUnit>(voices);
        if (voices == 0)
        {
            return picked;
        }
        var counts = new int[Enum.GetValues<SonarKind>().Length];
        var lead = first is null ? [] : Nearby.AllWithin(view with { Units = [first] }, radius: maxRadius);
        foreach (var thing in lead.Concat(Nearby.AllWithin(view, radius: maxRadius)))
        {
            if (KindOf(thing.Unit.Says) is not { } kind)
            {
                continue;
            }
            // Awareness only (#1541): a person the game never lets the player talk to (PassersBy) doesn't ring.
            if (kind == SonarKind.People && PassersBy.Is(thing.Unit))
            {
                continue;
            }
            if (counts[(int)kind] >= perKind)
            {
                continue;
            }
            counts[(int)kind]++;
            picked.Add(thing.Unit);
            if (picked.Count == voices)
            {
                break;
            }
        }
        return picked;
    }

    /// <summary>Updates the three continuous sonar voices to match the field now, or silences them when off, in
    /// <see cref="SonarMode.Off"/>, unheld in <see cref="SonarMode.Held"/>, or out of free roam.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it goes quiet.")]
    public void Tick()
    {
        TickLocked();
        SonarKind[] toAnnounce;
        lock (gate)
        {
            toAnnounce = [.. soundedNow];
            soundedNow.Clear();
        }
        // Outside the lock (#1141): speaking from inside it could stall the audio tick or deadlock on the speech path.
        foreach (var kind in toAnnounce)
        {
            sounded?.Invoke(kind);
        }
    }

    private void TickLocked()
    {
        lock (gate)
        {
            try
            {
                var currentMode = mode();
                var activeMode = currentMode == SonarMode.Always || (currentMode == SonarMode.Held && chordHeld());
                if (!on() || !activeMode || !roam.Open())
                {
                    Quiet();
                    return;
                }
                var now = milliseconds();
                var maxRadius = Math.Max(Beacon.ArrivalDistance + 1, radius());
                var limits = this.limits();
                var pose = listener?.Invoke() ?? field.ReadPose();
                if (pose is null)
                {
                    Quiet();
                    return;
                }
                if (!scanned || now - scannedAt >= ScanMilliseconds)
                {
                    scanned = true;
                    scannedAt = now;
                    if (field.Read() is not { } raw)
                    {
                        Quiet();
                        return;
                    }
                    var named = names.Apply(raw);
                    if (named.MapId != heardMap)
                    {
                        heardMap = named.MapId;
                        heard.Clear();
                    }
                    var viewAtListener = named with
                    {
                        X = pose.Value.X,
                        Y = pose.Value.Y,
                        Z = pose.Value.Z,
                        Heading = pose.Value.Heading,
                        CameraHeading = pose.Value.CameraHeading,
                        CameraPitch = pose.Value.CameraPitch,
                    };
                    active = [.. Select(viewAtListener, maxRadius, limits.PerKind, limits.Voices, leadsOn?.Invoke(viewAtListener))];
                }
                Voice(pose.Value, maxRadius, limits, now);
            }
            catch (Exception)
            {
                Quiet();
            }
        }
    }


    /// <summary>The sonar's active set for an F8 mark (#928): each voice's key in channel order, <c>-</c> for a silent
    /// one, such as <c>p1|Door@-300,0|-</c>. Keys are ids or kinds and places, never names.</summary>
    public string ActiveSet()
    {
        lock (gate)
        {
            return string.Join("|", slots.Select(slot => slot.Key ?? "-"));
        }
    }

    // Keeps each selected thing on its sticky voice slot so its loop never restarts when ranks cross, silences freed
    // slots, and updates pan, volume, distance/height filter and height pitch on every tick. Called under the gate.
    private void Voice(FieldPose pose, double maxRadius, SonarLimits limits, long now)
    {
        var share = floor?.SonarPercent() ?? 100;
        var wantedKeys = active.Select(Key).ToHashSet(StringComparer.Ordinal);
        for (var i = 0; i < slots.Length; i++)
        {
            if (slots[i].Key is { } key && !wantedKeys.Contains(key))
            {
                slots[i].Clear();
                cues.Silence(VoiceChannels[i]);
            }
        }
        var sounding = new List<(FieldUnit Unit, string Key, int Index, SonarKind Kind, double Distance, int Volume)>();
        foreach (var unit in active)
        {
            var key = Key(unit);
            var index = Array.FindIndex(slots, s => s.Key == key);
            if (index < 0)
            {
                index = Array.FindIndex(slots, s => s.Key is null);
            }
            if (index < 0 || KindOf(unit.Says) is not { } kind)
            {
                continue;
            }
            var dx = unit.X - pose.X;
            var dz = unit.Z - pose.Z;
            var distance = Math.Sqrt((dx * dx) + (dz * dz));
            var volume = Volume(distance, maxRadius, limits.Loudest, limits.Quietest) * share / 100;
            if (volume <= 0)
            {
                if (slots[index].Key is not null)
                {
                    slots[index].Clear();
                    cues.Silence(VoiceChannels[index]);
                }
                continue;
            }
            // Claimed now, so a later thing in this pass doesn't take the same free slot.
            slots[index].Key = key;
            sounding.Add((unit, key, index, kind, distance, volume));
        }
        // The shared beat grid (#1085, testing) places every sounding voice in one dense round; without it each voice
        // keeps its channel's offset of the loop setting.
        var grid = limits.Grid
            ? SonarGrid.Plan(
                [.. sounding.Select(s => new SonarGrid.Voice(
                    s.Index, s.Kind, samples.WholeMilliseconds(samples.For(s.Kind)) ?? limits.SoundMilliseconds))],
                limits)
            : null;
        foreach (var (unit, key, index, kind, distance, volume) in sounding)
        {
            var height = unit.Y - pose.Y;
            // The pitch setting (#1085) scales playback with the height's shift, so no file is rebuilt.
            var pitch = PitchForHeight(height) * limits.PitchRatio;
            var cutoff = CutoffHertz(distance, height, maxRadius);
            var file = samples.For(kind);
            // One sound per loop (#1110): a file's sound, or the synthesized fallback, cut to the chosen length, faded in
            // and out and set on this voice's offset of the loop. Set 3 plays its files whole, keeping their own
            // envelopes, and exits sound only every few loops (#1085).
            var whole = samples.WholeMilliseconds(file);
            var sound = whole ?? limits.SoundMilliseconds;
            var own = limits with { SoundMilliseconds = sound, LoopMilliseconds = limits.LoopMilliseconds * limits.Every(kind) };
            var (offset, loop) = grid?[index] ?? new SonarGrid.Place(OffsetOf(index, own), own.LoopMilliseconds);
            var sample = slots[index].Burst(kind, file, Hertz(kind), loop, sound, offset, now, faded: whole is null);
            var baseTone = new HeldTone(
                Hertz(kind) * pitch, 0, volume, sample, Loops: true, Broadband: true, CutoffHertz: cutoff, Pitch: pitch);
            var placed = placement.Toward(baseTone, pose, unit.X, unit.Y, unit.Z);
            if (slots[index].Tone != placed)
            {
                slots[index].Tone = placed;
                cues.Hold(VoiceChannels[index], placed);
                // The first time a kind sounds, a first-time tip says what it is (#1099); said after the lock is released.
                soundedNow.Add(kind);
            }
            if (log is not null && heard.Add(key))
            {
                log(string.Create(CultureInfo.InvariantCulture,
                    $"sonar first kind={kind} set={samples.ActiveSetName} id={unit.Id ?? "?"} distance={distance:0.#} at=({unit.X:0.#},{unit.Y:0.#},{unit.Z:0.#})"));
            }
        }
    }

    private static string Key(FieldUnit unit) =>
        unit.Id ?? string.Create(CultureInfo.InvariantCulture, $"{unit.Kind}@{Math.Round(unit.X)},{Math.Round(unit.Z)}");

    private void Quiet()
    {
        scanned = false;
        active = [];
        for (var i = 0; i < slots.Length; i++)
        {
            if (slots[i].Key is not null)
            {
                slots[i].Clear();
                cues.Silence(VoiceChannels[i]);
            }
        }
    }

    /// <summary>Where voice <paramref name="index"/> starts in the loop: its place in a row spaced by the spacing
    /// setting (#1110), pulled back so the sound still ends inside the loop.</summary>
    public static int OffsetOf(int index, SonarLimits limits) =>
        Math.Clamp(index * limits.SpacingMilliseconds, 0, Math.Max(0, limits.LoopMilliseconds - limits.SoundMilliseconds));

    private sealed class Slot
    {
        private (SonarKind Kind, CueSample? Source, int Loop, int Sound, int Offset, bool Fade)? shapedFor;
        private CueSample? shaped;

        public string? Key { get; set; }

        public HeldTone? Tone { get; set; }

        /// <summary>This voice's shaped loop, made once and kept while nothing it depends on changes, so the held tone
        /// stays equal and the loop never restarts under the player; remade, on the loop's clock, when something does.
        /// </summary>
        public CueSample Burst(
            SonarKind kind, CueSample? source, double hertz, int loop, int sound, int offset, long now, bool faded)
        {
            var wanted = (kind, source, loop, sound, offset, faded);
            if (shaped is null || shapedFor != wanted)
            {
                shapedFor = wanted;
                shaped = SonarBurst.Make($"sonar-{kind}", source, hertz, loop, sound, offset, now, faded);
            }
            return shaped;
        }

        public void Clear()
        {
            Key = null;
            Tone = null;
            shaped = null;
            shapedFor = null;
        }
    }
}
