using System.Globalization;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>What the travel days hooks call on <see cref="TravelDaysCheck"/>: a port the recording decorates.</summary>
public interface ITravelDaysCheck
{
    /// <inheritdoc cref="TravelDaysCheck.Pointed"/>
    void Pointed(int? region, int destination);

    /// <inheritdoc cref="TravelDaysCheck.Counted"/>
    void Counted(int region, int days);

    /// <inheritdoc cref="TravelDaysCheck.Done"/>
    void Done();
}

/// <summary>The dev-mode check of the travel map's trip days (#2201): a log line with the data's days beside the
/// game's count, for the by-ear run. Nothing is spoken. Its hooks are development-only. Safe to call from several
/// threads.</summary>
/// <remarks>On build 548ddc95 (docs/findings/travel-network-static.md#days).</remarks>
public sealed class TravelDaysCheck(
    Func<TravelTrips> trips, Func<int, bool?> storyFlag, Func<TravelPlace?> position, Action<string> log)
    : ITravelDaysCheck
{
    /// <summary>The data file read for each of the game's region numbers, in <c>data/travel/index.json</c>'s order.
    /// Only region 0 is proven (<see cref="TravelTrips.RegionFiles"/>); that the others follow that order is
    /// [NEEDS VERIFICATION], so only this log uses them, and names the file it read.</summary>
    public static IReadOnlyDictionary<int, string> Files { get; } = new Dictionary<int, string>
    {
        [0] = "grand.json",
        [1] = "martyra.json",
        [2] = "brilhaven.json",
        [3] = "virga.json",
        [4] = "altavely.json",
        [5] = "intercity.json",
    };

    private readonly Lock gate = new();
    private (int? Region, string Text)? pointed;

    /// <summary>The game is working out the trip to <paramref name="destination"/> on the map of
    /// <paramref name="region"/> (null when unreadable).</summary>
    public void Pointed(int? region, int destination)
    {
        var at = position();
        var data = region is { } on ? trips().Days(new TravelPlace(on, destination), at, storyFlag) : null;
        var file = region is { } named && Files.TryGetValue(named, out var found) ? found : "?";
        var text = string.Create(CultureInfo.InvariantCulture,
            $"region={Number(region)} file={file} dest={destination} counter30={Number(at?.Region)} counter31={Number(at?.Place)} data={Number(data)}");
        lock (gate)
        {
            pointed = (region, text);
        }
        log($"pointed {text}");
    }

    /// <summary>The game counted <paramref name="days"/> for a route in <paramref name="region"/>: logged beside the
    /// last destination pointed at there, once.</summary>
    public void Counted(int region, int days)
    {
        string? text;
        lock (gate)
        {
            text = pointed is { } last && last.Region == region ? last.Text : null;
            pointed = null;
        }
        log(text is null
            ? string.Create(CultureInfo.InvariantCulture, $"count region={region} game={days} (no pointed destination)")
            : string.Create(CultureInfo.InvariantCulture, $"count {text} game={days}"));
    }

    /// <summary>The game's call for the pointed destination returned: a later count isn't its own.</summary>
    public void Done()
    {
        lock (gate)
        {
            pointed = null;
        }
    }

    private static string Number(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "?";
}
