using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>The blocked-bump log (#2198), per field file (<c>f_AAAA_BBB</c>), kept per install in
/// <see cref="FileName"/> in the mod's config folder like <see cref="MapBookmarks"/>: positions, facings and times as
/// numbers only, nothing personal and nothing written to the game. Written through <see cref="ConfigFile.Writer"/>
/// (a temporary file, then a move; an unreadable file kept as <c>.bad</c> first); each save is handed over under the lock, so an older snapshot never queues after a newer one. The spots the log confirms
/// (<see cref="BumpSpots"/>) are worked out on each change, so reading them is a lookup. Safe from any thread.</summary>
public sealed class BumpObstacles
{
    /// <summary>The file's name in the config folder.</summary>
    public const string FileName = "bump-obstacles.json";

    private const string What = "bump obstacles";

    /// <summary>The most bumps one field keeps; the oldest go first.</summary>
    public const int MaxPerField = 400;

    private readonly Lock gate = new();
    private readonly Dictionary<string, List<Bump>> fields = [];
    private readonly Dictionary<string, IReadOnlyList<Vector3>> confirmed = [];
    private readonly Action<string> save;

    /// <summary>A log holding what <paramref name="text"/> holds (none when null) that hands its whole file to
    /// <paramref name="save"/> after each change; <paramref name="problem"/> hears why a file was left unread.</summary>
    public BumpObstacles(string? text, Action<string> save, Action<string>? problem = null)
    {
        ArgumentNullException.ThrowIfNull(save);
        this.save = save;
        if (text is null)
        {
            return;
        }
        if (BumpLogFile.Parse(text) is not { } read)
        {
            LeftUnread = true;
            problem?.Invoke(What + ": the file isn't a bump log, so it was left unread");
            return;
        }
        foreach (var (field, bumps) in read)
        {
            fields[field] = bumps.Count > MaxPerField ? bumps[^MaxPerField..] : bumps;
            Refresh(field);
        }
    }

    /// <summary>The log in <paramref name="folder"/>'s <see cref="FileName"/>, read once now and written off the
    /// caller's thread after each change; with no folder, a log kept for this session only.</summary>
    public static BumpObstacles Load(string? folder, Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        if (folder is null)
        {
            return new BumpObstacles(null, _ => { });
        }
        var path = Path.Combine(folder, FileName);
        var (text, unreadable) = ConfigFile.Read(path, BumpLogFile.MaxSize, What, problem);
        BumpObstacles? store = null;
        var writer = ConfigFile.Writer(path, What, () => unreadable || store!.LeftUnread, problem);
        store = new BumpObstacles(text, writer.Save, problem) { saved = writer.WhenIdle };
        return store;
    }

    /// <summary>True when the file this log was made from existed but couldn't be read; the first save then keeps the
    /// old file as <c>bump-obstacles.json.bad</c> instead of replacing it.</summary>
    public bool LeftUnread { get; private set; }

    private Func<Task> saved = () => Task.CompletedTask;

    /// <summary>A task that completes once every save made so far has reached the disk.</summary>
    public Task WhenSaved() => saved();

    /// <summary>Adds <paramref name="bump"/> to <paramref name="field"/> and saves the file.</summary>
    public void Add(string field, Bump bump)
    {
        ArgumentNullException.ThrowIfNull(field);
        lock (gate)
        {
            if (!fields.TryGetValue(field, out var bumps))
            {
                fields[field] = bumps = [];
            }
            bumps.Add(bump);
            if (bumps.Count > MaxPerField)
            {
                bumps.RemoveAt(0);
            }
            Refresh(field);
            save(BumpLogFile.Write(fields));
        }
    }

    /// <summary>Field <paramref name="field"/>'s bumps, in the order they came.</summary>
    public IReadOnlyList<Bump> Bumps(string field)
    {
        lock (gate)
        {
            return fields.TryGetValue(field, out var bumps) ? [.. bumps] : [];
        }
    }

    /// <summary>The centres of field <paramref name="field"/>'s confirmed spots. The same list comes back until a
    /// change, so a caller can tell nothing changed by its reference.</summary>
    public IReadOnlyList<Vector3> Confirmed(string field)
    {
        lock (gate)
        {
            return confirmed.TryGetValue(field, out var spots) ? spots : [];
        }
    }

    /// <summary>The confirmed spots of a field file's numbers, as <see cref="PropGraphs"/> asks for them: none while
    /// <paramref name="on"/> says the setting is off, so an off setting changes no route.</summary>
    public Func<int, int, IReadOnlyList<Vector3>> SpotsWhen(Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(on);
        return (a, b) => on() ? Confirmed(BumpLogFile.FieldName(a, b)) : [];
    }

    /// <summary>Forgets every spot of <paramref name="field"/>, confirmed or not, whose centre is within
    /// <see cref="BumpSpots.BlockRadius"/> across the ground of (<paramref name="x"/>, <paramref name="z"/>) and within
    /// a floor's reach of <paramref name="y"/>, with all its bumps, and saves the file. Returns how many spots went.
    /// </summary>
    public int Clear(string field, float x, float y, float z)
    {
        ArgumentNullException.ThrowIfNull(field);
        lock (gate)
        {
            if (!fields.TryGetValue(field, out var bumps))
            {
                return 0;
            }
            var near = BumpSpots.Merge(bumps).Where(spot => Within(spot.Centre, x, y, z)).ToList();
            if (near.Count == 0)
            {
                return 0;
            }
            var gone = near.SelectMany(spot => spot.Bumps).ToHashSet();
            bumps.RemoveAll(gone.Contains);
            Refresh(field);
            save(BumpLogFile.Write(fields));
            return near.Count;
        }
    }

    private static bool Within(Vector3 centre, float x, float y, float z)
    {
        var dx = centre.X - x;
        var dz = centre.Z - z;
        return (dx * dx) + (dz * dz) <= BumpSpots.BlockRadius * BumpSpots.BlockRadius &&
            Math.Abs(centre.Y - y) <= PropFootprints.FloorReach;
    }

    // Called under the gate, or from the constructor.
    private void Refresh(string field) => confirmed[field] = fields.TryGetValue(field, out var bumps)
        ? BumpSpots.ConfirmedCentres(bumps)
        : [];
}
