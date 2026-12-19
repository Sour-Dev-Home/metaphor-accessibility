using System.Globalization;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Field;

/// <summary>What the enemy weaknesses key says (#2211): the nearest field enemy's encounter, read from the enemy itself
/// (<see cref="FieldUnit.Encounter"/>), as its enemies, each with its level and affinities in battle speech's words
/// (<see cref="AffinityWords"/>, weaknesses first), from the same enemy tables battle speech reads
/// (docs/findings/enemy-tables-affinities-exp-drops.md, game build 548ddc95…, Steam build 18330018). Every affinity is
/// said, found or not: the line is for preparing the fight. That the encounter read is the fight the strike starts is
/// [NEEDS VERIFICATION] beyond one logged battle (docs/findings/field-enemies-static.md).</summary>
public static class EnemyWeaknesses
{
    /// <summary>What is said with no living enemy in the field read.</summary>
    public const string NoEnemyText = "No enemy nearby.";

    /// <summary>What is said before the enemy tables have been read from the archive.</summary>
    public const string NotReadText = "Enemy data not read yet.";

    /// <summary>What is said when the enemy tables were read but the encounter table couldn't be.</summary>
    public const string UnreadableText = "Enemy fights can't be read.";

    /// <summary>What is said for an enemy whose encounter is unread, outside the table or empty.</summary>
    public const string UnknownText = "Enemy, its fight is not known.";

    /// <summary>The nearest enemy of <paramref name="view"/> across the ground that isn't defeated (HP 0), or null when
    /// none.</summary>
    public static FieldUnit? Nearest(FieldView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return view.Units.Where(unit => unit.Kind == FieldKind.Enemy && unit.Hp != 0)
            .MinBy(unit => Distance(view, unit));
    }

    /// <summary>The ground distance from the player to <paramref name="unit"/>, in game units.</summary>
    public static double Distance(FieldView view, FieldUnit unit)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(unit);
        var dx = unit.X - view.X;
        var dz = unit.Z - view.Z;
        return Math.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>The line for encounter <paramref name="encounter"/> of <paramref name="encounters"/>: its enemies grouped
    /// by id in the order they first appear, each as its name from <paramref name="name"/> (else "Enemy"), how many,
    /// its level and its affinities, from <paramref name="enemy"/>. <see cref="NotReadText"/> before the encounters are
    /// read, <see cref="UnknownText"/> for an unknown or empty encounter. <paramref name="enemy"/> is null before the
    /// enemy tables are read (<see cref="NotReadText"/>); with it read and no encounters, the encounter table couldn't
    /// be (<see cref="UnreadableText"/>).</summary>
    public static string Line(
        int? encounter, IReadOnlyList<Encounter>? encounters, Func<int, EnemyRow?>? enemy, Func<int, string?> name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (enemy is null)
        {
            return NotReadText;
        }
        if (encounters is null)
        {
            return UnreadableText;
        }
        if (encounter is not { } id || id < 0 || id >= encounters.Count || encounters[id].Enemies.Count == 0)
        {
            return UnknownText;
        }
        var groups = encounters[id].Enemies.GroupBy(enemyId => enemyId)
            .Select(group => Group(group.Count(), enemy(group.Key), name(group.Key)));
        return string.Join(" ", groups);
    }

    // One id's part: "Enemy, level 6, weak to Fire.", "2 enemies, level 4, …" or "Bramble, 2 of them, level 4, …".
    private static string Group(int count, EnemyRow? row, string? name)
    {
        if (row is null)
        {
            return count == 1 ? "Unknown enemy." : Number(count) + " unknown enemies.";
        }
        var who = name is not null
            ? count == 1 ? name : $"{name}, {Number(count)} of them"
            : count == 1 ? "Enemy" : Number(count) + " enemies";
        var affinities = AffinityWords.Describe(element => row.Affinity(element).Flags, AffinityWords.AllElements);
        return $"{who}, level {Number(row.Level)}{(affinities is null ? "" : ", " + affinities)}.";
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
