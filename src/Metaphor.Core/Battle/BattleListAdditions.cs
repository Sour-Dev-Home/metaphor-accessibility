using Metaphor.Core.Menus;

namespace Metaphor.Core.Battle;

/// <summary>What the battle project adds to the battle lists the menus project speaks (#692 (b), #260): a skill row's
/// cost after its name and its Weak tag (#165), whether the Synthesis list speaks at all, and the Analyse screen's enemy line (#255). The
/// menus' module makes it and reads it; the battle module, registered later, says where each comes from
/// (<see cref="Add"/>, <see cref="AddEnemies"/>), behind its own settings. Until then a row has no cost, the Synthesis
/// list is silent and Analyse says no enemy line.</summary>
public sealed class BattleListAdditions
{
    private volatile Func<int, bool, string?>? cost;
    private volatile Func<bool>? synthesisOn;
    private volatile Func<int, string?>? enemy;
    private volatile Func<int, string?>? weak;
    private volatile Func<int, IReadOnlyList<SynthesisNeed>>? needs;
    private volatile Func<int, bool?>? outsideBattle;
    private volatile Func<int, bool?>? passive;
    private volatile Func<int, SkillCost?>? costRecord;
    private int focusedSkill = -1;

    /// <summary>The cost said after the row whose name the list fetched by <paramref name="nameSerial"/>, such as
    /// "8 MP", with its turn icons when <paramref name="turnIcons"/> (the Synthesis list); null for none.</summary>
    public string? CostOf(int nameSerial, bool turnIcons) => cost?.Invoke(nameSerial, turnIcons);

    /// <summary>What the battle skill list says after the row named by <paramref name="nameSerial"/>: its cost, then
    /// "Weak" when the screen's Weak tag shows for the current target (#165), such as "4 MP, Weak"; null for neither.
    /// </summary>
    public string? SkillRowOf(int nameSerial) => RowOf(nameSerial, turnIcons: false);

    /// <summary>What the Synthesis list says after the row named by <paramref name="nameSerial"/>: its turn icons and
    /// cost, then "Weak" as on the skill list (#1453), such as "2 turn icons, 136 HP, Weak"; null for neither.</summary>
    public string? SynthesisRowOf(int nameSerial) => RowOf(nameSerial, turnIcons: true);

    /// <summary>The name serial of the skill or Synthesis row said last, or null before any: the skill a target screen
    /// opened after it is for, as the player confirms the focused row (#1486, <see cref="SkillCosts.TargetsAll"/>).
    /// </summary>
    public int? FocusedSkill => Volatile.Read(ref focusedSkill) is var serial and >= 0 ? serial : null;

    private string? RowOf(int nameSerial, bool turnIcons)
    {
        Volatile.Write(ref focusedSkill, nameSerial);
        var parts = new[] { CostOf(nameSerial, turnIcons), weak?.Invoke(nameSerial) }.OfType<string>().ToList();
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    /// <summary>The partner needs of the Synthesis whose name a list fetched by <paramref name="nameSerial"/> (#1104);
    /// empty for another skill, or until the battle module says where they come from.</summary>
    public IReadOnlyList<SynthesisNeed> NeedsOf(int nameSerial) => needs?.Invoke(nameSerial) ?? [];

    /// <summary>Whether the skill whose name a list fetched by <paramref name="nameSerial"/> can be used outside battle
    /// (#159, <see cref="SkillCosts.UsableOutsideBattle"/>); null when unknown, or until the battle module says where it
    /// comes from.</summary>
    public bool? UsableOutsideBattle(int nameSerial) => outsideBattle?.Invoke(nameSerial);

    /// <summary>Whether the skill named by <paramref name="nameSerial"/> is a passive (#159,
    /// <see cref="SkillCosts.Passive"/>); null when unknown.</summary>
    public bool? Passive(int nameSerial) => passive?.Invoke(nameSerial);

    /// <summary>Says where whether a skill is a passive comes from (#159).</summary>
    public void AddPassive(Func<int, bool?> passiveOf)
    {
        ArgumentNullException.ThrowIfNull(passiveOf);
        passive = passiveOf;
    }

    /// <summary>The table's cost record of the skill named by <paramref name="nameSerial"/> (#159), for whether a
    /// unit has the MP for it (<see cref="SkillCost.OutOfMp"/>); null when it has none or is unknown.</summary>
    public SkillCost? CostRecordOf(int nameSerial) => costRecord?.Invoke(nameSerial);

    /// <summary>Says where a skill's cost record comes from (#159).</summary>
    public void AddCostRecords(Func<int, SkillCost?> recordOf)
    {
        ArgumentNullException.ThrowIfNull(recordOf);
        costRecord = recordOf;
    }

    /// <summary>Says where whether a skill can be used outside battle comes from (#159).</summary>
    public void AddUsableOutsideBattle(Func<int, bool?> usableOf)
    {
        ArgumentNullException.ThrowIfNull(usableOf);
        outsideBattle = usableOf;
    }

    /// <summary>Says where a Synthesis's partner needs come from (#1104).</summary>
    public void AddNeeds(Func<int, IReadOnlyList<SynthesisNeed>> needsOf)
    {
        ArgumentNullException.ThrowIfNull(needsOf);
        needs = needsOf;
    }

    /// <summary>Says where a skill row's Weak tag comes from (#165).</summary>
    public void AddWeak(Func<int, string?> weakOf)
    {
        ArgumentNullException.ThrowIfNull(weakOf);
        weak = weakOf;
    }

    /// <summary>Whether the Synthesis list speaks now.</summary>
    public bool SynthesisOn() => synthesisOn?.Invoke() == true;

    /// <summary>What the Analyse screen adds after the enemy it fetched by <paramref name="nameSerial"/> (#255): its
    /// found affinities, level and HP ("Weak to Fire. Level 67. HP 357 of 1440"); null for none.</summary>
    public string? EnemyOf(int nameSerial) => enemy?.Invoke(nameSerial);

    /// <summary>Says where the Analyse screen's enemy lines come from.</summary>
    public void AddEnemies(Func<int, string?> enemyOf)
    {
        ArgumentNullException.ThrowIfNull(enemyOf);
        enemy = enemyOf;
    }

    /// <summary>Says where the costs and the Synthesis list's setting come from.</summary>
    public void Add(Func<int, bool, string?> costOf, Func<bool> synthesis)
    {
        ArgumentNullException.ThrowIfNull(costOf);
        ArgumentNullException.ThrowIfNull(synthesis);
        cost = costOf;
        synthesisOn = synthesis;
    }
}

/// <summary>Battle screens a battle feature speaks that the menus project lists among the known screens (#258).
/// </summary>
public static class BattleScreens
{
    /// <summary>The Order menu's Party screen, the four battle members, by its owner's class on build 548ddc95
    /// (docs/findings/battle-party-swap-and-formation-static.md).</summary>
    public static Screen Party { get; } = new("Party", "BTL_OrderPartyBattleMember@ope@ui@app", OutsideMenus: true);

    /// <summary>The reserve members the Party screen swaps in (#922), by its owner's class in the maintainer's
    /// 2026-11-24 log (Debug, Steam 18330018): it opens as a battle member is picked, three rows.</summary>
    public static Screen Reserve { get; } = new("Reserve", "BTL_OrderPartyReserve@ope@ui@app", OutsideMenus: true);
}
