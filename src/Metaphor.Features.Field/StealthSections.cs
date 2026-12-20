using System.Globalization;
using System.Text.Json;

namespace Metaphor.Features.Field;

/// <summary>The stealth sections (#2144), from <c>data/fields/stealth-sections.json</c>, which
/// <c>tools/Metaphor.FieldGeometry --stealth</c> writes from the field scripts on game build 548ddc95… (Steam build
/// 18330018; docs/findings/stealth-section-discover-script-static.md): each a map and the story flags that bound it. Built
/// into the assembly; maps and flags only. The enemy-close warning speaks only inside one.</summary>
public sealed class StealthSections
{
    /// <summary>The file's name.</summary>
    public const string FileName = "stealth-sections.json";

    private const string Resource = "Metaphor.Features.Field.stealth-sections.json";

    private readonly Dictionary<int, List<(int[] On, int[] Off)>> byMap;

    private StealthSections(Dictionary<int, List<(int[] On, int[] Off)>> byMap) => this.byMap = byMap;

    /// <summary>No sections.</summary>
    public static StealthSections Empty { get; } = new([]);

    /// <summary>Whether a section of map <paramref name="map"/> is under way: every one of its start flags set and none
    /// of its end flags, read through <paramref name="flag"/>. A flag that can't be read (null) doesn't rule the section
    /// out, so a failed read on the section's own map warns rather than going quiet.</summary>
    public bool Live(int map, Func<int, bool?> flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        return byMap.TryGetValue(map, out var sections) &&
            sections.Any(s => s.On.All(f => flag(f) != false) && s.Off.All(f => flag(f) != true));
    }

    /// <summary>The file built into the assembly; empty when it breaks the schema, with its problem handed to
    /// <paramref name="problem"/>.</summary>
    public static StealthSections Shipped(Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        using var stream = typeof(StealthSections).Assembly.GetManifestResourceStream(Resource);
        if (stream is null)
        {
            problem($"{FileName}: not built in");
            return Empty;
        }
        using var reader = new StreamReader(stream);
        try
        {
            return Parse(reader.ReadToEnd());
        }
        catch (FormatException e)
        {
            problem(e.Message);
            return Empty;
        }
    }

    /// <summary>The sections in <paramref name="json"/>; throws a <see cref="FormatException"/> saying what breaks the
    /// schema.</summary>
    public static StealthSections Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var byMap = new Dictionary<int, List<(int[] On, int[] Off)>>();
            foreach (var section in document.RootElement.GetProperty("sections").EnumerateArray())
            {
                var on = Flags(section.GetProperty("on"));
                var off = Flags(section.GetProperty("off"));
                if (on.Length == 0 || off.Length == 0)
                {
                    throw Refused("a section without start or end flags");
                }
                foreach (var map in section.GetProperty("maps").EnumerateArray())
                {
                    if (!byMap.TryGetValue(map.GetInt32(), out var list))
                    {
                        byMap[map.GetInt32()] = list = [];
                    }
                    list.Add((on, off));
                }
            }
            return new StealthSections(byMap);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or
            ArgumentException)
        {
            throw Refused(e.Message);
        }
    }

    private static int[] Flags(JsonElement list) => [.. list.EnumerateArray().Select(flag => Flag(flag.GetString()))];

    private static int Flag(string? text) =>
        text is { Length: > 2 } && text.StartsWith("0x", StringComparison.Ordinal) &&
        int.TryParse(text.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var flag)
            ? flag
            : throw Refused($"\"{text}\" is not a 0x flag");

    private static FormatException Refused(string why) => new($"{FileName}: {why}");
}
