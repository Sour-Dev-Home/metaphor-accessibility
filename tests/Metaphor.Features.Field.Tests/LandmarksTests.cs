using Metaphor.Core.Cues;

namespace Metaphor.Features.Field.Tests;

/// <summary>Landmarks (#905): a quiet chime from each of the nearest named exits in turn, at any distance.</summary>
[Trait("Category", "Unit")]
public sealed class LandmarksTests
{
    private readonly NavField field = new();
    private readonly ChannelCues cues = new();
    private bool on = true;
    private long now = 1000;
    private readonly Landmarks landmarks;

    public LandmarksTests() => landmarks = new Landmarks(field, cues, () => now, () => on);

    private static FieldUnit Exit(string name, float x, float z) =>
        new(FieldKind.Door, x, 0, z, Name: name, Id: name, Called: NearbyKind.Exit);

    [Fact]
    public void EachExitChimesInTurnFromFarOffAndEachChimeEnds()
    {
        // Both exits lie past the nearby list's radius; the person and the plain door never chime.
        field.Units =
        [
            Exit("Plaza", 5000, 0), Exit("Gate", -8000, 0), new(FieldKind.Person, 100, 0, 0, Id: "p"),
            new(FieldKind.Door, 0, 0, 200, Id: "d"),
        ];

        landmarks.Tick();
        var first = cues.Now(ToneChannel.Landmark)!.Value;
        Assert.Equal(Landmarks.Volume, first.Volume);
        Assert.NotEqual(0, first.Pan);

        now += Landmarks.RingMilliseconds;
        landmarks.Tick();
        Assert.Null(cues.Now(ToneChannel.Landmark));

        now = 1000 + Landmarks.ChimeMilliseconds;
        landmarks.Tick();
        var second = cues.Now(ToneChannel.Landmark)!.Value;
        Assert.Equal(-Math.Sign(first.Pan), Math.Sign(second.Pan));

        now = 1000 + (2 * Landmarks.ChimeMilliseconds);
        landmarks.Tick();
        Assert.Equal(Math.Sign(first.Pan), Math.Sign(cues.Now(ToneChannel.Landmark)!.Value.Pan));
    }

    [Fact]
    public void AMapWithNoNamedExitOrTheSettingOffStaysSilent()
    {
        field.Units = [new(FieldKind.Door, 0, 0, 200, Id: "d")];
        landmarks.Tick();
        Assert.DoesNotContain(cues.Calls, call => call.Channel == ToneChannel.Landmark);

        on = false;
        field.Units = [Exit("Plaza", 5000, 0)];
        now += Landmarks.ChimeMilliseconds;
        landmarks.Tick();
        Assert.DoesNotContain(cues.Calls, call => call.Channel == ToneChannel.Landmark);
    }

    [Fact]
    public void LeavingFreeRoamEndsARingingChime()
    {
        field.Units = [Exit("Plaza", 5000, 0)];
        landmarks.Tick();
        Assert.NotNull(cues.Now(ToneChannel.Landmark));

        field.Roaming = false;
        landmarks.Tick();
        Assert.Null(cues.Now(ToneChannel.Landmark));
    }

    [Fact]
    public void TheNearestFourExitsAreTheLandmarks()
    {
        var units = Enumerable.Range(1, 6).Select(i => Exit($"E{i}", i * 1000, 0)).Reverse().ToList();
        var view = new FieldView(0, 0, 0, 0, units);

        var picked = Landmarks.Select(view);

        Assert.Equal(["E1", "E2", "E3", "E4"], picked.Select(unit => unit.Name));
    }

    [Fact]
    public void ANamelessExitIsNoLandmarkAndTheTurnsGoInNameOrder()
    {
        var units = new List<FieldUnit>
        {
            new(FieldKind.Door, 500, 0, 0, Id: "n", Called: NearbyKind.Exit), Exit("Zoo", 1000, 0), Exit("Arch", 2000, 0),
        };

        var picked = Landmarks.Select(new FieldView(0, 0, 0, 0, units));

        Assert.Equal(["Arch", "Zoo"], picked.Select(unit => unit.Name));
    }

    [Fact]
    public void WithSoundFilesOnTheChimeIsTheGeneratedBell()
    {
        var withFiles = new Landmarks(field, cues, () => now, () => on,
            samples: new NavSamples(NavSamplesTests.Shipped, () => true));
        field.Units = [Exit("Plaza", 5000, 0)];

        withFiles.Tick();

        Assert.Same(NavSamplesTests.Shipped.Find(NavSamples.LandmarkFileName), cues.Now(ToneChannel.Landmark)!.Value.Sample);
    }
}
