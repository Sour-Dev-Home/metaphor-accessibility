using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>What the sonar sounds a thing as (#827, #928): one steady timbre per kind.</summary>
public enum SonarKind
{
    People,
    Objects,
    Exits,
}

/// <summary>When the field sonar sounds (#928, maintainer decision 2026-11-24).</summary>
public enum SonarMode
{
    /// <summary>Silent.</summary>
    Off = 0,

    /// <summary>Always on in free roam (the default).</summary>
    Always = 1,

    /// <summary>Plays only while the sonar key or pad chord is held.</summary>
    Held = 2,
}

/// <summary>The sonar's own keys (#928): the hold key and pad chord for <see cref="SonarMode.Held"/>, and the A/B
/// sound-bank reload key (<see cref="FieldFeature.SoundFiles"/>).</summary>
/// <param name="SonarKey">Held on the keyboard to hear the sonar in held mode.</param>
/// <param name="SonarButton">Held with <see cref="FieldBindings.HoldButtons"/> on the pad to hear the sonar in held
/// mode.</param>
/// <param name="ReloadSoundsKey">Reloads <c>data/sounds</c> from disk and announces the active sound set.</param>
public sealed record SonarBindings(int SonarKey, int SonarButton, int ReloadSoundsKey)
{
    /// <summary>Z (<c>0x5A</c>), X (<c>0x8000</c>) under LB, and F5 (<c>0x74</c>), all within the game's keyboard and
    /// pad reads on build 548ddc95… (Steam build 18330018, docs/raw-sources/pad-and-keyboard-state-2026-11-16.md);
    /// whether the game's field keyboard map uses Z or F5 is <c>[NEEDS VERIFICATION]</c>.</summary>
    public static SonarBindings Default { get; } = new(0x5A, 0x8000, 0x74);

    /// <summary>The bindings the settings file's <c>keys.field</c> object names, each missing or unusable one the
    /// default.</summary>
    public static SonarBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(
            settings.Binding("field", "sonarKey", Default.SonarKey),
            settings.Binding("field", "sonarButton", Default.SonarButton),
            settings.Binding("field", "reloadSoundsKey", Default.ReloadSoundsKey));
    }
}

/// <summary>The redesigned field sonar (#827, #928, maintainer decisions 2026-11-24): continuous per-thing steady
/// voices fixed in the stereo field, up to <see cref="MaxVoices"/> nearest things at once and at most
/// <see cref="MaxPerKind"/> of the same kind within the nearby list's radius (#931). People play a synthesized
/// voice-like murmur, objects a gentle shimmer and exits a soft filtered breeze (<see cref="NavSamples"/>; distinct
/// fallback pitches when sound files are off). Farther things play both quieter and duller (a distance low-pass), and
/// things on another floor (#650, moved into #928) shift higher and brighter above the player or lower and duller below
/// (<see cref="Nearby.HeightThreshold"/>). Path-finding beeps (<see cref="Beacon"/>, <see cref="RoutePings"/>) sit
/// outside the 3-voice cap on their own channels, while the sonar ducks to <see cref="NavFloor.DuckedPercent"/> under
/// them. Modes (<see cref="SonarMode"/>): always on (default), only while the sonar chord is held, or off.
/// <para>The idea of a field sonar comes from Arcana, the Persona 3 Reload accessibility mod
/// (https://github.com/ChipsAhoiMcCoy/arcana, ChipsAhoiMcCoy, Zlib); idea only, no code copied (CREDITS.md).</para>
/// </summary>
[FeatureSetting<FieldFeature>(FieldFeature.Sonar)]
public sealed class Sonar
{
    /// <summary>The most things the sonar voices at once (#928).</summary>
    public const int MaxVoices = 3;

    /// <summary>The most things of the same <see cref="SonarKind"/> voiced at once (#928).</summary>
    public const int MaxPerKind = 2;

    /// <summary>Length of each generated sonar loop in milliseconds (#928).</summary>
    public const long LoopMilliseconds = 2000;

