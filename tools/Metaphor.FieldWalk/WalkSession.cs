using System.Globalization;

namespace Metaphor.FieldWalk;

/// <summary>What a transcript line is: a line the mod said, a sound it made, or what the player did.</summary>
public enum EntryKind
{
    /// <summary>A line the mod said.</summary>
    Said,

    /// <summary>A sound the mod played or held.</summary>
    Cue,

    /// <summary>What the player did, and why.</summary>
    Act,
}

/// <summary>A sound as the transcript keeps it: <paramref name="Action"/> <c>play</c> for a cue played or <c>hold</c>
/// for a tone held, <paramref name="Name"/> the cue or the channel, <paramref name="Hertz"/> a held tone's pitch (none
/// for a cue played), and <paramref name="Pan"/> from -1 (left) to 1 (right).</summary>
public sealed record CueSound(string Action, string Name, double? Hertz, double Pan);

/// <summary>Where the player stood and faced at <paramref name="Ms"/>; <paramref name="Heading"/> as
/// <see cref="Features.Field.FieldPose.Heading"/>, in radians: 0 faces +Z, π/2 faces +X.</summary>
public sealed record WalkPose(long Ms, int Map, float X, float Y, float Z, double Heading);

/// <summary>One transcript line: when (milliseconds since the walk began), where the player stood and faced, and what;
/// a cue line also keeps its <see cref="CueSound"/>.</summary>
public sealed record TranscriptEntry(
    long Ms, EntryKind Kind, string Text, int Map, float X, float Y, float Z, double Heading = 0, CueSound? Sound = null)
{
    /// <summary>The line as one row of text.</summary>
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture,
        $"{Ms / 1000.0,7:0.00}s  map {Map} ({X:0}, {Y:0}, {Z:0})  {Kind.ToString().ToLowerInvariant(),-4}  {Text}");
}

/// <summary>All a player who can't see the map has (#1871): what the mod said and played since they last listened,
/// their keys, and their own sense of time. <see cref="Finished"/> is the judge stopping the walk, not a hint.</summary>
public interface IWalkSeat
{
    /// <summary>The milliseconds since the walk began.</summary>
    long Elapsed { get; }

    /// <summary>Whether the walk is over.</summary>
    bool Finished { get; }

    /// <summary>The lines and sounds since the last call.</summary>
    (IReadOnlyList<string> Lines, IReadOnlyList<CueCall> Cues) Hear();

    /// <summary>Holds <paramref name="keys"/> for <paramref name="milliseconds"/>.</summary>
    void Hold(int milliseconds, params int[] keys);

    /// <summary>Presses <paramref name="key"/> once.</summary>
    void Press(int key);

    /// <summary>Notes what the player did and why.</summary>
    void Act(string text);

    /// <summary>Ends the walk, saying why.</summary>
    void GiveUp(string why);
}

/// <summary>What one player hears and does on a <see cref="VirtualField"/> (#1871): it steps the walk, writes the
/// transcript of every line, sound and act with its time and place, and judges the walk against the fixture's
/// <see cref="WalkGoal"/> after each step.</summary>
public sealed class WalkSession : IWalkSeat
{
    private readonly VirtualField field;
    private readonly List<TranscriptEntry> transcript = [];
    private readonly List<(long Ms, int Map, int I, int J)> squares = [];
    private readonly List<WalkPose> path = [];
    private readonly Dictionary<int, int> presses = [];
    private readonly long started;
    private int heardLines;
    private int heardCues;
    private int writtenLines;
    private int writtenCues;
    private int writtenCrossings;

    /// <summary>A session on <paramref name="field"/> that may run <paramref name="budgetMilliseconds"/>.</summary>
    public WalkSession(VirtualField field, long budgetMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(field);
        this.field = field;
        BudgetMilliseconds = budgetMilliseconds;
        started = field.Now;
        // What the mod said and played while it started is the walk's opening.
        Write();
        Track();
    }

    /// <summary>The fake game, for the scripted route player's map and for the judge; the follow-the-mod player never
    /// reads it.</summary>
    public FakeFieldGame Game => field.Game;

    /// <summary>The test map's goal, if any.</summary>
    public WalkGoal? Goal => field.Fixture.Goal;

    /// <summary>The milliseconds since the walk began.</summary>
    public long Elapsed => field.Now - started;

    /// <summary>The walk's time budget.</summary>
    public long BudgetMilliseconds { get; }

    /// <summary>Whether the goal's flag is set.</summary>
    public bool Reached => Goal is { } goal && field.Game.Has(goal.Flag);

    /// <summary>Whether the walk is over: the goal reached, the budget spent, or the player gave up.</summary>
    public bool Finished => Reached || Elapsed >= BudgetMilliseconds || GaveUp is not null;

    /// <summary>Why the player gave up, or null.</summary>
    public string? GaveUp { get; private set; }

    /// <summary>Every transcript line so far.</summary>
    public IReadOnlyList<TranscriptEntry> Transcript => transcript;

    /// <summary>Each square of <see cref="WalkSummary.Square"/> units the player entered, when, in order.</summary>
    public IReadOnlyList<(long Ms, int Map, int I, int J)> Squares => squares;

    /// <summary>The player's pose at the start and at each frame it moved or turned, for replaying the walk.</summary>
    public IReadOnlyList<WalkPose> Path => path;

