namespace Metaphor.Core.Battle;

/// <summary>When the battle package's per-frame update last ran (#1254), so a battle with no field scene still counts as
/// one (<see cref="BattleScene.IsBattle(string?, bool)"/>). <paramref name="now"/> is a millisecond clock. The update
/// runs on the game's thread and the reads come from hooks, so the time is read and written whole.</summary>
public sealed class BattleHeartbeat(Func<long> now)
{
    /// <summary>How long after the last update the package still counts as running; a few dozen frames.</summary>
    public const long RunningForMilliseconds = 500;

    private long last = long.MinValue;

    /// <summary>The package's update ran.</summary>
    public void Beat() => Interlocked.Exchange(ref last, now());

    /// <summary>Whether the update ran in the last <see cref="RunningForMilliseconds"/>.</summary>
    public bool Running()
    {
        var at = Interlocked.Read(ref last);
        return at != long.MinValue && now() - at <= RunningForMilliseconds;
    }
}
