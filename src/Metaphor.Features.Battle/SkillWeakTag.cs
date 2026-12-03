using Metaphor.Core.Battle;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>"Weak" after a battle skill row (#165) when the skill's element is a weakness of the current target that the
/// player has found. The target is the last enemy name the battle fetched for it (#253, <see cref="TargetNames"/>'s
/// signal: flags <see cref="TargetNames.NameFlags"/>); its enemy table row is the one row of that name among the battle's
/// enemies (<see cref="EnemyAffinities.TableIdOf"/>), or the name's only row. The skill's element is its <c>Skill.TBL</c>
/// element byte (<see cref="EnemyTables.ElementOf"/>), the weakness the enemy affinity table's flag, and found means
/// <see cref="EnemyAffinities.Shown"/>: the game's own record (#255), unless the player turned found-only off. Safe to
/// call from several threads.</summary>
/// <remarks>Built on build 548ddc95… (Steam 18330018). That the screen's Weak tag shows exactly when a found weakness
/// meets the skill's element, that it follows the target the last name fetch named while the skill list is open, and
/// that a multi-target skill shows it the same way, are <c>[NEEDS VERIFICATION]</c> by ear, so this is a testing
/// setting. The target fetch's own caveats are <see cref="TargetNames"/>'s
/// (docs/findings/battle-target-name-fetch-logged.md).</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleSkillWeak)]
public sealed class SkillWeakTag : ISerialResolveObserver
{
    /// <summary>What a row adds when the tag shows.</summary>
    public const string Weak = "Weak";

    private readonly Func<int, string?> enemyLabel;
    private readonly Func<bool> inBattle;
    private readonly Func<long> battle;
    private readonly Func<EnemyTables?> tables;
    private readonly EnemyAffinities affinities;
    private readonly Func<int, int?> skillOf;
    private readonly Lock gate = new();
    private (int Serial, long Battle)? target;

    /// <param name="enemyLabel">An enemy name serial's label, or null for a serial that isn't one.</param>
    /// <param name="inBattle">Whether a battle is on screen.</param>
    /// <param name="battle">The hit lines' battle number, so a new battle forgets the target.</param>
    /// <param name="tables">The enemy tables once loaded.</param>
    /// <param name="affinities">Tells the battle's enemies apart and gives what was found.</param>
    /// <param name="skillOf">A skill row's name serial's <c>Skill.TBL</c> id, or null when unknown.</param>
    public SkillWeakTag(
        Func<int, string?> enemyLabel, Func<bool> inBattle, Func<long> battle, Func<EnemyTables?> tables,
        EnemyAffinities affinities, Func<int, int?> skillOf)
    {
        ArgumentNullException.ThrowIfNull(enemyLabel);
        ArgumentNullException.ThrowIfNull(inBattle);
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(affinities);
        ArgumentNullException.ThrowIfNull(skillOf);
        this.enemyLabel = enemyLabel;
        this.inBattle = inBattle;
        this.battle = battle;
        this.tables = tables;
        this.affinities = affinities;
        this.skillOf = skillOf;
    }

    /// <summary>Whether the tag is said (<see cref="BattleFeature.BattleSkillWeak"/>); off when unset.</summary>
    public Func<bool> On { get; init; } = () => false;

    /// <summary>Wants fetches only while on.</summary>
    public bool Listening => On();

    /// <summary>Keeps the enemy a target name fetch in a battle names.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (resolve.Flags != TargetNames.NameFlags || !On() || enemyLabel(resolve.Serial) is null || !inBattle())
        {
            return;
        }
        lock (gate)
        {
            target = (resolve.Serial, battle());
        }
    }

    /// <summary><see cref="Weak"/> when the skill row named by <paramref name="rowSerial"/> hits a found weakness of
    /// the current target among <paramref name="enemies"/>; null when off, not, or unknown.</summary>
    public string? WeakOf(int rowSerial, IReadOnlyList<ListedEnemy> enemies)
    {
        ArgumentNullException.ThrowIfNull(enemies);
        (int Serial, long Battle)? now;
        lock (gate)
        {
            now = target;
        }
        if (!On() || now is not { } aim || aim.Battle != battle() || tables() is not { } read ||
            skillOf(rowSerial) is not { } skill || read.ElementOf(skill) is not { } element ||
            enemyLabel(aim.Serial) is not { } label)
        {
            return null;
        }
        var ids = read.IdsOf(MessageLibrary.LabelHash(label));
        var rows = enemies.Select(affinities.TableIdOf).OfType<int>().Where(ids.Contains).Distinct().ToList();
        // Two rows under one name can't be told apart by the name alone, so neither is said.
        int? id = rows switch
        {
            [var one] => one,
            [] when ids is [var only] => only,
            _ => null,
        };
        if (id is not { } known || read.Row(known) is not { } row)
        {
            return null;
        }
        var bit = 1 << (int)element;
        return (row.Affinity(element).Flags & AffinityFlags.Weak) != 0 && (affinities.Shown(known) & bit) != 0
            ? Weak
            : null;
    }
}
