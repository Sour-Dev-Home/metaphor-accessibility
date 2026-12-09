using System.Text.Json;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Field;

/// <summary>Which travel map place each field map belongs to (#1593): our own data, <c>data/objectives/places.json</c>,
/// learned from the dev-mode trail (a <c>place</c> line, then the field the travel arrived on; the trail map tool's
/// <c>places</c> command proposes the rows). The map's own place data holds no field
/// (docs/findings/travel-map-pin-jump-static.md, "Not found"), so it isn't read from the game. One row a field:
/// <c>{ "field": "f_0150_002", "region": 0, "place": 1 }</c>.</summary>
public sealed class TravelPlaceLinks
{
    /// <summary>The file's name, beside <c>waypoints.json</c>.</summary>
    public const string FileName = "places.json";

    /// <summary>The highest region: the panel hook's kinds are 0 to 4.</summary>
    public const int LastRegion = 4;

    /// <summary>The highest point id: a region's places are a list of 50.</summary>
    public const int LastPlace = 49;

    private readonly Dictionary<string, TravelPlace> byField;

    private TravelPlaceLinks(Dictionary<string, TravelPlace> byField) => this.byField = byField;

    /// <summary>No links.</summary>
    public static TravelPlaceLinks Empty { get; } = new(new Dictionary<string, TravelPlace>(StringComparer.Ordinal));

    /// <summary>How many fields are linked.</summary>
    public int Count => byField.Count;

    /// <summary>The place holding <paramref name="field"/>, or null when it isn't linked.</summary>
    public TravelPlace? PlaceOf(string field) => byField.TryGetValue(field, out var place) ? place : null;

    /// <summary>The file in <paramref name="folder"/>; empty when it's missing, and when it can't be read or breaks the
    /// schema, with its problem handed to <paramref name="problem"/>.</summary>
    public static TravelPlaceLinks Load(string folder, Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(problem);
        return ObjectiveData.Read(Path.Combine(folder, FileName), problem, Parse) ?? Empty;
    }

    /// <summary>The links in <paramref name="json"/>; throws a <see cref="FormatException"/> saying what breaks the
    /// schema.</summary>
    public static TravelPlaceLinks Parse(string json)
    {
        var links = new Dictionary<string, TravelPlace>(StringComparer.Ordinal);
        foreach (var row in ObjectiveData.Lists(json, FileName, "places")["places"])
        {
            ObjectiveData.Only(row, FileName, "field", "region", "place");
            var field = ObjectiveData.Field(row, FileName);
            var place = new TravelPlace(Number(row, "region", field, LastRegion), Number(row, "place", field, LastPlace));
            if (!links.TryAdd(field, place))
            {
                throw ObjectiveData.Refused(FileName, $"{field} is listed twice");
            }
        }
        return new(links);
    }

    private static int Number(JsonElement row, string key, string field, int last) =>
        row.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32(out var number) && number >= 0 && number <= last
            ? number
            : throw ObjectiveData.Refused(FileName, $"{field}: {key} must be a whole number from 0 to {last}");
}
