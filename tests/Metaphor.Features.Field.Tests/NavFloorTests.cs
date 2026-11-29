using Metaphor.Core.Cues;

namespace Metaphor.Features.Field.Tests;

/// <summary>Balance between path-finding beeps and continuous ambient layers (#823, #928): while the guidance beep
/// guides or a route ping sounds, continuous sonar voices and wall tones duck so the beep stands out.</summary>
[Trait("Category", "Unit")]
public sealed class NavFloorTests
{
    private bool guiding;
    private long now = 1000;
    private readonly NavFloor floor;

    public NavFloorTests() => floor = new NavFloor(() => now, () => guiding);

    [Fact]
    public void AnOpenFloorLetsEverythingPlayAtFullShare()
    {
        Assert.True(floor.SonarMayPing());
        Assert.Equal(100, floor.SonarPercent());
        Assert.Equal(100, floor.WallPercent());
    }

    [Fact]
    public void TheGuidanceBeepDucksTheSonarAndTheWalls()
    {
        guiding = true;

        Assert.False(floor.SonarMayPing());
        Assert.Equal(NavFloor.DuckedPercent, floor.SonarPercent());
        Assert.Equal(NavFloor.DuckedPercent, floor.WallPercent());
    }

    [Fact]
    public void ARoutePingHoldsTheFloorForAWhile()
    {
        floor.Hold();
        now += NavFloor.PingHoldMilliseconds - 1;
        Assert.False(floor.SonarMayPing());
        Assert.Equal(NavFloor.DuckedPercent, floor.SonarPercent());
        Assert.Equal(NavFloor.DuckedPercent, floor.WallPercent());

        now += 1;

        Assert.True(floor.SonarMayPing());
        Assert.Equal(100, floor.SonarPercent());
        Assert.Equal(100, floor.WallPercent());
    }

    private static int Loud(double distance) =>
        Sonar.Volume(distance, Nearby.Radius, SonarLimits.Default.Loudest, SonarLimits.Default.Quietest);

    [Fact]
    public void TheContinuousSonarDucksWhileTheFloorIsHeldAndRecoversAfter()
    {
        var field = new NavField { Units = [new FieldUnit(FieldKind.Person, 300, 0, 0)] };
        var cues = new ChannelCues();
        var sonar = new Sonar(field, cues, () => now, () => true, floor: floor);
        guiding = true;

        sonar.Tick();
        var ducked = cues.Now(ToneChannel.Sonar)!.Value.Volume;
        Assert.Equal(Loud(300) * NavFloor.DuckedPercent / 100, ducked);

        guiding = false;
        sonar.Tick();

        Assert.Equal(Loud(300), cues.Now(ToneChannel.Sonar)!.Value.Volume);
    }
}
