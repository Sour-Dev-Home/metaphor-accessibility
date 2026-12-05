namespace Metaphor.Core.Battle;

/// <summary>Keeps the package hook's latest enemy list and hands each on to <paramref name="next"/> (#253), so the name
/// fetch hook can look for those records on its stack (<see cref="StackUnits"/>). Safe from any game thread.</summary>
public sealed class LatestEnemyRecords(IBattleEnemyObserver next) : IBattleEnemyObserver
{
    private long[] records = [];

    /// <summary>The records of the latest list, empty before the first.</summary>
    public IReadOnlyList<long> Records => Volatile.Read(ref records);

    public void Enemies(long package, IReadOnlyList<long> records) => Enemies(package, records, null);

    public void Enemies(long package, IReadOnlyList<long> records, IReadOnlyList<int>? places)
    {
        ArgumentNullException.ThrowIfNull(records);
        Volatile.Write(ref this.records, [.. records]);
        next.Enemies(package, records, places);
    }
}
