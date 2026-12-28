using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The scan pulse's key and pad chord (#2287), in the settings file's <c>keys.field</c>. Buttons are bits of
/// the game's 16-bit pad mask; keys are Windows virtual-key codes.</summary>
/// <param name="Key">The key that sends a scan.</param>
/// <param name="Buttons">The pad chord for it, or 0 for none.</param>
public sealed record ScanPulseBindings(int Key, int Buttons)
{
    /// <summary>LT and RT, the settings menu's and the help's held pair (<c>menus.chordButtons</c>), which those hold
    /// back from the game; never hidden here.</summary>
    public const int Layer = 0x0100 | 0x0200;

    /// <summary>Page Down (<c>0x22</c>), and LT with RT, then X (<c>0x8000</c>). The mod's own choices (#2287). Page
    /// Down sits under End, the sonar's quick toggle, in the same block as Home (enemy weaknesses) and Delete (clear
    /// the bumps); Insert, the other free key there, is the screen reader's own modifier in NVDA. The game's default
    /// keyboard map gives no action Page Down (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md, game build
    /// 548ddc95…, Steam build 18330018; action 94 is missing from it, so that it isn't either is [NEEDS VERIFICATION]).
    /// On the pad, every LB and RB chord is taken in free roam, and LB with RB is the speech switch there too
    /// (<c>DialogueControls</c>); under LT and RT, X is the one face button no place uses, and X is the sonar's own
    /// button (LB with X holds it), so the scan is "the sonar's X" on the other layer, as the battle's HP and MP key took
    /// that layer when its LB layer was full (<c>BattleBindings.TriggersRight</c>). The masks are
    /// docs/raw-sources/pad-and-keyboard-state-2026-11-16.md's.</summary>
    public static ScanPulseBindings Default { get; } = new(0x22, Layer | 0x8000);

    /// <summary>The bindings the settings file's <c>keys.field</c> object names, each missing or unusable one the
    /// default.</summary>
    public static ScanPulseBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(
            settings.Binding("field", "scanPulseKey", Default.Key),
            settings.Binding("field", "scanPulseButtons", Default.Buttons));
    }
}

/// <summary>The scan pulse (#2287), testing: in free roam a press of its key or chord sends one ring out
/// (<see cref="ScanPulse"/>), and each thing it chose pings once from its direction as the ring reaches it, with the
/// sonar's sound for its kind (<see cref="NavSamples"/>), the wall's for a drop and the guidance beep's note for the
/// objective, quieter and duller farther off and higher or lower for height, as the sonar. The pings take turns on
/// their own two channels, so each rings on while the next starts; the continuous sonar stays quiet meanwhile
/// (<see cref="Sounding"/>). Nothing in range says "Nothing nearby". Leaving free roam, or turning it off, ends a scan.
/// The key, or the chord's X, is kept from the game.</summary>
[FeatureSetting<SoundFeature>(SoundFeature.ScanPulse)]
public sealed class ScanPulseControl : IInputControls
{
    /// <summary>Said when a scan finds nothing to ping.</summary>
    public const string NothingText = "Nothing nearby";

    /// <summary>The longest a ping lasts: two spacings, so with two channels a ping always ends before its channel
    /// plays the next but one.</summary>
    public const int LongestPingMilliseconds = 2 * ScanPulse.SpacingMilliseconds;

    /// <summary>How long an enemy's ping lasts: a piece of its held drone, faded in and out.</summary>
    public const int EnemyPingMilliseconds = 400;

    private static readonly ToneChannel[] PingChannels = [ToneChannel.ScanPulse, ToneChannel.ScanPulseSecond];

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly ICuePlayer cues;
    private readonly IAnnouncer announcer;
    private readonly Func<long> clock;
    private readonly Func<bool> on;
    private readonly Func<ScanPulseBindings> bindings;
    private readonly Func<double> radius;
    private readonly Func<SonarLimits> sonarLimits;
    private readonly Func<ScanPulseLimits> limits;
    private readonly FreeRoamGate roam;
    private readonly KeyPress pad = new();
    private IReadOnlyList<ScanPing> pings = [];
    private int next;
    private long startedAt;
    private long quietAt = long.MinValue;
    private int channel;
    private bool keyHeld;

