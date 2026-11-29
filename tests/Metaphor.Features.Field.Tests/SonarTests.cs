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
        radius: () => radius);

    [Fact]
    public void EachKindHasItsOwnTimbreAndEnemiesAreLeftOut()
    {
        Assert.Equal(3, Enum.GetValues<SonarKind>().Select(Sonar.Hertz).Distinct().Count());
        Assert.Equal(SonarKind.People, Sonar.KindOf(NearbyKind.Person));
        Assert.Equal(SonarKind.Objects, Sonar.KindOf(NearbyKind.Chest));
        Assert.Equal(SonarKind.Objects, Sonar.KindOf(NearbyKind.Item));
        Assert.Equal(SonarKind.Objects, Sonar.KindOf(NearbyKind.Examine));
        Assert.Equal(SonarKind.Exits, Sonar.KindOf(NearbyKind.Door));
        Assert.Equal(SonarKind.Exits, Sonar.KindOf(NearbyKind.Exit));
        Assert.Null(Sonar.KindOf(NearbyKind.Enemy));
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
    public void VoicesUpToThreeNearestWithAtMostTwoOfAKindInsideRadius()
    {
        field.Pose = new FieldPose(0, 0, 0, 0, CameraHeading: 0);
        field.Units =
        [
            new FieldUnit(FieldKind.Enemy, 0, 0, 100, Id: "e1"),
            new FieldUnit(FieldKind.Person, 200, 0, 0, Id: "p1"),
            new FieldUnit(FieldKind.Person, -300, 0, 0, Id: "p2"),
            new FieldUnit(FieldKind.Person, 0, 0, 400, Id: "p3"),
            new FieldUnit(FieldKind.Door, 0, 0, 800, Id: "d1"),
            new FieldUnit(FieldKind.Chest, 0, 0, 900, Id: "c1"),
        ];

        sonar.Tick();

        // p1 (left), p2 (right), and d1 (ahead) sound continuously; p3 is skipped (cap of 2 People), c1 is 4th.
        var v0 = cues.Now(ToneChannel.Sonar);
        var v1 = cues.Now(ToneChannel.SonarSecond);
        var v2 = cues.Now(ToneChannel.SonarThird);
        Assert.NotNull(v0);
        Assert.NotNull(v1);
        Assert.NotNull(v2);
        Assert.True(v0.Value.Loops);
        Assert.Equal(-1, v0.Value.Pan, 6);
        Assert.Equal(1, v1.Value.Pan, 6);
        Assert.Equal(0, v2.Value.Pan, 6);
        Assert.Equal(Sonar.Hertz(SonarKind.Exits), v2.Value.Hertz);

        // Shrinking the radius drops d1 (at 800) and silences its channel while keeping p1 and p2 steady.
        radius = 500;
        now += Sonar.ScanMilliseconds;
        sonar.Tick();
        Assert.NotNull(cues.Now(ToneChannel.Sonar));
        Assert.NotNull(cues.Now(ToneChannel.SonarSecond));
        Assert.Null(cues.Now(ToneChannel.SonarThird));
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

        sonar.Tick();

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
        var withFiles = new Sonar(field, cues, () => now, () => on, samples: samples);
        field.Units = [new FieldUnit(FieldKind.Person, 300, 0, 0, Id: "a")];

        withFiles.Tick();
        var voiced = cues.Now(ToneChannel.Sonar)!.Value;
        Assert.Same(NavSamplesTests.Shipped.Find("sonar-people.wav"), voiced.Sample);
        Assert.True(voiced.Loops);

        filesOn = false;
        now += Sonar.ScanMilliseconds;
        withFiles.Tick();
        Assert.Null(cues.Now(ToneChannel.Sonar)!.Value.Sample);
    }

    // #904: in tiers the distance picks one of three ping loops at a fixed volume, with the distance filter open.
    [Fact]
    public void InTiersTheDistancePicksATierLoopAtItsFixedVolume()
    {
        var samples = new NavSamples(NavSamplesTests.Shipped, () => true);
        var tiered = new Sonar(field, cues, () => now, () => on, samples: samples, tiers: () => true);
        field.Units = [new FieldUnit(FieldKind.Person, 2800, 0, 0, Id: "a")];

        tiered.Tick();
        var far = cues.Now(ToneChannel.Sonar)!.Value;
        Assert.Same(NavSamplesTests.Shipped.Find("tier-far.wav"), far.Sample);
        Assert.Equal(DistanceTiers.SonarVolume(DistanceTier.Far), far.Volume);
        Assert.Equal(Sonar.NearCutoffHertz, far.CutoffHertz);

        field.Units = [new FieldUnit(FieldKind.Chest, 300, 0, 0, Id: "a")];
        now += Sonar.ScanMilliseconds;
        tiered.Tick();
        var close = cues.Now(ToneChannel.Sonar)!.Value;
        Assert.Same(NavSamplesTests.Shipped.Find("tier-close.wav"), close.Sample);
        Assert.Equal(Sonar.NearVolume, close.Volume);
        Assert.Equal(DistanceTiers.SonarPitch(SonarKind.Objects), close.Pitch);
    }

    // #904: with the sound files off the steady tone steps in volume, 55 through the middle third whatever the distance.
    [Fact]
    public void InTiersWithoutSoundFilesTheSteadyToneStepsInVolume()
    {
        var tiered = new Sonar(field, cues, () => now, () => on, tiers: () => true);
        field.Units = [new FieldUnit(FieldKind.Person, 1300, 0, 0, Id: "a")];
        tiered.Tick();
        Assert.Equal(55, cues.Now(ToneChannel.Sonar)!.Value.Volume);
        Assert.Null(cues.Now(ToneChannel.Sonar)!.Value.Sample);

        field.Units = [new FieldUnit(FieldKind.Person, 1900, 0, 0, Id: "a")];
        now += Sonar.ScanMilliseconds;
        tiered.Tick();
        Assert.Equal(55, cues.Now(ToneChannel.Sonar)!.Value.Volume);
    }

    [Theory]
    [InlineData(0.0, DistanceTier.Close)]
    [InlineData(0.3, DistanceTier.Close)]
    [InlineData(1.0 / 3, DistanceTier.Medium)]
    [InlineData(0.5, DistanceTier.Medium)]
    [InlineData(2.0 / 3, DistanceTier.Far)]
    [InlineData(0.7, DistanceTier.Far)]
    [InlineData(1.0, DistanceTier.Far)]
    public void TheTiersSplitTheRangeInThirds(double fraction, DistanceTier tier) =>
        Assert.Equal(tier, DistanceTiers.Of(fraction));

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
