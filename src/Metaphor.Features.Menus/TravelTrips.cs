using System.Globalization;
using System.Text.Json;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The trip line the travel map's panel adds after a destination (#2201), while tested: the trip's days from
/// where the player is, and whether the place is open now, from our own <c>data/travel/</c> network (#2195,
/// docs/findings/travel-network-static.md); no line when neither is known. A trip is 1 day plus the camps strictly
/// between its start and destination (<c>0xf2e670</c>, the finding's Days). The game lets the player pick among up to
/// four routes, ordered by a score that isn't read; the line counts the shown route with the fewest camps, which need
/// not be among them.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018). Only the panel's <c>kind</c> 0 is tied to a data file, Grand's:
/// the 2026-12-04c by-ear log's panels were <c>kind=0</c> on Grand's map (docs/findings/travel-map-pin-jump-static.md),
/// and <c>data/objectives/places.json</c> links field <c>f_0150_002</c> to region 0, place 1, Grand's point 1 in
/// <c>data/travel/grand.json</c>. Which files kinds 1 to 4 are is [NEEDS VERIFICATION], so they say nothing. The flag
/// tests' polarity is [NEEDS VERIFICATION] by ear. The pin rests only on points the game shows, so "closed" on one means
/// the flag reading is wrong.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.TravelMapTrips)]
public sealed class TravelTrips
{
    /// <summary>The data file each proven panel <c>kind</c> reads, in <c>data/travel/</c>.</summary>
    public static IReadOnlyDictionary<int, string> RegionFiles { get; } = new Dictionary<int, string> { [0] = "grand.json" };

    // The panel's kinds are 0 to 4, and a region's places a list of 50 (TravelPlaceLinks).
    private const int LastRegion = 4;
    private const int LastPoint = 49;

    private readonly Dictionary<TravelPlace, Point> points;
    private readonly ILookup<int, Link> paths;

    private TravelTrips(Dictionary<TravelPlace, Point> points, ILookup<int, Link> paths)
    {
        this.points = points;
        this.paths = paths;
    }

    /// <summary>The panel hook's <c>kind</c> and <c>index</c> as a travel place: a region 0 to 4 and a point 0 to 49,
    /// as the map's layout holds them; anything else, such as the <c>0xffff</c> kind of a hit outside the regions
    /// (docs/findings/travel-map-pin-jump-static.md), is none.</summary>
    public static TravelPlace? PanelPlace(uint kind, int index) =>
        kind <= LastRegion && index is >= 0 and <= LastPoint ? new TravelPlace((int)kind, index) : null;

    /// <summary>The panel's trip line source: <paramref name="trips"/>' line through <paramref name="storyFlag"/> while
    /// <paramref name="on"/>, else none; <paramref name="trips"/> is first asked for on the first line said.</summary>
    public static Func<TravelPlace, string?> Gated(
        Func<bool> on, Func<TravelTrips> trips, Func<TravelPlace?> position, Func<int, bool?> storyFlag)
    {
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(trips);
        ArgumentNullException.ThrowIfNull(position);
        ArgumentNullException.ThrowIfNull(storyFlag);
        return place => on() ? trips().Line(place, position(), storyFlag) : null;
    }

    /// <summary>No data: every line is null.</summary>
    public static TravelTrips Empty { get; } =
        new([], Array.Empty<(int Region, Link Link)>().ToLookup(p => p.Region, p => p.Link));

