using System.Globalization;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>Dev mode only (#2211): ties the field enemy the player met to the battle it started, so a by-ear session
/// settles whether <see cref="FieldUnit.Encounter"/> is the fight the strike starts. While its setting is on it reads the
/// field at most every <see cref="ReadIntervalMilliseconds"/> in free roam and keeps the nearest living enemy; when the
/// battle's enemy list comes (the battle feature's <c>enemies</c> playthrough event, each enemy's <c>Enemy.TBL</c> row),
/// it logs that enemy's encounter, the encounter table's enemy ids for it, and whether they are the battle's, in any
/// order. Speaks nothing; <see cref="Heard"/> is safe from any game thread.</summary>
/// <param name="field">The field reads.</param>
/// <param name="clock">The mod's clock, in milliseconds.</param>
/// <param name="log">The dev log.</param>
/// <param name="encounters">The encounter table's rows, or null before they are read.</param>
[FeatureSetting<FieldFeature>(FieldFeature.EnemyWeaknesses)]
public sealed class EncounterTieLog(
    IFieldReads field, Func<long> clock, Action<string> log, Func<IReadOnlyList<Encounter>?> encounters)
    : IInputControls
{
    /// <summary>The least time between two reads of the field: an enemy in contact is within this of the battle.</summary>
    public const long ReadIntervalMilliseconds = 250;

    private readonly IFieldReads field = field ?? throw new ArgumentNullException(nameof(field));
    private readonly Func<long> clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly Action<string> log = log ?? throw new ArgumentNullException(nameof(log));
    private readonly Func<IReadOnlyList<Encounter>?> encounters =
        encounters ?? throw new ArgumentNullException(nameof(encounters));
    private readonly Lock gate = new();
    private long readAt = long.MinValue;
    private (int? Encounter, double Distance, long At)? last;

    /// <summary>Whether the enemy weaknesses setting is on; off when unset.</summary>
    public Func<bool> On { get; init; } = () => false;

    /// <summary>Starts reading the encounter table, called on each poll while on; none when unset.</summary>
    public Action Load { get; init; } = () => { };

    /// <inheritdoc/>
    public int Pad(int pad, int buttons, bool made) => buttons;

    /// <summary>Polls on each read of the keys, taking none.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Poll();
        return keys;
    }

    /// <summary>Reads the field's nearest living enemy, at most every <see cref="ReadIntervalMilliseconds"/> while on
    /// and in free roam.</summary>
    public void Poll()
    {
        if (!On())
        {
            return;
        }
        Load();
        if (!field.InFreeRoam())
        {
            return;
        }
        var now = clock();
        lock (gate)
        {
            if (readAt != long.MinValue && now - readAt < ReadIntervalMilliseconds)
            {
                return;
            }
            readAt = now;
        }
        if (field.Read() is { } view && EnemyWeaknesses.Nearest(view) is { } enemy)
        {
            lock (gate)
            {
                last = (enemy.Encounter, EnemyWeaknesses.Distance(view, enemy), now);
            }
        }
    }

    /// <summary>A playthrough event: a battle's enemy list is logged beside the last enemy read.</summary>
    public void Heard(PlaythroughEvent happened)
    {
        ArgumentNullException.ThrowIfNull(happened);
        if (happened.Why != "enemies" || !On())
        {
            return;
        }
        var rows = happened.Data?.FirstOrDefault(pair => pair.Key == "rows").Value ?? "";
        (int? Encounter, double Distance, long At)? seen;
        lock (gate)
        {
            seen = last;
        }
        if (seen is not { } enemy)
        {
            log($"encounter tie: battle rows={rows}; no field enemy seen before it");
            return;
        }
        var table = enemy.Encounter is { } id && encounters() is { } read && id >= 0 && id < read.Count
            ? read[id].Enemies
            : null;
        var listed = table is null ? "?" : string.Join(",", table.Select(Number));
        var match = table is not null && rows.Split(',').Order(StringComparer.Ordinal)
            .SequenceEqual(table.Select(Number).Order(StringComparer.Ordinal));
        log(string.Create(CultureInfo.InvariantCulture,
            $"encounter tie: battle rows={rows}; nearest field enemy {clock() - enemy.At} ms before: encounter={(enemy.Encounter is { } e ? Number(e) : "?")} table={listed} distance={enemy.Distance:0} match={(match ? "yes" : "no")}"));
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
