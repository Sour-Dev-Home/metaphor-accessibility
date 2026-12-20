using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core;

namespace Metaphor.Features.Field;

/// <summary>The weather said after the date (#192): the game's weather value, 0 to 9, as our own short word
/// (<see cref="GameWeather.Word"/>), such as "rain". The value is the one the weather getter last worked out for the
/// current day and time; before the game has asked for the new one there is none, and the date is said without it.
/// </summary>
public static class SpokenWeather
{
    /// <summary>The weather's word, read now while <paramref name="isOn"/> says the setting is on; null while it is off
    /// or the value can't be read. <paramref name="log"/> gets the raw value and the word for each read, for the by-ear
    /// check against the date panel's icon.</summary>
    public static Func<string?> Line(Func<bool> isOn, Func<int?> read, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(isOn);
        ArgumentNullException.ThrowIfNull(read);
        return () =>
        {
            if (!isOn())
            {
                return null;
            }
            var value = Read(read);
            var word = value is { } v ? GameWeather.Word(v) : null;
            log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"weather value={value?.ToString(CultureInfo.InvariantCulture) ?? "none"} said={word ?? "none"} (#192)"));
            return word;
        };
    }

    // A read that throws counts as unread.
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    private static int? Read(Func<int?> read)
    {
        try
        {
            return read();
        }
        catch (Exception)
        {
            return null;
        }
    }
}
