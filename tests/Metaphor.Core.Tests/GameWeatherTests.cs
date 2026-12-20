using System.Buffers.Binary;

namespace Metaphor.Core.Tests;

/// <summary>The weather (#192): the value the getter <c>0x72a8d0</c> caches, read only while its keys match the game's
/// own, and the words for its ten values (docs/findings/deadline-countdown-and-weather-static.md).</summary>
[Trait("Category", "Unit")]
public sealed class GameWeatherTests
{
    private static readonly Keys Now = new(Counter30: 3, Counter31: 7, DayCount: 13, Time: 2);

    [Fact]
    public void ACurrentCacheGivesItsValue() =>
        Assert.Equal(2, GameWeather.FromCache(Cache(Now, value: 2), Now.Counter30, Now.Counter31, Now.DayCount, Now.Time));

    [Theory]
    [InlineData(4, 7, 13, 2)] // another counter 30
    [InlineData(3, 8, 13, 2)]
    [InlineData(3, 7, 14, 2)] // the next day, before the game asked again
    [InlineData(3, 7, 13, 3)] // the next time of day
    public void ACacheForOtherKeysIsUnknown(int counter30, int counter31, int day, int time) =>
        Assert.Null(GameWeather.FromCache(Cache(Now, value: 2), counter30, counter31, day, time));

    [Fact]
    public void ACacheMarkedStaleIsUnknown() =>
        Assert.Null(GameWeather.FromCache(
            Cache(Now, value: 2, stale: true), Now.Counter30, Now.Counter31, Now.DayCount, Now.Time));

    [Theory]
    [InlineData(-1)]
    [InlineData(10)]
    public void AValueOutsideTheTenIsUnknown(int value) =>
        Assert.Null(GameWeather.FromCache(Cache(Now, value), Now.Counter30, Now.Counter31, Now.DayCount, Now.Time));

    [Fact]
    public void AShortCopyIsUnknown() =>
        Assert.Null(GameWeather.FromCache(new byte[GameWeather.CacheSize - 1], 0, 0, 0, 0));

    [Theory]
    [InlineData(0, "clear")]
    [InlineData(1, "cloudy")]
    [InlineData(2, "rain")]
    [InlineData(3, "sand")]
    [InlineData(4, "thunderstorm")]
    [InlineData(5, "heat wave")]
    [InlineData(6, "snow")]
    [InlineData(7, "storm")]
    [InlineData(8, "clear")] // the engine's "final" clear
    [InlineData(9, "rain")] // and "final" rain
    public void EachValueHasAWord(int value, string word) => Assert.Equal(word, GameWeather.Word(value));

    [Theory]
    [InlineData(-1)]
    [InlineData(10)]
    public void AnUnknownValueHasNoWord(int value) => Assert.Null(GameWeather.Word(value));

    private static byte[] Cache(Keys keys, int value, bool stale = false)
    {
        var cache = new byte[GameWeather.CacheSize];
        cache[8] = stale ? (byte)1 : (byte)0;
        BinaryPrimitives.WriteInt32LittleEndian(cache.AsSpan(0xc), keys.Counter30);
        BinaryPrimitives.WriteInt32LittleEndian(cache.AsSpan(0x10), keys.Counter31);
        BinaryPrimitives.WriteInt32LittleEndian(cache.AsSpan(0x14), keys.DayCount);
        BinaryPrimitives.WriteInt32LittleEndian(cache.AsSpan(0x18), keys.Time);
        BinaryPrimitives.WriteInt32LittleEndian(cache.AsSpan(0x1c), value);
        return cache;
    }

    private sealed record Keys(int Counter30, int Counter31, int DayCount, int Time);
}
