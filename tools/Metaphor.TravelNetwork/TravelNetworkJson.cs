using System.Text;
using System.Text.Json;

namespace Metaphor.TravelNetwork;

/// <summary>A region's line in the travel network's index: its name, whether it was read, why not, and its counts.
/// </summary>
public sealed record TravelIndexEntry(string Region, string Status, string? Reason, int Destinations, int Routes);

/// <summary>The fast travel list's line in the index: whether it was read, why not, and its row count.</summary>
public sealed record FastTravelIndexEntry(string Status, string? Reason, int Points);

/// <summary>What the index lists: each region, then the fast travel list.</summary>
public sealed record TravelIndex(IReadOnlyList<TravelIndexEntry> Regions, FastTravelIndexEntry FastTravel);

/// <summary>Writes the travel network (#2195) as the world model writes its files (#1869): each file carries the format
/// version, the game build and the source.</summary>
public static class TravelNetworkJson
{
    /// <summary>The files' format; bump it when a key changes meaning. 2: <c>days</c> became <c>roadValue</c>, which
    /// isn't the days (#2201); destinations gained <c>camp</c>, and a route's <c>days</c> is a one-path trip's. 3: routes
    /// gained <c>way</c>, the index gained <c>fastTravel</c>, and <c>fast-travel.json</c> was added (#2195).</summary>
    public const int Format = 3;

    /// <summary>The fast travel list's file name.</summary>
    public const string FastTravelFile = "fast-travel.json";

    /// <summary>The days of a trip along one path, written as each route's <c>days</c>: <c>0xf2e670</c> starts at 1 and
    /// adds a day only for camps strictly between the route's ends, which one path has none of; <c>0x4f5e70</c> puts the
    /// start back in front of the route before the count (build 548ddc95, docs/findings/travel-network-static.md#days).
    /// A trip over several paths is not their sum.</summary>
    public const int OnePathTripDays = 1;

    /// <summary>The game build the tables were read from.</summary>
    public const string Build = "548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504";

    /// <summary>What wrote the files and the finding that explains them.</summary>
    public const string Source = "tools/Metaphor.TravelNetwork, docs/findings/travel-network-static.md";

    // Keys whose meaning the finding leaves [NEEDS VERIFICATION].
    private static readonly string[] Unverified = ["roadValue", "type", "roadMap"];

    private static readonly JsonWriterOptions Options = new() { Indented = true };

    /// <summary>The file name of region <paramref name="region"/>.</summary>
    public static string FileName(string region)
    {
        ArgumentNullException.ThrowIfNull(region);
        return region.ToLowerInvariant() + ".json";
    }

    /// <summary>One region's file.</summary>
    public static string Region(TravelRegion region)
    {
        ArgumentNullException.ThrowIfNull(region);
        return Write(json =>
        {
            Header(json);
            json.WriteString("region", region.Name);
            json.WriteStartArray("unverified");
            foreach (var key in Unverified)
            {
                json.WriteStringValue(key);
            }
            json.WriteEndArray();
            json.WriteStartArray("destinations");
            foreach (var d in region.Destinations)
            {
                json.WriteStartObject();
                json.WriteNumber("id", d.Id);
                json.WriteNumber("type", d.Type);
                json.WriteNumber("map", d.Map);
                Optional(json, "field", d.Field);
                json.WriteBoolean("released", d.Released);
                Optional(json, "name", d.Name);
                Optional(json, "script", d.Script);
                json.WriteNumber("x", d.X);
                json.WriteNumber("y", d.Y);
                json.WriteNumber("roadMap", d.RoadMap);
                json.WriteNumber("roadValue", d.RoadValue);
                json.WriteBoolean("camp", d.Camp);
                When(json, d.When);
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteStartArray("routes");
            foreach (var r in region.Routes)
            {
                json.WriteStartObject();
                json.WriteNumber("id", r.Id);
                json.WriteNumber("from", r.From);
                json.WriteNumber("to", r.To);
                json.WriteNumber("type", r.Type);
                Optional(json, "way", r.Way);
                json.WriteNumber("roadMap", r.RoadMap);
                json.WriteNumber("roadValue", r.RoadValue);
                json.WriteNumber("days", OnePathTripDays);
                When(json, r.When);
                json.WriteEndObject();
            }
            json.WriteEndArray();
        });
    }

    /// <summary>The fast travel list's file: the flags that gate the whole list, then each row.</summary>
    public static string FastTravel(IEnumerable<FastTravelPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        return Write(json =>
        {
            Header(json);
            json.WriteStartArray("unverified");
            json.WriteStringValue("gate");
            json.WriteStringValue("limited");
            json.WriteEndArray();
            json.WriteStartArray("needs");
            json.WriteNumberValue(FastTravelTable.UnlockFlag);
            json.WriteEndArray();
            json.WriteNumber("offWhen", FastTravelTable.OffFlag);
            json.WriteStartArray("points");
            foreach (var p in points)
            {
                json.WriteStartObject();
                json.WriteNumber("id", p.Id);
                json.WriteNumber("map", p.Map);
                Optional(json, "field", p.Field);
                json.WriteBoolean("released", p.Released);
                Flags(json, "needs", p.Needs);
                Flags(json, "needsOff", p.NeedsOff);
                if (p.Gate >= 0)
                {
                    json.WriteNumber("gate", p.Gate);
                }
                Optional(json, "check", p.Check);
                if (p.Limited)
                {
                    json.WriteBoolean("limited", true);
                }
                json.WriteEndObject();
            }
            json.WriteEndArray();
        });
    }

    /// <summary>The index of every region and of the fast travel list.</summary>
    public static string Index(TravelIndex index)
    {
        ArgumentNullException.ThrowIfNull(index);
        return Write(json =>
        {
            Header(json);
            json.WriteStartArray("regions");
            foreach (var e in index.Regions)
            {
                json.WriteStartObject();
                json.WriteString("region", e.Region);
                json.WriteString("status", e.Status);
                Optional(json, "reason", e.Reason);
                json.WriteNumber("destinations", e.Destinations);
                json.WriteNumber("routes", e.Routes);
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteStartObject("fastTravel");
            json.WriteString("status", index.FastTravel.Status);
            Optional(json, "reason", index.FastTravel.Reason);
            json.WriteNumber("points", index.FastTravel.Points);
            json.WriteEndObject();
        });
    }

    private static void Header(Utf8JsonWriter json)
    {
        json.WriteNumber("format", Format);
        json.WriteString("build", Build);
        json.WriteString("source", Source);
    }

    private static void When(Utf8JsonWriter json, TravelCondition when)
    {
        Flags(json, "needs", when.Needs);
        Flags(json, "needsOff", when.NeedsOff);
        if (when.Disabled)
        {
            json.WriteBoolean("disabled", true);
        }
    }

    private static void Flags(Utf8JsonWriter json, string key, IEnumerable<int> flags)
    {
        json.WriteStartArray(key);
        foreach (var flag in flags)
        {
            json.WriteNumberValue(flag);
        }
        json.WriteEndArray();
    }

    private static void Optional(Utf8JsonWriter json, string key, string? value)
    {
        if (value is not null)
        {
            json.WriteString(key, value);
        }
    }

    private static string Write(Action<Utf8JsonWriter> body)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, Options))
        {
            json.WriteStartObject();
            body(json);
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
    }
}
