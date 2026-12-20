namespace Metaphor.Features.Field.Tests;

/// <summary>The weather said after the date (#192), behind its testing setting, from the getter's cache
/// (<see cref="Core.GameWeather"/>); the dev log gets the raw value for the by-ear check.</summary>
[Trait("Category", "Unit")]
public sealed class SpokenWeatherTests
{
    private readonly List<string> log = [];

    [Fact]
    public void TheValueIsSaidAsItsWordWhileTheSettingIsOn()
    {
        var weather = SpokenWeather.Line(() => true, () => 6, log.Add);

        Assert.Equal("snow", weather());
        Assert.Equal(["weather value=6 said=snow (#192)"], log);
    }

    [Fact]
    public void NothingIsReadOrSaidWhileTheSettingIsOff()
    {
        var weather = SpokenWeather.Line(() => false, () => throw new InvalidOperationException("read"), log.Add);

        Assert.Null(weather());
        Assert.Empty(log);
    }

    [Fact]
    public void AnUnreadValueSaysNothingAndIsLogged()
    {
        var weather = SpokenWeather.Line(() => true, () => null, log.Add);

        Assert.Null(weather());
        Assert.Equal(["weather value=none said=none (#192)"], log);
    }

    [Fact]
    public void AFailedReadSaysNothing()
    {
        var weather = SpokenWeather.Line(() => true, () => throw new InvalidOperationException("unreadable"), log.Add);

        Assert.Null(weather());
        Assert.Equal(["weather value=none said=none (#192)"], log);
    }
}