    /// <summary>The volume at <see cref="Beacon.ArrivalDistance"/> or nearer, within the sound cue volume.</summary>
    public const int NearVolume = 85;

    /// <summary>The volume at the nearby list's radius.</summary>
    public const int FarVolume = 18;

    /// <summary>The low-pass cutoff at <see cref="Beacon.ArrivalDistance"/> or nearer: open across the broadband
    /// range.</summary>
    public const double NearCutoffHertz = CueWave.BroadbandHertz;

    /// <summary>The low-pass cutoff at the edge of the nearby list's radius (#928: farther means quieter and duller).
    /// </summary>
    public const double FarCutoffHertz = 1000;

    /// <summary>Playback pitch multiplier for a thing at or above <see cref="Nearby.HeightThreshold"/> (#928, from
    /// #650).</summary>
    public const double AbovePitch = 1.25;

    /// <summary>Playback pitch multiplier for a thing at or below <c>-HeightThreshold</c> (#928, from #650).</summary>
    public const double BelowPitch = 0.8;

    /// <summary>Low-pass ceiling for a thing well below the player (#928, from #650).</summary>
    public const double BelowCutoffHertz = 900;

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
            "while the sonar key or pad chord is held.",
        Order = 90,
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
    private readonly Action<string>? log;
    private readonly NamesTable names;
    private readonly FreeRoamGate roam;
    private readonly NavFloor? floor;
    private readonly NavSamples samples;
    private readonly CuePlacement placement;
    private readonly Slot[] slots = [new(), new(), new()];
    private readonly HashSet<string> heard = new(StringComparer.Ordinal);
    private List<FieldUnit> active = [];
    private int? heardMap;
    private bool scanned;
    private long scannedAt;

    /// <summary>Continuous sonar over <paramref name="field"/> on <paramref name="cues"/>' three sonar channels, timed
    /// by <paramref name="milliseconds"/>, gated by <paramref name="on"/> and <paramref name="mode"/> (with
    /// <paramref name="chordHeld"/> for <see cref="SonarMode.Held"/>), looking out to <paramref name="radius"/> game
    /// units (#931). <paramref name="listener"/>, when it gives a pose, is where it is heard from instead of the player:
    /// the map cursor's (#1028, <see cref="MapCursor.Listener"/>).</summary>
    public Sonar(
        IFieldReads field, ICuePlayer cues, Func<long> milliseconds, Func<bool> on, Action<string>? log = null,
        NamesTable? names = null, NavFloor? floor = null, NavSamples? samples = null, CuePlacement? placement = null,
        Func<SonarMode>? mode = null, Func<bool>? chordHeld = null, Func<double>? radius = null,
        Func<FieldPose?>? listener = null)
    {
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
        NearbyKind.Chest or NearbyKind.Item or NearbyKind.Examine => SonarKind.Objects,
        NearbyKind.Door or NearbyKind.Exit => SonarKind.Exits,
        _ => null,
    };

    /// <summary>A kind's base pitch when playing synthesized tones: people E4, objects B5, exits E3, separated across
    /// octaves so they stay distinct even without sample files.</summary>
    public static double Hertz(SonarKind kind) => kind switch
    {
        SonarKind.People => 330,
        SonarKind.Objects => 988,
        _ => 165,
    };

    /// <summary>The volume for a ground <paramref name="distance"/> within <paramref name="maxRadius"/>:
    /// <see cref="NearVolume"/> at <see cref="Beacon.ArrivalDistance"/> or nearer, falling linearly to
    /// <see cref="FarVolume"/> at the radius.</summary>
    public static int Volume(double distance, double maxRadius = Nearby.Radius)
    {
        var span = Math.Max(1, maxRadius - Beacon.ArrivalDistance);
        var t = Math.Clamp((distance - Beacon.ArrivalDistance) / span, 0, 1);
        return NearVolume - (int)Math.Round((NearVolume - FarVolume) * t);
    }

