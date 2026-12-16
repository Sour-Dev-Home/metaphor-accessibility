namespace Metaphor.Features.Field;

/// <summary>A target the <see cref="Beacon"/> can't name yet (#2040): the objective key found several places, and the one
/// to guide to needs a walking route planned to each, too slow for a key press on a large field: PR #2039 measured
/// 1.4 s for one search outside the game, build 548ddc95; the wait in the game is [NEEDS VERIFICATION].
/// <paramref name="run"/> runs <paramref name="pick"/> off the game's thread; everything it needs of the game was read
/// on the press.</summary>
/// <param name="name">What the lines call the target when every place has that name and the player is at none of them, so
/// "Guiding to" it is true whichever is picked; else null, and <see cref="FindingText"/> is said first.</param>
/// <param name="pick">Picks the target; what it is given says whether it is still wanted, so a dropped pick can stop
/// planning.</param>
/// <param name="run">Runs the pick, as <see cref="BackgroundRun.On{T}"/> does.</param>
public sealed class BeaconChoice(
    string? name, Func<Func<bool>, BeaconTarget> pick, Func<Func<BeaconTarget>, Task<BeaconTarget>> run)
{
    /// <summary>What is said at once when what is said next depends on the place picked.</summary>
    public const string FindingText = "Finding the way";

    private volatile bool dropped;

    /// <summary>The target's name, whichever place is picked, or null when that depends on the pick.</summary>
    public string? Name { get; } = name;

    /// <summary>Starts the pick.</summary>
    public Task<BeaconTarget> Begin() => run(() => pick(() => !dropped));

    /// <summary>Nobody waits for the pick any more.</summary>
    public void Drop() => dropped = true;
}
