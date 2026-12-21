using System.Globalization;
using System.Text.Json;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The nearest thing a stage still needs done (#2410): where it is, and what the objective key calls it.</summary>
public readonly record struct StageNeedTarget(float X, float Y, float Z, string Name);

/// <summary>The things a dungeon stage needs done before its ending event, from <c>data/fields/stage-needs.json</c>, which
/// <c>tools/Metaphor.FieldWalk needs</c> writes from the field scripts on game build 548ddc95… (Steam build 18330018;
/// docs/findings/dungeon-stages-ended-by-gimmicks-and-battles-static.md): each a map, the story flags that bound it and
/// the things, each with the flag it sets. Built into the assembly; maps, flags and places only. The objective key asks,
/// only while <see cref="FieldFeature.ObjectiveNeeds"/> is on.</summary>
[FeatureSetting<FieldFeature>(FieldFeature.ObjectiveNeeds)]
public sealed class StageNeeds
{
    /// <summary>The file's name.</summary>
    public const string FileName = "stage-needs.json";

    private const string Resource = "Metaphor.Features.Field.stage-needs.json";

    private readonly Lazy<IReadOnlyList<Need>> needs;
    private readonly Func<bool> isOn;

    /// <summary>The needs of the JSON <paramref name="read"/> gives (read once, on first use while on), on while
    /// <paramref name="isOn"/> says so. JSON that breaks the schema, or none, says so to <paramref name="problem"/> and
    /// leaves no needs.</summary>
    public StageNeeds(Func<string?> read, Func<bool> isOn, Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(isOn);
        ArgumentNullException.ThrowIfNull(problem);
        needs = new(() =>
        {
            try
            {
                return read() is { } json ? Parse(json) : throw Refused("not built in");
            }
            catch (FormatException e)
            {
                problem(e.Message);
                return [];
            }
        });
        this.isOn = isOn;
    }

    /// <summary>The file built into the assembly, or null when it isn't there.</summary>
    public static string? Shipped()
    {
        using var stream = typeof(StageNeeds).Assembly.GetManifestResourceStream(Resource);
        if (stream is null)
        {
            return null;
        }
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>The nearest thing still needed on map <paramref name="map"/> from <paramref name="pose"/>, read through
    /// <paramref name="flag"/>, named with how many are left; null with the setting off or nothing left. A flag that can't
    /// be read neither opens a need nor counts a thing as left.</summary>
    public StageNeedTarget? Nearest(int map, Func<int, bool?> flag, FieldPose pose)
    {
        ArgumentNullException.ThrowIfNull(flag);
        if (!isOn())
        {
            return null;
        }
        foreach (var need in needs.Value)
        {
            if (need.Map != map || !need.On.All(on => flag(on) == true) || !need.Off.All(off => flag(off) == false))
            {
                continue;
            }
            var left = need.Things.Where(thing => flag(thing.Flag) == false).ToList();
            if (left.Count > 0)
            {
                var (_, x, y, z) = left.MinBy(thing => ObjectiveGuide.Ground(pose, thing.X, thing.Z));
                return new(x, y, z, need.Name(left.Count));
            }
        }
        return null;
    }

    private static List<Need> Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return
            [
                .. document.RootElement.GetProperty("needs").EnumerateArray().Select(need => new Need(
                    need.GetProperty("map").GetInt32(), Words(need.GetProperty("kind").GetString()),
                    Flags(need.GetProperty("on")), Flags(need.GetProperty("off")),
                    [.. need.GetProperty("things").EnumerateArray().Select(Thing)])),
            ];
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or
            ArgumentException or IndexOutOfRangeException)
        {
            throw Refused(e.Message);
        }
    }

    private static (int Flag, float X, float Y, float Z) Thing(JsonElement thing)
    {
        var at = thing.GetProperty("at");
        return (Flag(thing.GetProperty("flag").GetString()), at[0].GetSingle(), at[1].GetSingle(), at[2].GetSingle());
    }

    // The line each kind says, the thing first.
    private static Func<int, string> Words(string? kind) => kind switch
    {
        "lever" => left => string.Create(CultureInfo.InvariantCulture, $"Lever, {left} left"),
        "talk" => left => string.Create(CultureInfo.InvariantCulture, $"Talk to everyone here, {left} left"),
        "sneak" => left => string.Create(CultureInfo.InvariantCulture, $"Sneak enemies left: {left}"),
        _ => throw Refused($"\"{kind}\" is not a kind of need"),
    };

    private static int[] Flags(JsonElement list) => [.. list.EnumerateArray().Select(flag => Flag(flag.GetString()))];

    private static int Flag(string? text) =>
        text is { Length: > 2 } && text.StartsWith("0x", StringComparison.Ordinal) &&
        int.TryParse(text.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var flag)
            ? flag
            : throw Refused($"\"{text}\" is not a 0x flag");

    private static FormatException Refused(string why) => new($"{FileName}: {why}");

    private sealed record Need(
        int Map, Func<int, string> Name, int[] On, int[] Off, IReadOnlyList<(int Flag, float X, float Y, float Z)> Things);
}