    /// <summary>The low-pass cutoff for a ground <paramref name="distance"/> within <paramref name="maxRadius"/> and a
    /// vertical offset <paramref name="height"/> (#928: farther is duller; above is brighter, below is duller).
    /// </summary>
    public static double CutoffHertz(double distance, double height = 0, double maxRadius = Nearby.Radius)
    {
        var span = Math.Max(1, maxRadius - Beacon.ArrivalDistance);
        var t = Math.Clamp((distance - Beacon.ArrivalDistance) / span, 0, 1);
        var cutoff = NearCutoffHertz * Math.Pow(FarCutoffHertz / NearCutoffHertz, t);
        if (height >= Nearby.HeightThreshold)
        {
            return Math.Min(NearCutoffHertz, cutoff * 1.6);
        }
        if (height <= -Nearby.HeightThreshold)
        {
            return Math.Min(cutoff, BelowCutoffHertz);
        }
        return cutoff;
    }

    /// <summary>The pitch multiplier for a vertical offset <paramref name="height"/> (#928, moved from #650): higher
    /// above <see cref="Nearby.HeightThreshold"/>, lower below <c>-HeightThreshold</c>, 1 on the same level.</summary>
    public static double PitchForHeight(double height) =>
        height >= Nearby.HeightThreshold ? AbovePitch : height <= -Nearby.HeightThreshold ? BelowPitch : 1.0;