    /// <summary>A scan of <paramref name="field"/> on <paramref name="cues"/>, saying an empty one through
    /// <paramref name="announcer"/>, timed by <paramref name="clock"/>, while <paramref name="on"/>, on
    /// <paramref name="bindings"/>, out to <paramref name="radius"/> (the sonar's range), with the sonar's volumes and
    /// pickup voice from <paramref name="sonarLimits"/> and its own time and cap from <paramref name="limits"/>.
    /// </summary>
    public ScanPulseControl(
        IFieldReads field, ICuePlayer cues, IAnnouncer announcer, Func<long> clock, Func<bool> on,
        Func<ScanPulseBindings> bindings, Func<double> radius, Func<SonarLimits> sonarLimits,
        Func<ScanPulseLimits> limits)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(radius);
        ArgumentNullException.ThrowIfNull(sonarLimits);
        ArgumentNullException.ThrowIfNull(limits);
        this.field = field;
        this.cues = cues;
        this.announcer = announcer;
        this.clock = clock;
        this.on = on;
        this.bindings = bindings;
        this.radius = radius;
        this.sonarLimits = sonarLimits;
        this.limits = limits;
        roam = new FreeRoamGate(field);
    }

    /// <summary>The ledges of a map, or none while they load or for a map without edges data
    /// (<see cref="EdgeCallouts.Loader"/>).</summary>
    public Func<int?, IReadOnlyList<Core.Navigation.LedgeLine>> Ledges { get; init; } = _ => [];

    /// <summary>Where the objective key would guide from a view's place, or null for nowhere.</summary>
    public Func<FieldView, FieldUnit?> Objective { get; init; } = _ => null;

    /// <summary>The names table, which says what each thing is, as the sonar and the nearby list read it (#687).
    /// </summary>
    public NamesTable Names { get; init; } = NamesTable.Empty;

    /// <summary>The sound <c>field.sightZoneSound</c> chooses for the enemy drone, read on each ping: an enemy pings
    /// with a short piece of it (#2458); the cello when omitted.</summary>
    public Func<SightZoneSound> EnemySound { get; init; } = () => SightZoneSound.Cello;

    /// <summary>The sound files, as the sonar plays them; plain tones when omitted.</summary>
    public NavSamples Samples { get; init; } = NavSamples.None;

    /// <summary>Where the pings come from, as the sonar's (#903, #650, #1035, #834).</summary>
    public CuePlacement Placement { get; init; } = CuePlacement.Plain;

    /// <summary>Where the scan is heard from instead of the player, as the sonar's: the map cursor's (#1028).</summary>
    public Func<FieldPose?> Listener { get; init; } = () => null;

    /// <summary>Hears each scan's pings (the field log); none when null.</summary>
    public Action<string>? Log { get; init; }

    /// <summary>Whether a scan is pinging now, or its last ping still rings: the continuous sonar stays quiet.</summary>
    public bool Sounding
    {
        get
        {
            lock (gate)
            {
                return next < pings.Count || clock() < quietAt;
            }
        }
    }

    /// <summary><paramref name="sonarOn"/>, but false while a scan is <see cref="Sounding"/>: the continuous sonar's
    /// switch, so it goes quiet under the pings and comes back after.</summary>
    public Func<bool> Quieting(Func<bool> sonarOn)
    {
        ArgumentNullException.ThrowIfNull(sonarOn);
        return () => sonarOn() && !Sounding;
    }

    /// <summary>Takes one read of the pad: plays any ping due, and a press of the chord in free roam sends a scan. The
    /// chord's X is hidden while held; LT and RT are left to the settings menu's hold.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        Advance();
        if (!made)
        {
            return buttons;
        }
        var chord = bindings().Buttons;
        var held = chord != 0 && KeyPress.HoldsChord(buttons, chord) && on() && roam.Open();
        bool start;
        lock (gate)
        {
            start = this.pad.Update(pad, held);
        }
        if (start)
        {
            Start();
        }
        return held ? buttons & ~(chord & ~ScanPulseBindings.Layer) : buttons;
    }

    /// <summary>Takes one read of the keys: plays any ping due, and a press of the key in free roam sends a scan; the
    /// key is hidden.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        Advance();
        var key = bindings().Key;
        var down = key != 0 && keys.Contains(key);
        bool pressed;
        lock (gate)
        {
            pressed = down && !keyHeld;
            keyHeld = down;
        }
        if (!down || !on() || !roam.Open())
        {
            return keys;
        }
        if (pressed)
        {
            Start();
        }
        return [.. keys.Where(k => k != key)];
    }

    // A new scan replaces one still pinging, silencing its last pings so the new ring starts clean.
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; the scan stays quiet.")]
    private void Start()
    {
        IReadOnlyList<ScanPing> planned;
        try
        {
            planned = Plan();
        }
        catch (Exception)
        {
            planned = [];
        }
        lock (gate)
        {
            pings = planned;
            next = 0;
            startedAt = clock();
            quietAt = long.MinValue;
            channel = 0;
        }
        foreach (var quiet in PingChannels)
        {
            cues.Silence(quiet);
        }
        if (planned.Count == 0)
        {
            announcer.Announce(new Announcement(NothingText, Interrupt: true));
            Log?.Invoke("scan pulse: nothing");
            return;
        }
        Log?.Invoke("scan pulse: " + string.Join(", ", planned.Select(ping => string.Create(
            CultureInfo.InvariantCulture, $"{ping.Thing.Kind}@{ping.At}ms/{ping.Thing.Distance:0}"))));
        Advance();
    }

    private IReadOnlyList<ScanPing> Plan()
    {
        if (field.Read() is not { } raw || (Listener() ?? field.ReadPose()) is not { } pose)
        {
            return [];
        }
        var view = Names.Apply(raw) with
        {
            X = pose.X,
            Y = pose.Y,
            Z = pose.Z,
            Heading = pose.Heading,
            CameraHeading = pose.CameraHeading,
            CameraPitch = pose.CameraPitch
        };
        var range = radius();
        var scan = limits();
        var things = ScanPulse.Gather(view, range, sonarLimits(), Ledges(view.MapId), Objective(view));
        return ScanPulse.Schedule(ScanPulse.Choose(things, scan.Pings), range, scan.Milliseconds);
    }

    // Plays each ping that has come due, from where the listener stands now; ends the scan out of free roam or off.
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; the scan stays quiet.")]
    private void Advance()
    {
        List<(ScanPing Ping, ToneChannel Channel)> due = [];
        var stop = false;
        lock (gate)
        {
            if (next >= pings.Count)
            {
                return;
            }
            if (!on() || !roam.Open())
            {
                pings = [];
                next = 0;
                quietAt = long.MinValue;
                stop = true;
            }
            else
            {
                var now = clock();
                // One ping per read: after a stall the rest move later, so two never start within the spacing.
                if (startedAt + pings[next].At <= now)
                {
                    due.Add((pings[next], PingChannels[channel]));
                    channel = (channel + 1) % PingChannels.Length;
                    next++;
                    if (next < pings.Count && startedAt + pings[next].At < now + ScanPulse.SpacingMilliseconds)
                    {
                        startedAt = now + ScanPulse.SpacingMilliseconds - pings[next].At;
                    }
                }
                if (next >= pings.Count && due.Count > 0)
                {
                    quietAt = now + LongestPingMilliseconds;
                }
            }
        }
        if (stop)
        {
            foreach (var quiet in PingChannels)
            {
                cues.Silence(quiet);
            }
            return;
        }
        try
        {
            if (due.Count > 0 && (Listener() ?? field.ReadPose()) is { } pose)
            {
                foreach (var (ping, voice) in due)
                {
                    if (Tone(ping.Thing, pose) is { } tone)
                    {
                        cues.Hold(voice, tone);
                    }
                }
            }
        }
        catch (Exception)
        {
            // Quiet this time; the next read tries the next ping.
        }
    }

    // Null for a ping whose volume settings make it silent, as the sonar skips one.
    private HeldTone? Tone(ScanThing thing, FieldPose pose)
    {
        var sonar = sonarLimits();
        var range = radius();
        var dx = thing.X - pose.X;
        var dz = thing.Z - pose.Z;
        var distance = Math.Sqrt((dx * dx) + (dz * dz));
        var height = thing.Y - pose.Y;
        var kind = ScanPulse.SonarKindOf(thing.Kind);
        var (file, hertz) = thing.Kind switch
        {
            ScanKind.Enemies => (Samples.SightZone(EnemySound()) ?? EnemyDrone.Tone, EnemyDrone.Hertz),
            ScanKind.Drop => (Samples.For(WallDirection.Ahead), WallTones.Hertz(WallDirection.Ahead)),
            ScanKind.Objective => ((CueSample?)null, Beacon.AheadHertz),
            _ => (Samples.For(kind!.Value), Sonar.Hertz(kind!.Value)),
        };
        var share = kind is { } voice ? (long)Sonar.VolumePercent(voice, sonar) * Sonar.LevelTrim(voice, Samples.ActiveSet) : 10000;
        // An enemy pings as loud as its drone would sound from there (#2458), the rest at the sonar's level.
        var volume = thing.Kind == ScanKind.Enemies
            ? SightZoneWarning.Volume(distance, sees: false)
            : (int)Math.Clamp(Sonar.Volume(distance, range, sonar.Loudest, sonar.Quietest) * share / 10000, 0, 100);
        if (volume <= 0)
        {
            return null;
        }
        // A file shaped whole (set 3) keeps its envelope unless it must be cut short; anything cut fades out.
        var whole = Samples.WholeMilliseconds(file);
        var length = thing.Kind == ScanKind.Enemies ? EnemyPingMilliseconds
            : Math.Min(LongestPingMilliseconds, whole ?? sonar.SoundMilliseconds);
        var sample = SonarBurst.Make(
            $"scan-{thing.Kind}", file, hertz, length, length, 0, 0, faded: whole is null || whole > length);
        var pitch = Sonar.PitchForHeight(height) * sonar.PitchRatio;
        var tone = new HeldTone(hertz * pitch, 0, volume, sample, Broadband: true,
            CutoffHertz: Sonar.CutoffHertz(distance, height, range), Pitch: pitch);
        return Placement.Toward(tone, pose, thing.X, thing.Y, thing.Z);
    }
}
