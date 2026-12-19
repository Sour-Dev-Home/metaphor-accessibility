using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The continuous field sonar (#827, #928): up to 3 nearest things at once (at most 2 of a kind) within the
/// nearby list's radius, steady looping timbres fixed to each thing's stereo bearing, quieter and duller farther off,
/// higher/brighter above and lower/duller below, and three modes (always, held chord, off).</summary>
[Trait("Category", "Unit")]
public sealed class SonarTests
{
    private const int KeyZ = 0x5A;
    private const int KeyF5 = 0x74;
    private const int LB = 0x0400;
    private const int X = 0x8000;

    private readonly NavField field = new();
    private readonly ChannelCues cues = new();
    private readonly List<string> logged = [];
    private readonly bool on = true;
    private SonarMode mode = SonarMode.Always;
    private bool chordHeld;
    private double radius = Nearby.Radius;
    private long now = 1000;
    private readonly Sonar sonar;

    public SonarTests() => sonar = new Sonar(
        field, cues, () => now, () => on, logged.Add, mode: () => mode, chordHeld: () => chordHeld,
        radius: () => radius, limits: () => TestLimits.Baseline with { PerKind = 1 });

    [Fact]
    public void EachKindHasItsOwnTimbre()
    {
        Assert.Equal(5, Enum.GetValues<SonarKind>().Select(Sonar.Hertz).Distinct().Count());
        Assert.Equal(SonarKind.People, Sonar.KindOf(NearbyKind.Person));
        Assert.Equal(SonarKind.Pickups, Sonar.KindOf(NearbyKind.Chest));
        Assert.Equal(SonarKind.Pickups, Sonar.KindOf(NearbyKind.Item));
        Assert.Equal(SonarKind.Objects, Sonar.KindOf(NearbyKind.Examine));
        Assert.Equal(SonarKind.Exits, Sonar.KindOf(NearbyKind.Door));
        Assert.Equal(SonarKind.Exits, Sonar.KindOf(NearbyKind.Exit));
        Assert.Equal(SonarKind.Enemies, Sonar.KindOf(NearbyKind.Enemy));
    }

    [Fact]
    public void FartherThingsAreBothQuieterAndDuller()
    {
        Assert.Equal(Sonar.NearVolume, Sonar.Volume(0));
        Assert.Equal(Sonar.NearVolume, Sonar.Volume(Beacon.ArrivalDistance));
        Assert.Equal(Sonar.FarVolume, Sonar.Volume(Nearby.Radius));
        Assert.True(Sonar.Volume(400) > Sonar.Volume(2200));

        Assert.Equal(Sonar.NearCutoffHertz, Sonar.CutoffHertz(0), 6);
        Assert.Equal(Sonar.FarCutoffHertz, Sonar.CutoffHertz(Nearby.Radius), 6);
        Assert.True(Sonar.CutoffHertz(400) > Sonar.CutoffHertz(2200));
    }

    [Fact]
    public void VoicesUpToThreeNearestWithOneOfAKindWhenPerKindIsOne()
    {
        field.Pose = new FieldPose(0, 0, 0, 0, CameraHeading: 0);
        field.Units =
        [
            new FieldUnit(FieldKind.Enemy, 0, 0, 100, Id: "e1"),
            new FieldUnit(FieldKind.Person, 200, 0, 0, Id: "p1"),
            new FieldUnit(FieldKind.Person, -300, 0, 0, Id: "p2"),
            new FieldUnit(FieldKind.Person, 0, 0, 400, Id: "p3"),
            new FieldUnit(FieldKind.Door, 0, 0, 800, Id: "d1"),
            new FieldUnit(FieldKind.Chest, 0, 0, 900, Id: "c1", Opened: true),
        ];

        sonar.Tick();

        // One of a kind (#1110): p1 (left, the nearest person), d1 (ahead) and c1 (ahead) sound; p2 and p3 are skipped.
        var v0 = cues.Now(ToneChannel.Sonar);
        var v1 = cues.Now(ToneChannel.SonarSecond);
        var v2 = cues.Now(ToneChannel.SonarThird);
        Assert.NotNull(v0);
        Assert.NotNull(v1);
        Assert.NotNull(v2);
        Assert.True(v0.Value.Loops);
        Assert.Equal(-1, v0.Value.Pan, 6);
        Assert.Equal(0, v1.Value.Pan, 6);
        Assert.Equal(Sonar.Hertz(SonarKind.Exits), v1.Value.Hertz);
        Assert.Equal(Sonar.Hertz(SonarKind.Objects), v2.Value.Hertz);

        // Shrinking the radius drops d1 (at 800) and c1 and silences their channels while keeping p1 steady.
        radius = 500;
        now += Sonar.ScanMilliseconds;
        sonar.Tick();
        Assert.NotNull(cues.Now(ToneChannel.Sonar));
        Assert.Null(cues.Now(ToneChannel.SonarSecond));
        Assert.Null(cues.Now(ToneChannel.SonarThird));
    }

    // #1541: the people sonar sounds only people the player can talk to.
    [Fact]
    public void APasserByIsNotSoundedButATalkablePersonIs()
    {
        var passer = new FieldUnit(FieldKind.Person, 0, 0, 50, Id: "npc-2-1");
        var talker = new FieldUnit(FieldKind.Person, 0, 0, 200, Id: "npc-0-1", TalkPrompt: true);
        var view = new FieldView(0, 0, 0, 0, [passer, talker]);

        Assert.Equal([talker], Sonar.Select(view, Nearby.Radius, perKind: 2, voices: 3));
    }

    // #1215: the exit that leads on takes the exit voice ahead of a nearer door, while it is within range.
    [Fact]
    public void TheExitThatLeadsOnIsHeardBeforeTheNearestDoor()
    {
        var door = new FieldUnit(FieldKind.Door, 0, 0, 100, Id: "d1");
        var person = new FieldUnit(FieldKind.Person, 200, 0, 0, Id: "p1");
        var view = new FieldView(0, 0, 0, 0, [door, person]);
        var leadsOn = new FieldUnit(FieldKind.Door, 0, 0, 900, "the exit that leads on", Id: "exit-leads-on", Called: NearbyKind.Exit);

        Assert.Equal([leadsOn, person], Sonar.Select(view, Nearby.Radius, perKind: 1, voices: 3, leadsOn));
        Assert.Equal([door, person], Sonar.Select(view, 500, perKind: 1, voices: 3, leadsOn));
        Assert.Equal([door, person], Sonar.Select(view, Nearby.Radius, perKind: 1, voices: 3));
    }

    [Fact]
    public void TheSonarAsksForTheExitThatLeadsOnEachScan()
    {
        field.Pose = new FieldPose(0, 0, 0, 0, CameraHeading: 0);
        field.Units = [new FieldUnit(FieldKind.Door, -100, 0, 0, Id: "d1")];
        var asked = 0;
        var leading = new Sonar(field, cues, () => now, () => on, logged.Add, mode: () => mode,
            limits: () => TestLimits.Baseline with { PerKind = 1 },
            leadsOn: _ =>
            {
                asked++;
                return new FieldUnit(FieldKind.Door, 300, 0, 0, Id: "exit-leads-on", Called: NearbyKind.Exit);
            });

        leading.Tick();

        // The exit at +x sounds on the left, as p1 does above; the door on the right is left out.
        Assert.Equal(1, asked);
        Assert.Equal(-1, cues.Now(ToneChannel.Sonar)!.Value.Pan, 6);
        Assert.Null(cues.Now(ToneChannel.SonarSecond));
    }

    // #1110, #1085: the defaults are two sounds per kind, a 3 s loop of 500 ms sounds 1 s apart, 70 loudest and 14 quietest.
    [Fact]
    public void TheDefaultsAreQuieterSlowerAndTwoSoundsPerKind()
    {
        var limits = TestLimits.Baseline;
        Assert.Equal(2, limits.PerKind);
        Assert.Equal(3, limits.Voices);
        Assert.Equal(3000, limits.LoopMilliseconds);
        Assert.Equal(Sonar.LoopMilliseconds, limits.LoopMilliseconds);
        Assert.Equal(1000, limits.SpacingMilliseconds);
        Assert.InRange(limits.SpacingMilliseconds, 300, int.MaxValue);
        Assert.InRange(limits.SoundMilliseconds, 400, 600);
        Assert.Equal(70, limits.Loudest);
        Assert.Equal(14, limits.Quietest);
        Assert.Equal(70, Sonar.Volume(0, Nearby.Radius, limits.Loudest, limits.Quietest));
        Assert.Equal(14, Sonar.Volume(Nearby.Radius, Nearby.Radius, limits.Loudest, limits.Quietest));
    }

    [Fact]
    public void EachSettingChangesItsLimit()
    {
        var settings = ModSettings.Parse(
            """
            { "limits": { "field": { "sonarPerKind": 2, "sonarLoop": 5, "sonarSpacing": 400, "sonarLength": 600,
              "sonarLoudest": 85, "sonarVoices": 2, "sonarQuietest": 30 } } }
            """,
            SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>())), _ => { });
        // Sampled, Grid and EnemyVoice are on by default (#1704, #1783); they are switches, not these limits.
        Assert.Equal(
            new SonarLimits(2, 2, 5000, 400, 600, 85, 30) { EnemyRange = 3000 },
            SonarLimits.From(settings) with { Sampled = false, Grid = false, EnemyVoice = false });
    }

    [Fact]
    public void ThePerKindLimitComesFromTheSetting()
    {
        field.Units =
        [
            new FieldUnit(FieldKind.Person, 200, 0, 0, Id: "p1"),
            new FieldUnit(FieldKind.Person, -300, 0, 0, Id: "p2"),
            new FieldUnit(FieldKind.Person, 0, 0, 400, Id: "p3"),
        ];
        sonar.Tick();
        Assert.NotNull(cues.Now(ToneChannel.Sonar));
        Assert.Null(cues.Now(ToneChannel.SonarSecond));

        var two = new Sonar(
            field, cues, () => now, () => on, limits: () => TestLimits.Baseline with { PerKind = 2 });
        two.Tick();
        Assert.NotNull(cues.Now(ToneChannel.SonarSecond));
        Assert.Null(cues.Now(ToneChannel.SonarThird));
    }

    // #1110: each voice's loop holds one faded sound, and the voices' sounds start at least the spacing apart.
    [Fact]
    public void EachVoicePlaysOneFadedSoundASpacingApartInTheLoop()
    {
        field.Units =
        [
            new FieldUnit(FieldKind.Person, 200, 0, 0, Id: "p1"),
            new FieldUnit(FieldKind.Door, 0, 0, 800, Id: "d1"),
            new FieldUnit(FieldKind.Chest, 0, 0, 900, Id: "c1"),
        ];
        EveryLoop().Tick();

        var limits = TestLimits.Baseline;
        var starts = new[] { ToneChannel.Sonar, ToneChannel.SonarSecond, ToneChannel.SonarThird }
            .Select(channel => cues.Now(channel)!.Value.Sample!)
            .Select(sample => (Start: StartOf(sample), Sample: sample))
            .ToList();
        // The loop is the setting's length and the sound the setting's length, silent elsewhere, fading at both ends.
        foreach (var (start, sample) in starts)
        {
            Assert.Equal(limits.LoopMilliseconds, sample.Milliseconds);
            var heard = sample.Samples.ToArray().Select((value, i) => (value, i)).Where(p => p.value != 0).ToList();
            Assert.InRange(heard.Count * 1000.0 / CueWave.SampleRate, limits.SoundMilliseconds - 5, limits.SoundMilliseconds);
            Assert.True(Math.Abs(heard[0].value) < 0.01f && Math.Abs(heard[^1].value) < 0.01f);
            Assert.True(heard.Max(p => Math.Abs(p.value)) > 0.1f);
            Assert.True(start >= 0);
        }
        var sorted = starts.Select(s => s.Start).OrderBy(x => x).ToList();
        Assert.All(sorted.Zip(sorted.Skip(1)), pair => Assert.True(pair.Second - pair.First >= 300));
    }

    // A voice that starts late is put on the loop's own clock, so its sound still falls its spacing from the others.
    [Fact]
    public void AVoiceStartingLateKeepsItsPlaceOnTheLoopClock()
    {
        now = 1000;
        var spaced = EveryLoop();
        field.Units = [new FieldUnit(FieldKind.Person, 200, 0, 0, Id: "p1")];
        spaced.Tick();
        var first = cues.Now(ToneChannel.Sonar)!.Value.Sample!;

        now = 1000 + 1400;
        field.Units =
        [
            new FieldUnit(FieldKind.Person, 200, 0, 0, Id: "p1"),
            new FieldUnit(FieldKind.Door, 0, 0, 800, Id: "d1"),
        ];
        spaced.Tick();
        Assert.Same(first, cues.Now(ToneChannel.Sonar)!.Value.Sample);
        var door = cues.Now(ToneChannel.SonarSecond)!.Value.Sample!;

        // Both sounds sit on the clock of 3000 ms loops: p1 (offset 0, began at 1000) sounds 2000 ms into its sample;
        // the door (offset 1000, began at 2400) sounds 1600 ms into its own, which is 1000 ms after p1's sound.
        Assert.InRange(StartOf(door), 1590, 1610);
        Assert.InRange(StartOf(first), 1990, 2010);
    }

    // Whatever the sliders allow, three voices keep their spacing: the longest sound and the shortest loop still fit.
    [Fact]
    public void TheSlidersNeverLetVoicesCollapseOntoOneOffset()
    {
        var tightest = TestLimits.Baseline with
        {
            LoopMilliseconds = SonarLimits.LoopSeconds.Min * 1000,
            SoundMilliseconds = SonarLimits.Length.Max,
            SpacingMilliseconds = SonarLimits.Spacing.Max,
        };
        var offsets = Enumerable.Range(0, 3).Select(i => Sonar.OffsetOf(i, tightest)).ToList();
        Assert.Equal([0, 1000, 2000], offsets);
    }

    // A sonar whose exits sound every loop, as before #1085's every-second-loop default, for the spacing tests.
    private Sonar EveryLoop() => new(
        field, cues, () => now, () => on, limits: () => TestLimits.Baseline with { ExitEvery = 1 });

    private static double StartOf(CueSample sample)
    {
        var samples = sample.Samples;
        for (var i = 0; i < samples.Length; i++)
        {
            if (samples[i] != 0)
            {
                return i * 1000.0 / CueWave.SampleRate;
            }
        }
        return -1;
    }

    // #950: a thing the game marks taken after the player used it stops sounding on the next scan.
    [Fact]
    public void ATakenThingStopsSoundingOnTheNextScan()
    {
        field.Units = [new FieldUnit(FieldKind.Chest, 0, 0, 300, Id: "c1")];
        sonar.Tick();
        Assert.NotNull(cues.Now(ToneChannel.Sonar));

        field.Units = [new FieldUnit(FieldKind.Chest, 0, 0, 300, Id: "c1", Taken: true)];
        now += Sonar.ScanMilliseconds;
        sonar.Tick();

        Assert.Null(cues.Now(ToneChannel.Sonar));
    }

    // #950: a pickup sounds as an object until its taken bit is set, then drops out on the next scan.
    [Fact]
    public void ATakenPickupStopsSoundingOnTheNextScan()
    {
        field.Units = [new FieldUnit(FieldKind.Pickup, 0, 0, 300, Id: "g1")];
        sonar.Tick();
        Assert.NotNull(cues.Now(ToneChannel.Sonar));

        field.Units = [new FieldUnit(FieldKind.Pickup, 0, 0, 300, Id: "g1", Taken: true)];
        now += Sonar.ScanMilliseconds;
        sonar.Tick();

        Assert.Null(cues.Now(ToneChannel.Sonar));
    }

    // #1028: a person 900 ahead is out of a 500 radius from the player, but heard from the map cursor 800 ahead.
    [Fact]
    public void AListenerPoseHearsFromThereInsteadOfThePlayer()
    {
        radius = 500;
        field.Pose = new FieldPose(0, 0, 0, 0, CameraHeading: 0);
        field.Units = [new FieldUnit(FieldKind.Person, 0, 0, 900, Id: "p1")];
        FieldPose? listener = null;
        var fromCursor = new Sonar(
            field, cues, () => now, () => on, radius: () => radius, listener: () => listener);

        fromCursor.Tick();
        Assert.Null(cues.Now(ToneChannel.Sonar));

        listener = new FieldPose(0, 0, 800, 0, CameraHeading: 0);
        now += Sonar.ScanMilliseconds;
        fromCursor.Tick();
        Assert.NotNull(cues.Now(ToneChannel.Sonar));
    }

    [Fact]
    public void StickyVoiceSlotsKeepEachThingOnItsChannelWhenDistancesCross()
    {
        field.Units =
        [
            new FieldUnit(FieldKind.Person, 300, 0, 0, Id: "person"),
            new FieldUnit(FieldKind.Door, -500, 0, 0, Id: "door"),
        ];
        sonar.Tick();
        Assert.Equal(Sonar.Hertz(SonarKind.People), cues.Now(ToneChannel.Sonar)!.Value.Hertz);
        Assert.Equal(Sonar.Hertz(SonarKind.Exits), cues.Now(ToneChannel.SonarSecond)!.Value.Hertz);

        // Player moves closer to the door than the person: neither voice swaps channels.
        field.Pose = new FieldPose(-400, 0, 0, 0, CameraHeading: 0);
        now += Sonar.ScanMilliseconds;
        sonar.Tick();

        Assert.Equal(Sonar.Hertz(SonarKind.People), cues.Now(ToneChannel.Sonar)!.Value.Hertz);
        Assert.Equal(Sonar.Hertz(SonarKind.Exits), cues.Now(ToneChannel.SonarSecond)!.Value.Hertz);
    }

    [Fact]
    public void ThreeModesSwitchCleanlyBetweenAlwaysHeldAndOff()
    {
        Assert.Equal((int)SonarMode.Always, Sonar.ModeLimit.From(ModSettings.Defaults));
        field.Units = [new FieldUnit(FieldKind.Person, 300, 0, 0, Id: "p1")];

        // Mode 1: Always.
        mode = SonarMode.Always;
        sonar.Tick();
        Assert.NotNull(cues.Now(ToneChannel.Sonar));

        // Mode 2: Held — silent until chord is held, then plays, then silences on release.
        mode = SonarMode.Held;
        sonar.Tick();
        Assert.Null(cues.Now(ToneChannel.Sonar));
        chordHeld = true;
        now += Sonar.ScanMilliseconds;
        sonar.Tick();
        Assert.NotNull(cues.Now(ToneChannel.Sonar));
        chordHeld = false;
        sonar.Tick();
        Assert.Null(cues.Now(ToneChannel.Sonar));

        // Mode 0: Off — stays silent even with chord held.
        mode = SonarMode.Off;
        chordHeld = true;
        sonar.Tick();
        Assert.Null(cues.Now(ToneChannel.Sonar));
    }

    [Fact]
    public void HeightShiftsSonarHigherAndBrighterAboveAndLowerAndDullerBelow()
    {
        // #928 (height moved from #650): above >= HeightThreshold, level, below <= -HeightThreshold.
        field.Units =
        [
            new FieldUnit(FieldKind.Chest, 0, 400, 400, Id: "up"),
            new FieldUnit(FieldKind.Chest, 0, 0, 400, Id: "mid"),
            new FieldUnit(FieldKind.Door, 0, -400, 400, Id: "down"),
        ];

        var two = new Sonar(
            field, cues, () => now, () => on, limits: () => TestLimits.Baseline with { PerKind = 2 });
        two.Tick();

        var above = cues.Now(ToneChannel.Sonar)!.Value;
        var level = cues.Now(ToneChannel.SonarSecond)!.Value;
        var below = cues.Now(ToneChannel.SonarThird)!.Value;
        Assert.Equal(Sonar.AbovePitch, above.Pitch);
        Assert.Equal(1.0, level.Pitch);
        Assert.Equal(Sonar.BelowPitch, below.Pitch);
        Assert.True(above.Hertz > level.Hertz);
        Assert.True(above.CutoffHertz > level.CutoffHertz);
        Assert.True(below.CutoffHertz <= Sonar.BelowCutoffHertz);
    }

    [Fact]
    public void WithSoundFilesOnEachKindLoopsItsGeneratedTimbre()
    {
        var filesOn = true;
        var samples = new NavSamples(NavSamplesTests.Shipped, () => filesOn);
        var withFiles = new Sonar(field, cues, () => now, () => on, samples: samples, limits: () => TestLimits.Baseline);
        field.Units = [new FieldUnit(FieldKind.Person, 300, 0, 0, Id: "a")];

        withFiles.Tick();
        var voiced = cues.Now(ToneChannel.Sonar)!.Value;
        // The file's sound is cut to one faded sound per loop (#1110), so the voice plays a shaped copy.
        Assert.NotNull(voiced.Sample);
        Assert.NotSame(NavSamplesTests.Shipped.Find("sonar-people.wav"), voiced.Sample);
        Assert.Equal(Sonar.LoopMilliseconds, voiced.Sample.Milliseconds);
        Assert.True(voiced.Loops);

        // With the files off the synthesized fallback is shaped the same way, from a sine at the kind's pitch.
        filesOn = false;
        now += Sonar.ScanMilliseconds;
        withFiles.Tick();
        var fallback = cues.Now(ToneChannel.Sonar)!.Value.Sample;
        Assert.NotNull(fallback);
        Assert.Equal(Sonar.LoopMilliseconds, fallback.Milliseconds);
        Assert.NotSame(voiced.Sample, fallback);
    }

    [Fact]
    public void SonarControlsDriveHeldChordAndReloadSoundSet()
    {
        var announcer = new RecordingAnnouncer();
        var reloaded = 0;
        mode = SonarMode.Held;
        field.Units = [new FieldUnit(FieldKind.Person, 300, 0, 0, Id: "p1")];
        SonarControls? controls = null;
        var heldSonar = new Sonar(
            field, cues, () => now, () => on, mode: () => mode, chordHeld: () => controls?.ChordHeld == true);
        controls = new SonarControls(
            () => SonarBindings.Default, () => FieldBindings.Default, _ => true, () => mode, heldSonar, announcer,
            field, () =>
            {
                reloaded++;
                return "B";
            }, run: work => Task.FromResult(work()));

        // Holding Z in Held mode hides Z and voices sonar; letting go silences it.
        Assert.Empty(controls.Keys([KeyZ]));
        Assert.NotNull(cues.Now(ToneChannel.Sonar));
        controls.Keys([]);
        Assert.Null(cues.Now(ToneChannel.Sonar));

        // Holding LB + X on the pad hides X and voices sonar.
        Assert.Equal(LB, controls.Pad(0, LB | X, made: true));
        Assert.NotNull(cues.Now(ToneChannel.Sonar));
        controls.Pad(0, LB, made: true);
        Assert.Null(cues.Now(ToneChannel.Sonar));

        // Pressing F5 reloads sounds and announces the active set.
        Assert.Empty(controls.Keys([KeyF5]));
        controls.Keys([]);
        Assert.Equal(1, reloaded);
        Assert.Equal(["Sounds reloaded, set B"], announcer.Said.Select(s => s.Text));
    }

    [Fact]
    public void TheReloadKeyReadsTheFilesOffTheInputThreadAndSaysTheSetOnceDone()
    {
        // #928 review: F5 hands the disk read to run, returns at once, and says the set on a read after it finishes.
        var announcer = new RecordingAnnouncer();
        var reloads = 0;
        Func<string>? handed = null;
        var finished = new TaskCompletionSource<string>();
        var controls = new SonarControls(
            () => SonarBindings.Default, () => FieldBindings.Default, _ => true, () => mode, sonar, announcer, field,
            () =>
            {
                reloads++;
                return "A";
            },
            run: work =>
            {
                handed = work;
                return finished.Task;
            });

        Assert.Empty(controls.Keys([KeyF5]));
        controls.Keys([]);
        controls.Keys([KeyF5]);
        controls.Keys([]);

        Assert.Equal(0, reloads);
        Assert.NotNull(handed);
        Assert.Empty(announcer.Said);

        finished.SetResult(handed!());
        controls.Keys([]);
        controls.Keys([]);

        Assert.Equal(1, reloads);
        Assert.Equal(["Sounds reloaded, set A"], announcer.Said.Select(s => s.Text));
    }

    [Fact]
    public void AReloadThatFailsSaysSo()
    {
        var announcer = new RecordingAnnouncer();
        var controls = new SonarControls(
            () => SonarBindings.Default, () => FieldBindings.Default, _ => true, () => mode, sonar, announcer, field,
            () => "A", run: _ => Task.FromException<string>(new IOException("unreadable")));

        controls.Keys([KeyF5]);

        Assert.Equal([SonarControls.ReloadFailedText], announcer.Said.Select(s => s.Text));
    }

    [Fact]
    public void AnF8MarkNotesTheSoundSetAndTheSonarsActiveSet()
    {
        // #928: "the active set logged at each F8 mark".
        field.Units = [new FieldUnit(FieldKind.Person, 300, 0, 0, Id: "p1")];
        sonar.Tick();
        var text = new StringWriter();
        var report = new ReportLog(text, () => 0, []);
        var samples = new NavSamples(NavSamplesTests.Shipped, () => true, () => 2);
        FieldModule.NoteMarks(report, samples, sonar, log: null);

        report.Mark(1);
        Assert.True(report.WaitForWrites(TimeSpan.FromSeconds(10)));

        Assert.Contains("mark sonar soundSet=B active=p1|-|-", text.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ASoundLongerThanItsFileIsSilentAfterTheFileEndsRatherThanStruckAgain()
    {
        // #1085: the designed files are 500 ms, field.sonarLength goes to 1000 ms; a wrap would strike the note twice.
        var file = CueSample.FromSamples("note.wav", [.. Enumerable.Repeat(0.5f, 441)]);

        var shaped = SonarBurst.Make("sonar-people", file, 330, 3000, 1000, 0, 0);

        Assert.Contains(shaped.Samples[..441].ToArray(), s => s != 0);
        Assert.All(shaped.Samples[441..].ToArray(), s => Assert.Equal(0, s));
    }

    [Fact]
    public void LeavingFreeRoamSilencesEverySonarVoiceImmediately()
    {
        field.Units = [new FieldUnit(FieldKind.Person, 300, 0, 0), new FieldUnit(FieldKind.Door, -300, 0, 0)];
        sonar.Tick();
        Assert.NotNull(cues.Now(ToneChannel.Sonar));
        Assert.NotNull(cues.Now(ToneChannel.SonarSecond));

        field.Roaming = false;
        sonar.Tick();

        Assert.Null(cues.Now(ToneChannel.Sonar));
        Assert.Null(cues.Now(ToneChannel.SonarSecond));
    }
}