    /// <summary>Picks up to <see cref="MaxVoices"/> nearest sonar-eligible things within <paramref name="maxRadius"/>
    /// of <paramref name="view"/>, with at most <see cref="MaxPerKind"/> of any one <see cref="SonarKind"/> (#928).
    /// </summary>
    public static IReadOnlyList<FieldUnit> Select(FieldView view, double maxRadius)
    {
        ArgumentNullException.ThrowIfNull(view);
        var picked = new List<FieldUnit>(MaxVoices);
        var counts = new int[Enum.GetValues<SonarKind>().Length];
        foreach (var thing in Nearby.AllWithin(view, radius: maxRadius))
        {
            if (KindOf(thing.Unit.Says) is not { } kind)
            {
                continue;
            }
            if (counts[(int)kind] >= MaxPerKind)
            {
                continue;
            }
            counts[(int)kind]++;
            picked.Add(thing.Unit);
            if (picked.Count == MaxVoices)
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
                    active = [.. Select(viewAtListener, maxRadius)];
                }
                Voice(pose.Value, maxRadius);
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
    private void Voice(FieldPose pose, double maxRadius)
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
            var height = unit.Y - pose.Y;
            var volume = Volume(distance, maxRadius) * share / 100;
            if (volume <= 0)
            {
                if (slots[index].Key is not null)
                {
                    slots[index].Clear();
                    cues.Silence(VoiceChannels[index]);
                }
                continue;
            }
            var pitch = PitchForHeight(height);
            var cutoff = CutoffHertz(distance, height, maxRadius);
            var sample = samples.For(kind);
            var baseTone = new HeldTone(
                Hertz(kind) * pitch, 0, volume, sample, Loops: true, Broadband: true, CutoffHertz: cutoff,
                Pitch: pitch);
            var placed = placement.Toward(baseTone, pose, unit.X, unit.Y, unit.Z);
            slots[index].Key = key;
            if (slots[index].Tone != placed)
            {
                slots[index].Tone = placed;
                cues.Hold(VoiceChannels[index], placed);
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

    private sealed class Slot
    {
        public string? Key { get; set; }

        public HeldTone? Tone { get; set; }

        public void Clear()
        {
            Key = null;
            Tone = null;
        }
    }
}

/// <summary>Drives the sonar's held-mode chord and the A/B sound-bank reload key in free roam (#928).</summary>
[FeatureSetting<FieldFeature>(FieldFeature.Sonar, FieldFeature.SoundFiles)]
public sealed class SonarControls : IInputControls
{
    private readonly Lock gate = new();
    private readonly Func<SonarBindings> bindings;
    private readonly Func<FieldBindings> fieldBindings;
    private readonly Func<FieldFeature, bool> isOn;
    private readonly Func<SonarMode> mode;
    private readonly Sonar sonar;
    private readonly Func<string>? reload;
    private readonly IAnnouncer announcer;
    private readonly FreeRoamGate roam;
    private readonly HashSet<int> padHolding = [];
    /// <summary>What is said when the reload key's read fails; the sounds already loaded keep playing.</summary>
    public const string ReloadFailedText = "Sounds not reloaded, the old ones still play";

    private readonly Func<Func<string>, Task<string>> run;
    private bool keyHeld;
    private bool reloadWasDown;
    private Task<string>? reloading;

    /// <summary>The sonar's hold chord and the reload key. <paramref name="reload"/> re-reads the sound files and returns
    /// the active set's name; it runs through <paramref name="run"/> (<c>Task.Run</c> when null),
    /// off the game's input thread, as the beacon's route plans do, and its result is said on a later read once done.
    /// </summary>
    public SonarControls(
        Func<SonarBindings> bindings, Func<FieldBindings> fieldBindings, Func<FieldFeature, bool> isOn,
        Func<SonarMode> mode, Sonar sonar, IAnnouncer announcer, IFieldReads field, Func<string>? reload = null,
        Func<Func<string>, Task<string>>? run = null)
    {
        this.run = run ?? Task.Run;
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(fieldBindings);
        ArgumentNullException.ThrowIfNull(isOn);
        ArgumentNullException.ThrowIfNull(mode);
        ArgumentNullException.ThrowIfNull(sonar);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(field);
        this.bindings = bindings;
        this.fieldBindings = fieldBindings;
        this.isOn = isOn;
        this.mode = mode;
        this.sonar = sonar;
        this.announcer = announcer;
        this.reload = reload;
        roam = new FreeRoamGate(field);
    }

    /// <summary>Whether the sonar hold key or pad chord is currently held in free roam.</summary>
    public bool ChordHeld
    {
        get
        {
            lock (gate)
            {
                return keyHeld || padHolding.Count > 0;
            }
        }
    }

    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            sonar.Tick();
            return buttons;
        }
        var b = bindings();
        var f = fieldBindings();
        var wantHold = isOn(FieldFeature.Sonar) && mode() == SonarMode.Held && f.HoldButtons != 0 && b.SonarButton != 0;
        var held = wantHold && (buttons & (f.HoldButtons | b.SonarButton)) == (f.HoldButtons | b.SonarButton) &&
            roam.Open();
        lock (gate)
        {
            if (held)
            {
                padHolding.Add(pad);
            }
            else
            {
                padHolding.Remove(pad);
            }
        }
        sonar.Tick();
        return held ? buttons & ~b.SonarButton : buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var b = bindings();
        var sonarHoldWanted = isOn(FieldFeature.Sonar) && mode() == SonarMode.Held && b.SonarKey != 0;
        var sonarDown = sonarHoldWanted && keys.Contains(b.SonarKey);
        var reloadWanted = reload is not null && isOn(FieldFeature.SoundFiles) && b.ReloadSoundsKey != 0;
        var reloadDown = reloadWanted && keys.Contains(b.ReloadSoundsKey);
        var roaming = (sonarDown || reloadDown) && roam.Open();
        string? reloaded = null;
        lock (gate)
        {
            keyHeld = sonarDown && roaming;
            // One reload at a time; a press while one runs is dropped.
            if (reloadDown && roaming && !reloadWasDown && reload is not null && reloading is null)
            {
                reloading = run(reload);
            }
            reloadWasDown = reloadDown && roaming;
            if (reloading is { IsCompleted: true } done)
            {
                reloading = null;
                // A failed read leaves the old sounds in place and says so.
                reloaded = done.IsCompletedSuccessfully ? $"Sounds reloaded, set {done.Result}" : ReloadFailedText;
                _ = done.Exception;
            }
        }
        if (reloaded is not null)
        {
            announcer.Announce(new Announcement(reloaded, Interrupt: true));
        }
        sonar.Tick();
        if (!roaming)
        {
            return keys;
        }
        return [.. keys.Where(k =>
            !(sonarDown && k == b.SonarKey) && !(reloadDown && k == b.ReloadSoundsKey))];
    }
}
