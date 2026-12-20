using System.Buffers.Binary;

namespace Metaphor.Core;

/// <summary>The weather (#192): the value 0 to 9 that the getter <c>0x72a8d0</c> returns, and a short English word for
/// each. Game build 548ddc95… (Steam build 18330018).</summary>
/// <remarks>The getter caches its last result at <c>+0x1c</c> of the calendar object, with the keys it was computed for:
/// counters 30 and 31 at <c>+0xc</c> and <c>+0x10</c>, the day count at <c>+0x14</c> and the time of day at
/// <c>+0x18</c>, and a byte at <c>+8</c> that forces a recompute when it isn't 0. It returns the cached value without
/// computing anything when all five match (Ghidra 12.2, decompile 0x72a8d0, 2026-12-20). So a cache whose keys match
/// the game-data block's now is the value the game would return. The words follow the engine's own debug label table
/// that <c>0x745d00</c> indexes with the getter's result, cross-checked against the getter's callers that group the
/// values (docs/findings/deadline-countdown-and-weather-static.md). That they match the date panel's icon is
/// [NEEDS VERIFICATION] by ear.</remarks>
public static class GameWeather
{
    /// <summary>The bytes of the calendar object the cache spans, from its start.</summary>
    public const int CacheSize = 0x20;

    private const int Stale = 0x8;
    private const int Counter30At = 0xc;
    private const int Counter31At = 0x10;
    private const int DayCountAt = 0x14;
    private const int TimeAt = 0x18;
    private const int ValueAt = 0x1c;

    // Our own words, in value order. 8 and 9 are the engine's "final" clear and rain, which the getter's callers fold
    // apart from the rest; said as plain clear and rain.
    private static readonly string[] Words =
        ["clear", "cloudy", "rain", "sand", "thunderstorm", "heat wave", "snow", "storm", "clear", "rain"];

    /// <summary>The cached weather in <paramref name="cache"/>, the calendar object's first <see cref="CacheSize"/>
    /// bytes, when its keys are the game's now and it isn't marked for a recompute; else null.</summary>
    public static int? FromCache(ReadOnlySpan<byte> cache, int counter30, int counter31, int dayCount, int time)
    {
        if (cache.Length < CacheSize || cache[Stale] != 0 ||
            Int(cache, Counter30At) != counter30 || Int(cache, Counter31At) != counter31 ||
            Int(cache, DayCountAt) != dayCount || Int(cache, TimeAt) != time)
        {
            return null;
        }
        var value = Int(cache, ValueAt);
        return value is >= 0 and < 10 ? value : null;
    }

    /// <summary>The word said for weather <paramref name="value"/>, or null for a value outside 0 to 9.</summary>
    public static string? Word(int value) => value is >= 0 and < 10 ? Words[value] : null;

    private static int Int(ReadOnlySpan<byte> cache, int at) => BinaryPrimitives.ReadInt32LittleEndian(cache[at..]);
}
