using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Logging;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Field;

/// <summary>A field's examine point (#687): a collision volume whose <c>.hittbl</c> row names a prompt label, and the
/// volume's centre from <c>.hit</c>.</summary>
/// <param name="Volume">The volume's name, such as <c>collision_action_002_00</c>.</param>
/// <param name="LabelHash">The label's MD5, 32 upper-case hex digits.</param>
/// <param name="X">The centre's world x.</param>
/// <param name="Y">The centre's world height.</param>
/// <param name="Z">The centre's world z.</param>
/// <param name="Row">The volume's <c>.hittbl</c> row (#949): its kind and the story flags that open it, or null when the
/// row has no script function.</param>
public readonly record struct ExaminePoint(
    string Volume, string LabelHash, float X, float Y, float Z, HitRow? Row = null);

/// <summary>Each field's examine points, read from the archive on the thread pool the first time a field is asked for,
/// and kept, as <see cref="FieldExitSource"/> does. A field without both files has none. Thread-safe.</summary>
public sealed class ExaminePointSource
{
    private readonly Func<string, int, byte[]?> read;
    private readonly Action<string> log;
    private readonly Func<Func<IReadOnlyList<ExaminePoint>?>, Task<IReadOnlyList<ExaminePoint>?>> run;
    private readonly ConcurrentDictionary<(int A, int B), Task<IReadOnlyList<ExaminePoint>?>> fields = new();

    /// <summary>A source that reads each file through <paramref name="read"/> (the archive path and the largest size to
    /// its bytes, or null when it has none), writes a line per field read to <paramref name="log"/>, and runs each read
    /// with <paramref name="run"/> (on the thread pool unless given).</summary>
    public ExaminePointSource(
        Func<string, int, byte[]?> read, Action<string> log,
        Func<Func<IReadOnlyList<ExaminePoint>?>, Task<IReadOnlyList<ExaminePoint>?>>? run = null)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(log);
        this.read = read;
        this.log = log;
        this.run = run ?? Task.Run;
    }

    /// <summary>A source over the archive <paramref name="open"/> opens read-only, once per file, each read on
    /// <paramref name="background"/> (the thread pool unless given, #1871).</summary>
    public static ExaminePointSource FromArchive(Func<Stream> open, Action<string> log, TaskScheduler? background = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        return new((path, max) =>
        {
            using var archive = open();
            return CpkArchive.ReadFile(archive, path, max);
        }, log, BackgroundRun.On<IReadOnlyList<ExaminePoint>?>(background ?? TaskScheduler.Default));
    }

    /// <summary>The labelled volumes of <paramref name="hits"/>, in their order, each with its row in
    /// <paramref name="rows"/> when given.</summary>
    public static IReadOnlyList<ExaminePoint> Join(
        IEnumerable<(string Name, float X, float Y, float Z)> hits, IReadOnlyDictionary<string, string> labels,
        IReadOnlyDictionary<string, HitRow>? rows = null)
    {
        ArgumentNullException.ThrowIfNull(hits);
        ArgumentNullException.ThrowIfNull(labels);
        return [.. hits.Where(hit => labels.ContainsKey(hit.Name))
            .Select(hit => new ExaminePoint(hit.Name, labels[hit.Name], hit.X, hit.Y, hit.Z,
                rows is not null && rows.TryGetValue(hit.Name, out var row) ? row : null))];
    }

    /// <summary>Field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s examine points once read, starting the read on the first ask; null
    /// while it runs, and when it failed (said once in the log).</summary>
    public IReadOnlyList<ExaminePoint>? For(int a, int b)
    {
        var task = fields.GetOrAdd((a, b), field => run(() => Load(field.A, field.B)));
        return task.IsCompletedSuccessfully ? task.Result : null;
    }

    [SuppressMessage("Design", "CA1031", Justification = "A failed read leaves the field without names; it must not reach the game.")]
    private IReadOnlyList<ExaminePoint>? Load(int a, int b)
    {
        var name = MapIconPoints.FieldName(a, b);
        var started = StepTimer.Start();
        try
        {
            var hitBytes = read(FieldExits.HitPath(a, b), FieldExits.MaxLayoutSize);
            var tableBytes = read(FieldExits.TablePath(a, b), FieldExits.MaxLayoutSize);
            if (hitBytes is null || tableBytes is null)
            {
                log($"examine names: {name}: 0 points (no file)");
                return [];
            }
            var hits = FieldExits.ParseHits(hitBytes);
            var labels = FieldExits.ParseLabels(tableBytes);
            if (hits is null || labels is null)
            {
                log($"examine names: {name}: unreadable ({(hits is null ? "hit " : "")}{(labels is null ? "table" : "")})");
                return null;
            }
            var points = Join(hits, labels, FieldExits.ParseTable(tableBytes));
            log(string.Create(CultureInfo.InvariantCulture,
                $"examine names: {name}: {points.Count} points {StepTimer.Took(started)}"));
            return points;
        }
        catch (Exception e)
        {
            log($"examine names: {name}: can't read: {e.GetType().Name}");
            return null;
        }
    }
}

