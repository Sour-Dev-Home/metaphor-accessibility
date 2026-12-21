using System.Numerics;
using System.Text.Json;

namespace Metaphor.Features.Field;

/// <summary>Where a person who gives rides is talked to (#2440): a talk volume (<c>kind</c> 2) on
/// <paramref name="Field"/> that a person always placed there stands in, whose talk script is
/// <paramref name="Script"/> (<c>npc/npc_…</c>), and <paramref name="At"/>, where to stand to talk: the volume's centre,
/// or, when no walkable ground is near it, the nearest walkable point inside it.</summary>
public sealed record RideBoarding(string Field, string Volume, Vector3 At, string Script);

/// <summary>A ride a person's <paramref name="Script"/> gives onto map <paramref name="Map"/>
/// (<paramref name="Field"/>) at arrival <paramref name="Position"/> (#2428, #2440), made by <paramref name="Call"/>: the
/// map call or the script's wrapper of it that loads the map (<see cref="FerryRides.FerryCall"/> for a ferry), or null
/// when the static read found none.</summary>
public sealed record RideLanding(string Field, int Map, int Position, string Script, string? Call);

/// <summary>The rides of <c>data/quests/quests.json</c> as ways to another map (#2440), for the objective key's exit
/// fallback and story guess (<see cref="ObjectiveFallback"/>), as <see cref="FieldLifts"/> are: while
/// <paramref name="on"/> (the testing setting) says so, each boarding on a map leads to each landing its script gives on
/// another map, from the boarding's talk volume. <c>field-geometry --quests</c> reads both from the scripts and the world
/// model on game build 548ddc95… (Steam build 18330018; docs/findings/side-quests-static.md): a ride's function calls
/// <c>MAP_CHANGE_BOAT</c> or another map change (<c>npc/npc_Watashi</c>'s <c>jump_club</c> calls
/// <c>MAP_CHANGE_BOAT(10, 4)</c>). Only a boat ride (<see cref="FerryCall"/>) is a ferry; another kind of ride in the
/// same script (a dungeon's way back) isn't offered. Which of a script's rides each person's list offers, and when, is
/// [NEEDS VERIFICATION by ear]. Only a ride between two fields <paramref name="released"/> names counts. A ride's list
/// offers several places, so, as a lift does, it counts only toward a map that holds the objective
/// (<see cref="FieldExit.Shared"/>).</summary>
/// <param name="data">The boardings and landings, read on first use.</param>
/// <param name="fieldOf">Each map's field file numbers.</param>
/// <param name="released">Whether a field (<c>f_0003_003</c>) is one the mod ships.</param>
/// <param name="on">Whether rides are offered, read on each ask.</param>
/// <param name="mapName">A map's name as the game shows it, or null while unknown, as the lifts' (<see cref="FieldLifts"/>).
/// </param>
[Metaphor.Core.Settings.FeatureSetting<FieldFeature>(FieldFeature.ObjectiveFerries)]
public sealed class FerryRides(
    Func<(IReadOnlyList<RideBoarding> Boardings, IReadOnlyList<RideLanding> Landings)> data,
    Func<int, (int A, int B)?> fieldOf, Func<string, bool> released, Func<bool> on, Func<int, string?> mapName)
{
    /// <summary>What the beacon calls a ride: "Guiding to the ferry".</summary>
    public const string TargetName = "the ferry";

    /// <summary>The call a ferry's ride is made by (<c>npc/npc_Watashi</c>'s wrapper of the map call, game build
    /// 548ddc95…, docs/findings/side-quests-static.md).</summary>
    public const string FerryCall = "MAP_CHANGE_BOAT";

    /// <summary>What is said at the ferry, before the stop's name: the stop's <c>MapName.msg</c> name, as the lift's
    /// line (<see cref="FieldLifts.HereText"/>); that the ferry's list shows the same words is [NEEDS VERIFICATION by
    /// ear].</summary>
    public const string RideToText = Opening + "Ride to ";

    /// <summary>What is said at the ferry when the stop's name isn't known: talk to its person and ride on.</summary>
    public const string HereText = Opening + "Talk and ride toward the objective";

    // What both lines open with: said once, as the lift's line is.
    private const string Opening = "Ferry here. ";

    private readonly Func<(IReadOnlyList<RideBoarding> Boardings, IReadOnlyList<RideLanding> Landings)> data =
        data ?? throw new ArgumentNullException(nameof(data));

    private readonly Func<int, (int A, int B)?> fieldOf = fieldOf ?? throw new ArgumentNullException(nameof(fieldOf));
    private readonly Func<string, bool> released = released ?? throw new ArgumentNullException(nameof(released));
    private readonly Func<bool> on = on ?? throw new ArgumentNullException(nameof(on));
    private readonly Func<int, string?> mapName = mapName ?? throw new ArgumentNullException(nameof(mapName));

    /// <summary>Whether rides are offered now.</summary>
    public bool IsOn => on();

    /// <summary>What is said at the ferry toward map <paramref name="stop"/>: <see cref="RideToText"/> and its name, or
    /// <see cref="HereText"/> while the name isn't known.</summary>
    public string Here(int stop) => mapName(stop) is { Length: > 0 } name ? RideToText + name : HereText;

    /// <summary>The ferry rides from map <paramref name="map"/> as exits, one per boarding and landing map, named by the
    /// boarding's volume, at its standing point; none while off, or when this map's field or the landing's isn't
    /// released. A ride made by another call than <see cref="FerryCall"/> isn't one.</summary>
    public IReadOnlyList<FieldExit> From(int map)
    {
        if (!on() || fieldOf(map) is not { } file)
        {
            return [];
        }
        var field = MapIconPoints.FieldName(file.A, file.B);
        if (!released(field))
        {
            return [];
        }
        var (boardings, landings) = data();
        return [.. boardings.Where(boarding => boarding.Field == field)
            .SelectMany(boarding => landings
                .Where(landing => landing.Script == boarding.Script && landing.Call == FerryCall && landing.Field != field &&
                    released(landing.Field))
                .DistinctBy(landing => landing.Map)
                .Select(landing => new FieldExit(boarding.Volume, boarding.At.X, boarding.At.Y, boarding.At.Z,
                    new MapCall(landing.Map, landing.Position), Shared: true)))];
    }

    /// <summary>The boardings and landings built into the assembly (<c>quests.json</c>); none when it breaks the schema,
    /// with its problem handed to <paramref name="problem"/>.</summary>
    public static (IReadOnlyList<RideBoarding> Boardings, IReadOnlyList<RideLanding> Landings) Shipped(Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        using var stream = typeof(FerryRides).Assembly.GetManifestResourceStream(QuestGivers.Resource);
        if (stream is null)
        {
            problem($"{QuestGivers.Resource} isn't built in");
            return ([], []);
        }
        using var reader = new StreamReader(stream);
        try
        {
            return Parse(reader.ReadToEnd());
        }
        catch (FormatException e)
        {
            problem(e.Message);
            return ([], []);
        }
    }

    /// <summary>The <c>boardings</c> and <c>landings</c> of <paramref name="json"/>, each landing with its
    /// <c>call</c> (a string or null); throws a <see cref="FormatException"/> saying what breaks the schema.</summary>
    public static (IReadOnlyList<RideBoarding> Boardings, IReadOnlyList<RideLanding> Landings) Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var boardings = root.GetProperty("boardings").EnumerateArray().Select(row =>
            {
                var at = row.GetProperty("at");
                return new RideBoarding(Text(row, "field"), Text(row, "volume"),
                    new Vector3(at[0].GetSingle(), at[1].GetSingle(), at[2].GetSingle()), Text(row, "script"));
            }).ToList();
            var landings = root.GetProperty("landings").EnumerateArray().Select(row => new RideLanding(
                Text(row, "field"), row.GetProperty("map").GetInt32(), row.GetProperty("position").GetInt32(),
                Text(row, "script"), Call(row))).ToList();
            return (boardings, landings);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            throw new FormatException($"{QuestGivers.FileName}: rides: {e.Message}");
        }
    }

    private static string? Call(JsonElement row) => row.GetProperty("call") switch
    {
        { ValueKind: JsonValueKind.Null } => null,
        var call => call.GetString(),
    };

    private static string Text(JsonElement row, string name) =>
        row.GetProperty(name).GetString() ?? throw new InvalidOperationException($"{name} is null");
}