    /// <summary>How many times each key was pressed.</summary>
    public IReadOnlyDictionary<int, int> Presses => presses;

    /// <summary>Holds <paramref name="keys"/> for <paramref name="milliseconds"/> (less if the walk ends), frame by
    /// frame, writing what the mod says and plays.</summary>
    public void Hold(int milliseconds, params int[] keys)
    {
        for (var left = milliseconds; left > 0 && !Finished; left -= VirtualField.FrameMilliseconds)
        {
            field.Hold(VirtualField.FrameMilliseconds, keys);
            Write();
            Track();
        }
    }

    /// <summary>Presses <paramref name="key"/> once.</summary>
    public void Press(int key)
    {
        if (Finished)
        {
            return;
        }
        presses[key] = presses.GetValueOrDefault(key) + 1;
        Hold(VirtualField.FrameMilliseconds, key);
        Hold(VirtualField.FrameMilliseconds);
    }

    /// <summary>Writes what the player did, and why, to the transcript.</summary>
    public void Act(string text) => Add(EntryKind.Act, text);

    /// <summary>Ends the walk, saying <paramref name="why"/>.</summary>
    public void GiveUp(string why)
    {
        GaveUp = why;
        Act("gives up: " + why);
    }

    /// <summary>The lines and sounds since the last call: all a player can know.</summary>
    public (IReadOnlyList<string> Lines, IReadOnlyList<CueCall> Cues) Hear()
    {
        var lines = field.SaidSince(heardLines);
        var cues = field.Cues.Since(heardCues);
        heardLines += lines.Count;
        heardCues += cues.Count;
        return (lines, cues);
    }

    private void Write()
    {
        foreach (var (map, spot) in field.Game.Crossed.Skip(writtenCrossings))
        {
            Add(EntryKind.Act, "assumed crossing: " + spot.Kind switch
            {
                ThingKind.Hole => FormattableString.Invariant($"map {map}'s hole in the floor lets the player walk from ({spot.X:0}, {spot.Z:0}) to ({spot.Lands!.X:0}, {spot.Lands.Z:0})"),
                ThingKind.Menu => FormattableString.Invariant($"map {map}'s {spot.Id} takes the player to map {spot.Leads!.Map}"),
                ThingKind.Door => FormattableString.Invariant($"map {map}'s {spot.Id} opens on a scene that puts the player at ({spot.Lands!.X:0}, {spot.Lands.Z:0})"),
                ThingKind.Trigger => FormattableString.Invariant($"map {map}'s prompt {spot.Id} is answered yes"),
                _ => FormattableString.Invariant($"map {map}'s spot {spot.Id} takes the player from ({spot.X:0}, {spot.Z:0}) to ({spot.Lands!.X:0}, {spot.Lands.Z:0})"),
            });
        }
        writtenCrossings = field.Game.Crossed.Count;
        foreach (var line in field.SaidSince(writtenLines))
        {
            Add(EntryKind.Said, line);
        }
        writtenLines = field.Said.Count;
        var cues = field.Cues.Since(writtenCues);
        writtenCues += cues.Count;
        foreach (var call in cues)
        {
            if (Describe(call) is { } text)
            {
                Add(EntryKind.Cue, text, Sound(call));
            }
        }
    }

    // Notes the player's pose when it changed, and the square it stands in when that differs from the last.
    private void Track()
    {
        var game = field.Game;
        if (path.Count == 0 || (path[^1].Map, path[^1].X, path[^1].Y, path[^1].Z, path[^1].Heading) !=
            (game.Map.Id, game.X, game.Y, game.Z, game.Heading))
        {
            path.Add(new(Elapsed, game.Map.Id, game.X, game.Y, game.Z, game.Heading));
        }
        var (map, i, j) = (game.Map.Id, (int)MathF.Floor(game.X / WalkSummary.Square), (int)MathF.Floor(game.Z / WalkSummary.Square));
        if (squares.Count == 0 || (squares[^1].Map, squares[^1].I, squares[^1].J) != (map, i, j))
        {
            squares.Add((Elapsed, map, i, j));
        }
    }

    private void Add(EntryKind kind, string text, CueSound? sound = null)
    {
        var game = field.Game;
        transcript.Add(new(Elapsed, kind, text, game.Map.Id, game.X, game.Y, game.Z, game.Heading, sound));
    }

    // A sound's kind, pitch and pan, for a call Describe writes a line for.
    private static CueSound? Sound(CueCall call) => call switch
    {
        { Played: { } cue } => new("play", cue.ToString(), null, call.Pan),
        { Channel: { } channel, Tone: { } tone } => new("hold", channel.ToString(), tone.Hertz, tone.Pan),
        _ => null,
    };

    // A sound as a transcript line; a channel silenced is no sound and no line.
    internal static string? Describe(CueCall call) => call switch
    {
        { Played: { } cue } => string.Create(CultureInfo.InvariantCulture, $"play {cue} pan {call.Pan:0.00}"),
        { Channel: { } channel, Tone: { } tone } => string.Create(
            CultureInfo.InvariantCulture, $"hold {channel} {tone.Hertz:0} Hz pan {tone.Pan:0.00}"),
        _ => null,
    };
}
