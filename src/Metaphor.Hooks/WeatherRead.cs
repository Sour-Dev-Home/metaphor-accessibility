using Metaphor.Core;

namespace Metaphor.Hooks;

/// <summary>Reads the weather the game last worked out (#192): the calendar object is the pointer at the global the
/// <c>.ecode</c> weather fold <c>WeatherFold</c> (<c>0x745cd0</c>) loads with <c>mov rcx,[rip+disp32]</c> (7 bytes) at
/// <c>+4</c>, <c>0x2ca3318</c> on this build, which it passes to the getter <c>0x72a8d0</c>. The getter's cache is the
/// object's first <see cref="GameWeather.CacheSize"/> bytes; it counts only while its keys equal counters 30 and 31 at
/// <c>G+0x233f4 + 4 × index</c> and the day count and time of day at <c>G+0x311e8</c> and <c>+0x311f0</c>, as the getter
/// itself compares them (<see cref="GameWeather.FromCache"/>; Ghidra 12.2, decompile 0x72a8d0, 0x3b0390 and 0x3b03e0,
/// 2026-12-20; docs/findings/deadline-countdown-and-weather-static.md). Game build 548ddc95… (Steam build 18330018).
/// Only read, through <see cref="ModuleMemoryReader"/>; nothing is hooked, called or written. [NEEDS VERIFICATION] in
/// memory.</summary>
internal sealed class WeatherRead : IReadsGlobal
{
    private static readonly GlobalSpec Spec = new(
        "weather", [GameBuilds.Steam18330018], "WeatherFold",
        LoadOffset: 0x4, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "the weather");

    // Set once by the loader before any hook goes live; a pointer-sized field is read and written whole.
    private nint global;

    public GlobalSpec Global => Spec;

    public void Locate(nint address) => global = address;

    /// <summary>The weather now, 0 to 9, from the getter's cache when its keys are the game's now, else null.</summary>
    public int? Value(GameDataRead data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var cache = new byte[GameWeather.CacheSize];
        if (global == 0 || ModuleMemoryReader.ReadPointer(global) is not { } calendar || calendar == 0 ||
            !ModuleMemoryReader.ReadBytes(calendar, cache) || data.WeatherKeys() is not { } keys)
        {
            return null;
        }
        return GameWeather.FromCache(cache, keys.Counter30, keys.Counter31, keys.DayCount, keys.Time);
    }
}

/// <summary>The game's calendar as the features read it (#192): the date and days left from the game-data block, the
/// weather from the getter's cache.</summary>
internal sealed class CalendarRead(GameDataRead data, WeatherRead weather) : IGameCalendar
{
    public GameDate? Today() => data.Today();

    public int? DaysLeft() => data.DaysLeft();

    public int? Weather() => weather.Value(data);
}