/// <summary>The field reads with each nameless thing to examine called by the game's own name for the examine point
/// beside it (#687), only while <see cref="ExamineFeature.ExamineNames"/> is on: "Shop Igniter" rather than "Something to
/// examine". The names table, applied later by each feature, still wins. The point is the nearest labelled volume
/// within <see cref="Reach"/> across the ground, as the game's layout files place it on game build 548ddc95… (Steam
/// build 18330018; docs/findings/field-examine-points-name-things-to-examine.md). That a thing and its point sit that
/// close in play is [NEEDS VERIFICATION] by ear. Testing.</summary>
/// <param name="inner">The reads to name.</param>
/// <param name="fileOf">A map id's field file numbers, or null when unknown.</param>
/// <param name="points">Each field's examine points, or null while loading.</param>
/// <param name="nameOf">The words for a label hash, or null when it isn't an examine point's label.</param>
/// <param name="on">Whether the setting is on, read on each read.</param>
public sealed class ExamineNamesGate(
    IFieldReads inner, Func<int, (int A, int B)?> fileOf, Func<int, int, IReadOnlyList<ExaminePoint>?> points,
    Func<string, string?> nameOf, Func<bool> on) : IFieldReads
{
    /// <summary>How far across the ground, in world units, a thing may be from its point's centre: a little under the
    /// spacing of the map 1 shop windows' points, about 290 to 530 apart.</summary>
    public const float Reach = 250f;

    public bool InFreeRoam() => inner.InFreeRoam();

    public bool InputLocked() => inner.InputLocked();

    public FieldView? Read() => inner.Read() is { } view ? Name(view) : null;

    public FieldView? ReadArea() => inner.ReadArea() is { } view ? Name(view) : null;

    public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) => inner.ReadOptIn(around, lists);

    public int? MapId() => inner.MapId();

    public FieldPose? ReadPose() => inner.ReadPose();

    public string? PlayerLocks() => inner.PlayerLocks();

    /// <summary>What a point is called: <paramref name="message"/>'s first line, cleaned, when its label is an
    /// <c>AccessPointName.msg</c> one; null for none, an empty line, and other files' labels, such as the
    /// <c>MapName.msg</c> places an exit's row names.</summary>
    public static string? Words(GameMessage? message, Func<string, string> clean)
    {
        ArgumentNullException.ThrowIfNull(clean);
        if (message is null || !message.Label.StartsWith(PointLabel, StringComparison.Ordinal))
        {
            return null;
        }
        var line = clean(message.Text).Split('\n', 2)[0].Trim();
        return line.Length > 0 ? line : null;
    }

    private const string PointLabel = "AccessPointName_";

    private static bool Nameless(FieldUnit unit) => unit.Says == NearbyKind.Examine && unit.Name is null;

    private FieldView Name(FieldView view)
    {
        if (!view.Units.Any(Nameless) || !on() || view.MapId is not { } map || fileOf(map) is not { } file ||
            points(file.A, file.B) is not { Count: > 0 } found)
        {
            return view;
        }
        return view with
        {
            Units = [.. view.Units.Select(unit =>
                Nameless(unit) && Nearest(found, unit) is { } name ? unit with { Name = name } : unit)],
        };
    }

    private string? Nearest(IReadOnlyList<ExaminePoint> found, FieldUnit unit)
    {
        string? best = null;
        var bestDistance = Reach * Reach;
        foreach (var point in found)
        {
            var dx = point.X - unit.X;
            var dz = point.Z - unit.Z;
            var distance = (dx * dx) + (dz * dz);
            if (distance <= bestDistance && Word(point.LabelHash) is { } name)
            {
                best = name;
                bestDistance = distance;
            }
        }
        return best;
    }

    // A label's words, kept once found so a read after the first cleans nothing; a label not yet compiled is asked again.
    private string? Word(string hash)
    {
        if (words.TryGetValue(hash, out var known))
        {
            return known;
        }
        var found = nameOf(hash);
        if (found is not null)
        {
            words[hash] = found;
        }
        return found;
    }

    private readonly ConcurrentDictionary<string, string> words = new(StringComparer.Ordinal);
}
