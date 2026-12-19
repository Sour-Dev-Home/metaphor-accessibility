using System.Globalization;
using System.Text.Json;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The trip line the travel map's panel adds after a destination (#2201), while tested: the days the trip takes
/// and whether the place is open now, from our own <c>data/travel/</c> network (#2195,
/// docs/findings/travel-network-static.md). A part that isn't known is left out; with neither, there is no line.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018). Only the panel's <c>kind</c> 0 is tied to a data file, Grand's:
/// the 2026-12-04c by-ear log's panels were <c>kind=0</c> on Grand's map (docs/findings/travel-map-pin-jump-static.md),
/// and <c>data/objectives/places.json</c> links field <c>f_0150_002</c> to region 0, place 1, Grand's point 1 in
/// <c>data/travel/grand.json</c>. Which files kinds 1 to 4 are is [NEEDS VERIFICATION], so they say nothing. That a
/// point's 1-to-3 value is its days, that the point's value rather than the chosen route's is the trip's, and the flag
/// tests' polarity are [NEEDS VERIFICATION] by ear (the data lists <c>days</c> under <c>unverified</c>). The pin
/// rests only on points the game shows, so "closed" on one means the flag reading is wrong.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.TravelMapTrips)]
public sealed class TravelTrips
{
    /// <summary>The data file each proven panel <c>kind</c> reads, in <c>data/travel/</c>.</summary>
    public static IReadOnlyDictionary<int, string> RegionFiles { get; } = new Dictionary<int, string> { [0] = "grand.json" };

    /// <summary>The days a trip may take: <c>SortieMapUI_GetPathNeedDay</c> clamps to 1 to 3
    /// (docs/findings/travel-map-route-select-and-days-static.md); a value outside isn't said.</summary>
    public const int MostDays = 3;

    // The panel's kinds are 0 to 4, and a region's places a list of 50 (TravelPlaceLinks).
    private const int LastRegion = 4;
    private const int LastPoint = 49;

    private readonly Dictionary<TravelPlace, Point> points;

    private TravelTrips(Dictionary<TravelPlace, Point> points) => this.points = points;

    /// <summary>The panel hook's <c>kind</c> and <c>index</c> as a travel place: a region 0 to 4 and a point 0 to 49,
    /// as the map's layout holds them; anything else, such as the <c>0xffff</c> kind of a hit outside the regions
    /// (docs/findings/travel-map-pin-jump-static.md), is none.</summary>
    public static TravelPlace? PanelPlace(uint kind, int index) =>
        kind <= LastRegion && index is >= 0 and <= LastPoint ? new TravelPlace((int)kind, index) : null;

    /// <summary>The panel's trip line source: <paramref name="trips"/>' line through <paramref name="storyFlag"/> while
    /// <paramref name="on"/>, else none; <paramref name="trips"/> is first asked for on the first line said.</summary>
    public static Func<TravelPlace, string?> Gated(
        Func<bool> on, Func<TravelTrips> trips, Func<int, bool?> storyFlag)
    {
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(trips);
        ArgumentNullException.ThrowIfNull(storyFlag);
        return place => on() ? trips().Line(place, storyFlag) : null;
    }

    /// <summary>No data: every line is null.</summary>
    public static TravelTrips Empty { get; } = new([]);

    /// <summary>The proven regions' files in <paramref name="folder"/>; a missing or broken file is left out, with its
    /// problem handed to <paramref name="problem"/>.</summary>
    public static TravelTrips Load(string folder, Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(problem);
        var regions = new Dictionary<int, string>();
        foreach (var (kind, file) in RegionFiles)
        {
            var path = Path.Combine(folder, file);
            try
            {
                regions[kind] = File.ReadAllText(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                problem($"{file}: {e.Message}");
            }
        }
        return Parse(regions, problem);
    }

    /// <summary>The destinations in each region's JSON, by panel <c>kind</c>; a region that breaks the schema is left
    /// out, with its problem handed to <paramref name="problem"/>.</summary>
    public static TravelTrips Parse(IReadOnlyDictionary<int, string> regions, Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(regions);
        ArgumentNullException.ThrowIfNull(problem);
        var points = new Dictionary<TravelPlace, Point>();
        foreach (var (kind, json) in regions)
        {
            try
            {
                foreach (var (id, point) in Destinations(json))
                {
                    points[new TravelPlace(kind, id)] = point;
                }
            }
            catch (Exception e) when (e is JsonException or FormatException or InvalidOperationException or KeyNotFoundException)
            {
                problem($"region {kind.ToString(CultureInfo.InvariantCulture)}: {e.Message}");
            }
        }
        return new(points);
    }

    /// <summary>The line for <paramref name="place"/>, such as "2 days, open": its days when the data gives 1 to
    /// <see cref="MostDays"/>, and "open" or "closed" when every flag it needs reads through
    /// <paramref name="storyFlag"/>; null when neither is known.</summary>
    public string? Line(TravelPlace place, Func<int, bool?> storyFlag)
    {
        ArgumentNullException.ThrowIfNull(storyFlag);
        if (!points.TryGetValue(place, out var point))
        {
            return null;
        }
        var days = point.Days is { } n and >= 1 and <= MostDays
            ? n == 1 ? "1 day" : string.Create(CultureInfo.InvariantCulture, $"{n} days")
            : null;
        var open = Open(point, storyFlag) switch
        {
            true => "open",
            false => "closed",
            null => null,
        };
        var parts = new[] { days, open }.OfType<string>().ToArray();
        return parts.Length == 0 ? null : string.Join(", ", parts);
    }

    // TravelPointShown (0xf357e0): never for a disabled point, else every needed flag set and every needsOff flag clear.
    // A flag that can't be read leaves it unknown.
    private static bool? Open(Point point, Func<int, bool?> storyFlag)
    {
        if (point.Disabled)
        {
            return false;
        }
        var known = true;
        foreach (var (flag, wanted) in point.Needs.Select(f => (f, true)).Concat(point.NeedsOff.Select(f => (f, false))))
        {
            switch (storyFlag(flag))
            {
                case null:
                    known = false;
                    break;
                case { } set when set != wanted:
                    return false;
            }
        }
        return known ? true : null;
    }

    private static List<(int Id, Point Point)> Destinations(string json)
    {
        using var document = JsonDocument.Parse(json);
        var rows = new List<(int Id, Point Point)>();
        foreach (var row in document.RootElement.GetProperty("destinations").EnumerateArray())
        {
            var days = row.TryGetProperty("days", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetInt32() : (int?)null;
            rows.Add((row.GetProperty("id").GetInt32(), new Point(
                days, Flags(row, "needs"), Flags(row, "needsOff"),
                row.TryGetProperty("disabled", out var off) && off.GetBoolean())));
        }
        return rows;
    }

    private static int[] Flags(JsonElement row, string key) =>
        row.TryGetProperty(key, out var list) ? [.. list.EnumerateArray().Select(flag => flag.GetInt32())] : [];

    private sealed record Point(int? Days, int[] Needs, int[] NeedsOff, bool Disabled);
}
