namespace Metaphor.Core;

/// <summary>What the reward hook calls on <see cref="FieldRewardGrants"/>: a port the recording decorates (#1872).
/// </summary>
public interface IFieldRewardGrants
{
    /// <inheritdoc cref="FieldRewardGrants.Granted"/>
    void Granted(FieldRewardGrant grant);
}

/// <summary>Where the field reward grant hook hands each grant's items (#696), kept with when they came until the field
/// Result line takes them. The hook runs on the game's thread inside the strike that defeats an enemy
/// (<c>fldEnemy::vf58</c>, docs/findings/field-reward-grant-request-static.md); the line is said from the field's reads,
/// so both sides lock. Grants also come from a field pickup and a strike's chance drop, so the taker says only those
/// that came near its defeat.</summary>
public sealed class FieldRewardGrants(Func<long> clock) : IFieldRewardGrants
{
    /// <summary>The most grants kept; the oldest goes first, so grants nobody takes can't pile up.</summary>
    public const int Kept = 16;

    private readonly object gate = new();
    private readonly Queue<(long At, IReadOnlyList<FieldRewardItem> Items)> grants = new();

    /// <summary>Grants timed by <see cref="Environment.TickCount64"/>, the clock the field's reads use.</summary>
    public FieldRewardGrants()
        : this(() => Environment.TickCount64)
    {
    }

    /// <summary>A grant came: its items, if any, are kept with the time.</summary>
    public void Granted(FieldRewardGrant grant)
    {
        ArgumentNullException.ThrowIfNull(grant);
        if (grant.Items.Count == 0)
        {
            return;
        }
        var now = clock();
        lock (gate)
        {
            if (grants.Count == Kept)
            {
                grants.Dequeue();
            }
            grants.Enqueue((now, grant.Items));
        }
    }

    /// <summary>The items of the grants that came at or after <paramref name="since"/>, in order; every grant kept is
    /// dropped, so none is said twice.</summary>
    public IReadOnlyList<FieldRewardItem> Take(long since)
    {
        lock (gate)
        {
            var items = grants.Where(grant => grant.At >= since).SelectMany(grant => grant.Items).ToList();
            grants.Clear();
            return items;
        }
    }
}
