using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Metaphor.Features.Field;

namespace Metaphor.FieldWalk;

/// <summary>A stretch of a walk in which the mod said and played nothing, from <paramref name="FromMs"/> to
/// <paramref name="ToMs"/>, starting at (<paramref name="X"/>, <paramref name="Z"/>).</summary>
public sealed record SilentStretch(long FromMs, long ToMs, float X, float Z);

/// <summary>A walk's summary (#1871): whether the player reached the row's target and how long it took, how often the
/// mod said it had no marker, the dead ends and loops the player walked, the long silences, and, when it failed, why.
/// </summary>
/// <param name="Fixture">The test map's name.</param>
/// <param name="Player">The player's name.</param>
/// <param name="Reached">Whether the goal's flag was set.</param>
/// <param name="Milliseconds">How long the walk ran.</param>
/// <param name="NoMarker">How many times the mod said there was no marker.</param>
/// <param name="DeadEnds">How many squares the player bumped in <see cref="DeadEndBumps"/> times or more.</param>
/// <param name="Loops">How many times the player came back to a square it had left
/// <see cref="LoopMilliseconds"/> or more before.</param>
/// <param name="Silences">Each stretch of <see cref="SilenceMilliseconds"/> or more with nothing said or played.</param>
/// <param name="Bumps">How many times the mod thudded.</param>
/// <param name="ObjectivePresses">How many times the player pressed the objective key.</param>
/// <param name="RoutePoints">How many route points the beacon stepped past (its soft mark).</param>
/// <param name="Map">The map the walk ended on.</param>
/// <param name="X">Where it ended.</param>
/// <param name="Z">Where it ended, the other ground axis.</param>
/// <param name="Why">On a failed walk, why: the player's reason and what the transcript shows.</param>
public sealed record WalkSummary(
    string Fixture, string Player, bool Reached, long Milliseconds, int NoMarker, int DeadEnds, int Loops,
    IReadOnlyList<SilentStretch> Silences, int Bumps, int ObjectivePresses, int RoutePoints, int Map, float X, float Z,
    string? Why)
{
    /// <summary>The squares dead ends and loops are counted in, in game units.</summary>
    public const float Square = 100;

    /// <summary>How many bumps in one square make it a dead end.</summary>
    public const int DeadEndBumps = 3;

    /// <summary>How long away from a square makes coming back a loop.</summary>
    public const long LoopMilliseconds = 3000;

    /// <summary>How long with nothing said or played is a long silence.</summary>
    public const long SilenceMilliseconds = 5000;

    // Bumps from which a failed walk's reason names the walls.
    private const int WallBumps = 5;

    /// <summary>The summary of <paramref name="session"/>'s walk on <paramref name="fixture"/> by
    /// <paramref name="player"/>.</summary>
    public static WalkSummary Of(string fixture, string player, WalkSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var transcript = session.Transcript;
        var bumps = transcript.Where(entry => entry is { Kind: EntryKind.Cue } && entry.Text.StartsWith("hold Bump", StringComparison.Ordinal)).ToList();
        var deadEnds = bumps
            .GroupBy(entry => (entry.Map, (int)MathF.Floor(entry.X / Square), (int)MathF.Floor(entry.Z / Square)))
            .Count(square => square.Count() >= DeadEndBumps);
        var game = session.Game;
        var summary = new WalkSummary(
            fixture, player, session.Reached, session.Elapsed,
            transcript.Count(entry => entry.Kind == EntryKind.Said &&
                (entry.Text.StartsWith(ObjectiveGuide.NoPointsText, StringComparison.Ordinal) ||
                 entry.Text.StartsWith(ObjectiveGuide.NoMarkerText, StringComparison.Ordinal))),
            deadEnds, CountLoops(session.Squares), FindSilences(transcript, session.Elapsed), bumps.Count,
            session.Presses.GetValueOrDefault(FieldBindings.Default.ObjectiveKey),
            transcript.Count(entry => entry.Kind == EntryKind.Cue && entry.Text.StartsWith("play Mark", StringComparison.Ordinal)),
            game.Map.Id, game.X, game.Z, null);
        return session.Reached ? summary : summary with { Why = Explain(summary, session, bumps.LastOrDefault()) };
    }

    /// <summary>The summary in a few lines of text.</summary>
    public string ToText()
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture,
            $"{Fixture}, {Player}: {(Reached ? "reached" : "not reached")} in {Milliseconds / 1000.0:0.0} s, ended on map {Map} at ({X:0}, {Z:0})\n");
        if (Why is not null)
        {
            text.Append(CultureInfo.InvariantCulture, $"  why: {Why}\n");
        }
        text.Append(CultureInfo.InvariantCulture,
            $"  no marker: {NoMarker}, dead ends: {DeadEnds}, loops: {Loops}, long silences: {Silences.Count}, bumps: {Bumps}, O presses: {ObjectivePresses}, route points: {RoutePoints}\n");
        return text.ToString();
    }

    // Returns to a square left LoopMilliseconds or more before.
    private static int CountLoops(IReadOnlyList<(long Ms, int Map, int I, int J)> squares)
    {
        var left = new Dictionary<(int Map, int I, int J), long>();
        var loops = 0;
        for (var n = 0; n < squares.Count; n++)
        {
            var (ms, map, i, j) = squares[n];
            if (left.TryGetValue((map, i, j), out var leftAt) && ms - leftAt >= LoopMilliseconds)
            {
                loops++;
            }
            if (n + 1 < squares.Count)
            {
                left[(map, i, j)] = squares[n + 1].Ms;
            }
        }
        return loops;
    }

    // The gaps of SilenceMilliseconds or more between things said or played, from the start to the end.
    private static List<SilentStretch> FindSilences(IReadOnlyList<TranscriptEntry> transcript, long end)
    {
        var heard = transcript.Where(entry => entry.Kind != EntryKind.Act).ToList();
        var stretches = new List<SilentStretch>();
        var from = 0L;
        var at = transcript.Count > 0 ? (transcript[0].X, transcript[0].Z) : (0f, 0f);
        foreach (var entry in heard.Append(null))
        {
            var to = entry?.Ms ?? end;
            if (to - from >= SilenceMilliseconds)
            {
                stretches.Add(new(from, to, at.Item1, at.Item2));
            }
            if (entry is not null)
            {
                (from, at) = (entry.Ms, (entry.X, entry.Z));
            }
        }
        return stretches;
    }

    // A failed walk's reason: the player's, or the budget, then what the transcript shows.
    private static string Explain(WalkSummary summary, WalkSession session, TranscriptEntry? lastBump)
    {
        var reasons = new List<string>
        {
            session.GaveUp is { } gaveUp
                ? "the player gave up: " + gaveUp
                : string.Create(CultureInfo.InvariantCulture, $"the {session.BudgetMilliseconds / 1000.0:0} s budget ran out"),
        };
        if (summary.Bumps >= WallBumps && lastBump is not null)
        {
            reasons.Add(string.Create(CultureInfo.InvariantCulture,
                $"the guidance led into walls: {summary.Bumps} bumps, {summary.DeadEnds} dead ends, the last near ({lastBump.X:0}, {lastBump.Z:0})"));
        }
        if (summary.NoMarker > 0)
        {
            reasons.Add(string.Create(CultureInfo.InvariantCulture, $"the mod said {summary.NoMarker} times it had no marker"));
        }
        if (summary.Silences.Count > 0)
        {
            var longest = summary.Silences.Max(stretch => stretch.ToMs - stretch.FromMs);
            reasons.Add(string.Create(CultureInfo.InvariantCulture, $"the mod fell silent for up to {longest / 1000.0:0.0} s"));
        }
        return string.Join("; ", reasons);
    }
}

/// <summary>A walk's summary and its full transcript (#1871); <paramref name="Path"/>, the player's poses, goes only
/// into an export (<see cref="WalkExport"/>), not the report's JSON.</summary>
public sealed record WalkReport(
    WalkSummary Summary, IReadOnlyList<TranscriptEntry> Transcript, [property: JsonIgnore] IReadOnlyList<WalkPose>? Path = null)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>The report as JSON.</summary>
    public string ToJson() => JsonSerializer.Serialize(this, Json);
}
