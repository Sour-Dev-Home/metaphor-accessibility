namespace Metaphor.Features.Battle;

/// <summary>Each enemy's name as the target cursor resolved it (#253, <see cref="TargetNames"/>), by its record, for the
/// action lines' exceptions (#1449, #855's decision of 2026-12-03: "516, 522, 495. Spear weak." rather than "Third enemy
/// weak"). Kept for the battle it was learned in only, since a record's address is reused by later battles. A name two
/// enemies of the battle share tells neither apart, so it names neither. Safe to call from several threads.</summary>
/// <param name="battle">The hit lines' battle number (<see cref="HitLines.Battle"/>).</param>
public sealed class EnemyNames(Func<long> battle)
{
    private readonly Func<long> battle = battle ?? throw new ArgumentNullException(nameof(battle));
    private readonly Lock gate = new();
    private readonly Dictionary<long, string> names = [];
    private long learnedIn = long.MinValue;

    /// <summary>The enemy whose record is <paramref name="target"/> is called <paramref name="name"/>.</summary>
    public void Learn(long target, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        lock (gate)
        {
            Current();
            names[target] = name;
        }
    }

    /// <summary>The name learned for <paramref name="target"/> this battle even when another enemy shares it (#2001), or
    /// null when none was.</summary>
    public string? Learned(long target)
    {
        lock (gate)
        {
            Current();
            return names.GetValueOrDefault(target);
        }
    }

    /// <summary>The name learned for <paramref name="target"/> this battle, or null when none was, or another enemy of
    /// the battle shares it.</summary>
    public string? NameOf(long target)
    {
        lock (gate)
        {
            Current();
            return names.TryGetValue(target, out var name) &&
                !names.Any(other => other.Key != target && string.Equals(other.Value, name, StringComparison.Ordinal))
                    ? name
                    : null;
        }
    }

    // Under the gate: forgets the names of an earlier battle.
    private void Current()
    {
        var now = battle();
        if (now != learnedIn)
        {
            names.Clear();
            learnedIn = now;
        }
    }
}
