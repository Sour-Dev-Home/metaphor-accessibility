using System.Collections.Concurrent;
using System.Globalization;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>A battle list row's cost (#692 (b), #260): the row's name serial gives its label, whose MD5 finds the skill
/// in the game's skill tables (<see cref="SkillCosts"/>, docs/findings/skill-cost-from-skill-tables.md, build
/// 548ddc95…). Says "4 MP", "15 percent HP", or with the turn icons for the Synthesis list "2 turn icons, 12 MP". The
/// table's base cost is said; whether the list shows less under a passive or a halving effect is
/// <c>[NEEDS VERIFICATION]</c> by ear, as are the money cost's words and what the turn icon number counts (whole or
/// half icons). The menus' battle lists say it after the name (<see cref="BattleListAdditions"/>).</summary>
[FeatureSetting<BattleFeature>(BattleFeature.BattleSkillCosts)]
public sealed class SkillCostLines
{
    private readonly Func<int, string?> labelOf;
    private readonly Func<string, SkillCost?> costOf;
    private readonly Func<bool> on;
    private readonly ConcurrentDictionary<int, byte> logged = new();

    /// <param name="labelOf">A name serial's label, or null when unknown (<see cref="MessageSerials.FindBySerial"/>).
    /// </param>
    /// <param name="costOf">A label hash's cost (<see cref="SkillCostSource.CostOf"/>).</param>
    /// <param name="on">Whether costs are said now, read at each row.</param>
    public SkillCostLines(Func<int, string?> labelOf, Func<string, SkillCost?> costOf, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(labelOf);
        ArgumentNullException.ThrowIfNull(costOf);
        ArgumentNullException.ThrowIfNull(on);
        this.labelOf = labelOf;
        this.costOf = costOf;
        this.on = on;
    }

    /// <summary>A Debug build's log of each row's lookup, once a serial: its label, the skill id and the raw cost, for
    /// the by-ear check against the screen. None, when not set.</summary>
    public Action<string>? Log { get; init; }

    /// <summary>The cost said after the row named by <paramref name="nameSerial"/>, or null when off, unknown or free.
    /// </summary>
    public string? CostOf(int nameSerial, bool turnIcons)
    {
        if (!on() || labelOf(nameSerial) is not { } label)
        {
            return null;
        }
        var cost = costOf(MessageLibrary.LabelHash(label));
        if (Log is { } log && logged.TryAdd(nameSerial, 0))
        {
            log(cost is null
                ? string.Create(CultureInfo.InvariantCulture, $"serial={nameSerial} label={label} cost=none")
                : string.Create(CultureInfo.InvariantCulture,
                    $"serial={nameSerial} label={label} id={cost.Id} type={cost.Type} percent={cost.Percent} value={cost.Value} icons={cost.TurnIcons}"));
        }
        return cost is null ? null : Says(cost, turnIcons, InBattle() ? ActingMaxHp?.Invoke() : null);
    }

    /// <summary>Whether a battle is on, so a percent HP cost takes <see cref="ActingMaxHp"/> only there (#1486): the
    /// camp's skill list never takes the last battle's member. Off when unset.</summary>
    public Func<bool> InBattle { get; init; } = () => false;

    /// <summary>The acting party member's max HP, or null when not known (a hit has to show it first); used in battle
    /// only (<see cref="InBattle"/>). The Synthesis list (#924) and the skill list (#1486: "Crushing Fist, 20 percent
    /// HP" by ear on 2026-12-04) use it to say a percent HP cost as the HP the screen shows.</summary>
    public Func<int?>? ActingMaxHp { get; init; }

    /// <summary>The HP a Synthesis's percent cost takes: the acting member's max HP times the percent, rounded down
    /// (#924: Basilio, max HP 546, 25 percent, the screen showed 136; by-ear 2026-12-03, build 548ddc95…, Steam
    /// 18330018, issue comment). One sample: that 136.5 rounds down (floor, not round-half-even) and that the acting
    /// member's max HP is the base are <c>[NEEDS VERIFICATION]</c> with a second sample.</summary>
    public static int HpOfPercent(int maxHp, int percent) => (int)((long)maxHp * percent / 100);

    /// <summary>How many times its table's turn icons a Synthesis skill's row shows (#924): the by-ear session of
    /// 2026-11-24 (build 2fdf9f63, Steam 18330018) heard table <c>icons=1</c> where the screen showed 2 (#924's report
    /// log line 4556715 and the maintainer's account; no raw source saved, so <c>[NEEDS VERIFICATION]</c>). One sample
    /// can't tell "times two" from "one more per partner", so the factor is <c>[NEEDS VERIFICATION]</c> on a Synthesis
    /// whose table value isn't 1.</summary>
    public const int SynthesisTurnFactor = 2;

    /// <summary>What a cost says, or null for none: the HP or MP cost, a percent before a flat amount, after the turn
    /// icons the Synthesis screen shows when <paramref name="turnIcons"/>.</summary>
    public static string? Says(SkillCost cost, bool turnIcons, int? maxHp = null)
    {
        ArgumentNullException.ThrowIfNull(cost);
        List<string> said = [];
        if (turnIcons && cost.TurnIcons > 0)
        {
            said.Add(string.Create(CultureInfo.InvariantCulture,
                $"{cost.TurnIcons * SynthesisTurnFactor} turn icons"));
        }
        if (cost.Costs)
        {
            var what = cost.Type switch
            {
                SkillCost.Hp => "HP",
                SkillCost.Mp => "MP",
                _ => "money",
            };
            // With the acting member's max HP known, an HP percent is said as the HP the screen shows (#924).
            said.Add(cost.Type == SkillCost.Hp && cost.Percent > 0 && maxHp is > 0
                ? string.Create(CultureInfo.InvariantCulture, $"{HpOfPercent(maxHp.Value, cost.Percent)} HP")
                : cost.Percent > 0
                ? string.Create(CultureInfo.InvariantCulture, $"{cost.Percent} percent {what}")
                : string.Create(CultureInfo.InvariantCulture, $"{cost.Value} {what}"));
        }
        return said.Count > 0 ? string.Join(", ", said) : null;
    }
}

/// <summary>Starts reading the enemy tables (#164, #166) on the first input read it gets, as
/// <see cref="SkillCostLoad"/> does; every read reaches the game unchanged.</summary>
[FeatureSetting<BattleFeature>(
    BattleFeature.BattleAffinities, BattleFeature.BattleEnemyLooks, BattleFeature.BattleSkillWeak)]
public sealed class EnemyTableLoad(EnemyTableSource source) : IInputControls
{
    private int started;

    public int Pad(int pad, int buttons, bool made)
    {
        Start();
        return buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Start();
        return keys;
    }

    private void Start()
    {
        if (Volatile.Read(ref started) == 0 && Interlocked.Exchange(ref started, 1) == 0)
        {
            _ = source.Start();
        }
    }
}

/// <summary>Starts reading the skill tables (#692 (b), #954) on the first input read it gets, which only a game the hooks
/// went into sends; every read reaches the game unchanged.</summary>
[FeatureSetting<BattleFeature>(
    BattleFeature.BattleSkillCosts, BattleFeature.BattleMoveNames, BattleFeature.BattleSkillWeak)]
public sealed class SkillCostLoad(SkillCostSource source) : IInputControls
{
    private int started;

    public int Pad(int pad, int buttons, bool made)
    {
        Start();
        return buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Start();
        return keys;
    }

    private void Start()
    {
        if (Volatile.Read(ref started) == 0 && Interlocked.Exchange(ref started, 1) == 0)
        {
            _ = source.Start();
        }
    }
}
