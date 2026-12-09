using System.Globalization;
using System.Text.RegularExpressions;

namespace Metaphor.FieldGeometry;

/// <summary>How a session's message log matches the interactables: the pickups the mod read (distinct taken bits, at a
/// position), how many of them a pickup in the data has at the same bit and place, the things the sonar first sounded
/// or a mark caught, how many of those stand on an entry, by the entry's kind, and where the unmatched ones were.
/// </summary>
public sealed record TrailReport(int Pickups, int PickupsMatched, int Sightings, int SightingsMatched,
    IReadOnlyDictionary<string, int> Kinds, IReadOnlyList<(float X, float Z)> Unmatched);

/// <summary>Checks a dev-mode message log's pickup, sonar and mark lines against <see cref="FieldInteractables"/>, by
/// position across the ground, whatever field the log was in. Reads only the numbers in those lines.</summary>
public static partial class InteractableTrail
{
    /// <summary>How far, in world units across the ground, a sighting may be from an entry to stand on it.</summary>
    public const float Reach = 5;

    /// <summary>The report for <paramref name="lines"/> against <paramref name="fields"/>.</summary>
    public static TrailReport Check(IEnumerable<string> lines, IReadOnlyList<FieldInteractables> fields)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(fields);
        var pickups = new Dictionary<int, (float X, float Z)>();
        // One thing per place: a sonar line's 0.1 and a mark's whole units put the same thing a little apart.
        var sightings = new List<(float X, float Z)>();
        void Sight((float X, float Z) at)
        {
            if (!sightings.Any(s => ((s.X - at.X) * (s.X - at.X)) + ((s.Z - at.Z) * (s.Z - at.Z)) <= Reach * Reach))
            {
                sightings.Add(at);
            }
        }
        foreach (var line in lines)
        {
            if (PickupLine().Match(line) is { Success: true } pickup)
            {
                var at = (Num(pickup.Groups[1]), Num(pickup.Groups[2]));
                if (at != (0, 0))
                {
                    pickups.TryAdd(int.Parse(pickup.Groups[3].Value, CultureInfo.InvariantCulture), at);
                }
            }
            else if (SonarLine().Match(line) is { Success: true } sonar)
            {
                Sight((Num(sonar.Groups[1]), Num(sonar.Groups[2])));
            }
            else if (line.Contains(" ms field mark ", StringComparison.Ordinal))
            {
                foreach (Match mark in MarkEntry().Matches(line))
                {
                    Sight((Num(mark.Groups[1]), Num(mark.Groups[2])));
                }
            }
        }

        var matchedPickups = pickups.Count(p => fields.SelectMany(f => f.Pickups)
            .Any(e => e.Row?.Bit == p.Key && Near(e.At, p.Value)));
        var kinds = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var unmatched = new List<(float X, float Z)>();
        foreach (var at in sightings.OrderBy(s => s.X).ThenBy(s => s.Z))
        {
            if (KindAt(fields, at) is { } kind)
            {
                kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
            }
            else
            {
                unmatched.Add(at);
            }
        }
        return new(pickups.Count, matchedPickups, sightings.Count, sightings.Count - unmatched.Count, kinds, unmatched);
    }

    /// <summary>The report as lines for the console: counts and positions only.</summary>
    public static string Describe(TrailReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var kinds = string.Join(", ", report.Kinds.Select(k => $"{k.Key} {k.Value}"));
        var unmatched = string.Join(" ", report.Unmatched.Select(u =>
            string.Create(CultureInfo.InvariantCulture, $"({u.X:0},{u.Z:0})")));
        return string.Create(CultureInfo.InvariantCulture,
            $"pickups read: {report.Pickups}, in the data at the same bit and place: {report.PickupsMatched}\n" +
            $"sonar and mark sightings: {report.Sightings}, on an entry: {report.SightingsMatched} ({kinds})\n" +
            $"not on an entry: {(unmatched.Length == 0 ? "none" : unmatched)}\n");
    }

    private static string? KindAt(IReadOnlyList<FieldInteractables> fields, (float X, float Z) at)
    {
        foreach (var f in fields)
        {
            if (f.Pickups.Any(p => Near(p.At, at)))
            {
                return "pickup";
            }
            if (f.Chests.Any(p => Near(p.At, at)))
            {
                return "chest";
            }
            if (f.Examines.Any(p => Near(p.At, at)))
            {
                return "examine";
            }
            if (f.Objects.Any(p => Near(p.At, at)))
            {
                return "object";
            }
            if (f.Gimmicks.Any(p => Near(p.At, at)))
            {
                return "gimmick";
            }
        }
        return null;
    }

    private static bool Near(System.Numerics.Vector3 entry, (float X, float Z) at)
    {
        var dx = entry.X - at.X;
        var dz = entry.Z - at.Z;
        return (dx * dx) + (dz * dz) <= Reach * Reach;
    }

    private static float Num(Group group) => float.Parse(group.Value, CultureInfo.InvariantCulture);

    // "capture pickup unit=… at=-7821,-17180 row=0 link=-1 bit=294 taken=1"
    [GeneratedRegex(@" ms capture pickup .*?\bat=(-?[0-9.]+),(-?[0-9.]+) .*?\bbit=([0-9]+)\b")]
    private static partial Regex PickupLine();

    // "field sonar first kind=Objects set=C id=? distance=3942 at=(-7821,1075.3,-17180.4)": objects only, not people
    // or exits.
    [GeneratedRegex(@" ms field sonar first kind=Objects .*?\bat=\((-?[0-9.]+),-?[0-9.]+,(-?[0-9.]+)\)")]
    private static partial Regex SonarLine();

    // A mark's active entries such as "Pickup@-4923,9401" or "Examinable@388,1220".
    [GeneratedRegex(@"[A-Za-z]+@(-?[0-9.]+),(-?[0-9.]+)")]
    private static partial Regex MarkEntry();
}