    /// <summary><paramref name="files"/> in <paramref name="folder"/>, by default the proven regions'
    /// (<see cref="RegionFiles"/>); a missing or broken file is left out, with its problem handed to
    /// <paramref name="problem"/>.</summary>
    public static TravelTrips Load(
        string folder, Action<string> problem, IReadOnlyDictionary<int, string>? files = null)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(problem);
        var regions = new Dictionary<int, string>();
        foreach (var (kind, file) in files ?? RegionFiles)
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
        var paths = new List<(int Region, Link Link)>();
        foreach (var (kind, json) in regions)
        {
            try
            {
                var (rows, routes) = Read(json);
                foreach (var (id, point) in rows)
                {
                    points[new TravelPlace(kind, id)] = point;
                }
                paths.AddRange(routes.Select(route => (kind, route)));
            }
            catch (Exception e) when (e is JsonException or FormatException or InvalidOperationException or KeyNotFoundException)
            {
                problem($"region {kind.ToString(CultureInfo.InvariantCulture)}: {e.Message}");
            }
        }
        return new(points, paths.ToLookup(p => p.Region, p => p.Link));
    }

    /// <summary>The line for <paramref name="place"/> with the player at <paramref name="position"/>: the days, then
    /// "open", each left out when not known ("3 days, open"); "closed" alone for a place not shown; null when nothing
    /// is known.</summary>
    public string? Line(TravelPlace place, TravelPlace? position, Func<int, bool?> storyFlag)
    {
        ArgumentNullException.ThrowIfNull(storyFlag);
        if (!points.TryGetValue(place, out var point))
        {
            return null;
        }
        var open = Shown(point.Needs, point.NeedsOff, point.Disabled, storyFlag);
        if (open == false)
        {
            return "closed";
        }
        var days = Days(place, position, storyFlag) switch
        {
            null => null,
            1 => "1 day",
            { } count => string.Create(CultureInfo.InvariantCulture, $"{count} days"),
        };
        string?[] parts = [days, open == true ? "open" : null];
        var line = string.Join(", ", parts.OfType<string>());
        return line.Length == 0 ? null : line;
    }

    /// <summary>The days of the trip to <paramref name="place"/>: 1 plus the camps strictly between, on the shown route
    /// with the fewest. <paramref name="position"/> is the player's region and point (counters 30 and 31); the trip
    /// starts at that point in the place's region and at the region's town, point 0, from another (<c>0x4d8f90</c>).
    /// Null without a position, at the start itself, with no shown route, or with a path's or an end's flag unread.</summary>
    public int? Days(TravelPlace place, TravelPlace? position, Func<int, bool?> storyFlag)
    {
        ArgumentNullException.ThrowIfNull(storyFlag);
        if (position is not { } at || !points.ContainsKey(place))
        {
            return null;
        }
        var start = at.Region == place.Region ? at.Place : 0;
        if (start == place.Place)
        {
            return null;
        }
        var shown = new List<Link>();
        foreach (var path in paths[place.Region])
        {
            switch (PathShown(place.Region, path, storyFlag))
            {
                case null:
                    return null;
                case true:
                    shown.Add(path);
                    break;
            }
        }
        // The camps passed to leave each point reached; leaving a camp other than the start counts it.
        var fewest = new Dictionary<int, int> { [start] = 0 };
        var next = new Queue<int>([start]);
        while (next.TryDequeue(out var from))
        {
            var passed = fewest[from] +
                (from != start && points.GetValueOrDefault(new TravelPlace(place.Region, from))?.Camp == true ? 1 : 0);
            foreach (var path in shown.Where(path => path.From == from || path.To == from))
            {
                var to = path.From == from ? path.To : path.From;
                if (!fewest.TryGetValue(to, out var known) || passed < known)
                {
                    fewest[to] = passed;
                    next.Enqueue(to);
                }
            }
        }
        return fewest.TryGetValue(place.Place, out var camps) ? camps + 1 : null;
    }

    // 0xf354b0: a path shows by its own tests and only between two shown points; an end the data lacks shows nothing.
    // Its further hold on some travel state (0x5e7d30, 0x4e6fb0) isn't read, so it isn't applied.
    private bool? PathShown(int region, Link path, Func<int, bool?> storyFlag)
    {
        bool?[] tests =
        [
            Shown(path.Needs, path.NeedsOff, path.Disabled, storyFlag),
            End(path.From),
            End(path.To),
        ];
        return tests.Contains(false) ? false : tests.Contains(null) ? null : true;

        bool? End(int id) => points.TryGetValue(new TravelPlace(region, id), out var point)
            ? Shown(point.Needs, point.NeedsOff, point.Disabled, storyFlag)
            : false;
    }

    // TravelPointShown (0xf357e0), and 0xf354b0 for a path: never for a disabled one, else every needed flag set and every needsOff flag clear.
    // A flag that can't be read leaves it unknown.
    private static bool? Shown(int[] needs, int[] needsOff, bool disabled, Func<int, bool?> storyFlag)
    {
        if (disabled)
        {
            return false;
        }
        var known = true;
        foreach (var (flag, wanted) in needs.Select(f => (f, true)).Concat(needsOff.Select(f => (f, false))))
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

    private static (List<(int Id, Point Point)>, List<Link>) Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        var rows = new List<(int Id, Point Point)>();
        foreach (var row in document.RootElement.GetProperty("destinations").EnumerateArray())
        {
            rows.Add((row.GetProperty("id").GetInt32(), new Point(
                Flags(row, "needs"), Flags(row, "needsOff"), Is(row, "disabled"), Is(row, "camp"))));
        }
        var routes = new List<Link>();
        foreach (var row in document.RootElement.GetProperty("routes").EnumerateArray())
        {
            routes.Add(new Link(row.GetProperty("from").GetInt32(), row.GetProperty("to").GetInt32(),
                Flags(row, "needs"), Flags(row, "needsOff"), Is(row, "disabled")));
        }
        return (rows, routes);
    }

    private static bool Is(JsonElement row, string key) => row.TryGetProperty(key, out var set) && set.GetBoolean();

    private static int[] Flags(JsonElement row, string key) =>
        row.TryGetProperty(key, out var list) ? [.. list.EnumerateArray().Select(flag => flag.GetInt32())] : [];

    private sealed record Point(int[] Needs, int[] NeedsOff, bool Disabled, bool Camp);

    private sealed record Link(int From, int To, int[] Needs, int[] NeedsOff, bool Disabled);
}
