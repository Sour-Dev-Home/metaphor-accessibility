using Metaphor.Core.Cues;

namespace Metaphor.Features.Field.Tests;

/// <summary>Where the kit's positional cues sound from (#903, #650): muffled and a little quieter past the behind angle
/// while the behind-muffle is on, the pan narrowed by height while the height pan is on, and the plain frame otherwise.
/// </summary>
[Trait("Category", "Unit")]
public sealed class CuePlacementTests
{
    private static readonly HeldTone Tone = new(659, 0, 80, Broadband: true);

    private bool muffle = true;
    private int degrees = 100;
    private bool height;
    private bool nearField;
    private bool sharpCentre;
    private bool headShadow;
    private bool hrtf;

    private CuePlacement Placement =>
        new(() => muffle, () => degrees, () => height, () => nearField, () => sharpCentre, () => headShadow,
            () => hrtf);

    [Fact]
    public void APlacedToneCarriesItsDirectionAndTakesTheHrtfOnlyWhileItsSettingIsOn()
    {
        // #834: the setting switches the tone between the HRTF and the pan, read on every placement.
        var off = Placement.Place(Tone, 0.7, 0.2);
        Assert.False(off.Hrtf);

        hrtf = true;
        var on = Placement.Place(Tone, 0.7, 0.2);

        Assert.True(on.Hrtf);
        Assert.Equal(0.7, on.Bearing);
        Assert.Equal(0.2, on.Elevation);
        Assert.Equal(off with { Hrtf = true }, on);
    }

    [Theory]
    [InlineData(99, false)]
    [InlineData(101, true)]
    [InlineData(-101, true)]
    [InlineData(180, true)]
    [InlineData(-99, false)]
    [InlineData(0, false)]
    public void ASourcePastTheAngleIsMuffledAndALittleQuieter(double bearingDegrees, bool behind)
    {
        var placed = Placement.Place(Tone, bearingDegrees * Math.PI / 180);

        Assert.Equal(behind, placed.Muffled);
        Assert.Equal(behind ? 80 * CuePlacement.MuffledShare / 100 : 80, placed.Volume);
        Assert.Equal(CameraFrame.Pan(bearingDegrees * Math.PI / 180), placed.Pan, 12);
        Assert.True(placed.Broadband);
    }

    [Fact]
    public void TheAngleComesFromItsLimit()
    {
        degrees = 150;

        Assert.False(Placement.Place(Tone, 140 * Math.PI / 180).Muffled);
        Assert.True(Placement.Place(Tone, 160 * Math.PI / 180).Muffled);
        Assert.Equal(100, CuePlacement.MuffleDegrees.Default);
        Assert.Equal("field.behindMuffleDegrees", CuePlacement.MuffleDegrees.Path);
    }

    [Fact]
    public void OffNothingIsMuffledAndThePlainFrameIsThePlainPan()
    {
        muffle = false;

        Assert.Equal(Tone with { Pan = CameraFrame.Pan(Math.PI), Bearing = Math.PI }, Placement.Place(Tone, Math.PI));
        Assert.Equal(Tone with { Pan = -1, Bearing = Math.PI / 2, Elevation = Math.PI / 3 },
            CuePlacement.Plain.Place(Tone, Math.PI / 2, Math.PI / 3));
    }

    [Fact]
    public void TheHeightPanNarrowsTheSideBySourcesAboveAndBelow()
    {
        // A source at the left, 60° up: half the pan, only while the height pan is on.
        var pose = new FieldPose(0, 0, 0, 0, CameraHeading: 0);
        var up = 300 * Math.Sqrt(3);

        Assert.Equal(-1, Placement.Toward(Tone, pose, 300, up, 0).Pan, 6);
        height = true;
        Assert.Equal(-0.5, Placement.Toward(Tone, pose, 300, up, 0).Pan, 6);
        Assert.Equal(-0.5, Placement.Toward(Tone, pose, 300, -up, 0).Pan, 6);
    }

    [Fact]
    public void NearFieldPanSoftensPassingACloseThingAndKeepsFarThingsWide()
    {
        // #1035: walking along x=0 past a chest at (50, 0, 0) glides gently instead of snapping to -1.
        nearField = true;
        var pose = new FieldPose(0, 0, 0, 0, CameraHeading: 0);

        var closeBeside = Placement.Toward(Tone, pose, 50, 0, 0).Pan;
        var farBeside = Placement.Toward(Tone, pose, 3000, 0, 0).Pan;

        Assert.InRange(closeBeside, -0.25, -0.15);
        Assert.InRange(farBeside, -1.0, -0.99);
    }

    [Fact]
    public void SharpCentreAndHeadShadowApplyOnlyWhileTheirSettingsAreOn()
    {
        var slight = 5 * Math.PI / 180;
        var plain = Placement.Place(Tone, slight);
        Assert.False(plain.HeadShadow);

        sharpCentre = true;
        headShadow = true;
        var refined = Placement.Place(Tone, slight);

        Assert.True(refined.HeadShadow);
        Assert.True(Math.Abs(refined.Pan) > 2 * Math.Abs(plain.Pan));
    }
}
