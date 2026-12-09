using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle;

/// <summary>Each hit to the hit lines, then to the affinities and the new conditions (#164), in order.</summary>
internal sealed class BattleHitFanOut(params IBattleHitObserver[] observers) : IBattleHitObserver
{
    public void Observe(BattleHit hit)
    {
        foreach (var observer in observers)
        {
            observer.Observe(hit);
        }
    }
}

/// <summary>Each enemy list to the hit lines, then to the start stun (#772) and the new conditions (#164), in order.
/// </summary>
internal sealed class BattleEnemyFanOut(params IBattleEnemyObserver[] observers) : IBattleEnemyObserver
{
    public void Enemies(long package, IReadOnlyList<long> records) => Enemies(package, records, null);

    // With the places on screen (#1447), which the hit lines take.
    public void Enemies(long package, IReadOnlyList<long> records, IReadOnlyList<int>? places)
    {
        foreach (var observer in observers)
        {
            observer.Enemies(package, records, places);
        }
    }
}

/// <summary>Each results screen's numbers to the rewards line, the Debug encounter log (#1586), then the level-up and
/// rank-up watches (#1765), in order.</summary>
internal sealed class BattleResultsFanOut(params IBattleResultsObserver[] observers) : IBattleResultsObserver
{
    public void Opened(BattleResultNumbers numbers, IReadOnlyList<BattleSpoil>? spoils = null)
    {
        foreach (var observer in observers)
        {
            observer.Opened(numbers, spoils);
        }
    }
}

/// <summary>Each battle round to the Auto Battle line (#257), then the retry line (#262), in order.</summary>
internal sealed class BattleRoundFanOut(params IBattleRoundObserver[] observers) : IBattleRoundObserver
{
    // Asked on every battle frame, so no enumerator is made.
    public bool Wanted => Array.Exists(observers, observer => observer.Wanted);

    public void Round(long package, BattleRound round)
    {
        foreach (var observer in observers)
        {
            observer.Round(package, round);
        }
    }
}
