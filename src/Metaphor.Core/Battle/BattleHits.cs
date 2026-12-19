using System.Globalization;

namespace Metaphor.Core.Battle;

/// <summary>Which side a battle unit is on (#247): a party member, an enemy, or unknown when the read failed.</summary>
public enum BattleSide
{
    Unknown,
    Ally,
    Enemy,
}

/// <summary>One target's share of a resolved battle action (#247), as the battle GUI turns it into a damage popup: the
/// hit unit (an identity, never read as text), the HP change and the HP the target has left, and the popup's kind. Read
/// from <c>BattleHitResult</c> on build 548ddc95… (docs/findings/battle-hit-result-hp-left-static.md). Numbers only.
/// </summary>
/// <param name="Target">The hit unit's record address, to tell one target from another.</param>
/// <param name="HpChange">The HP change: negative is damage (heard by the maintainer on 2026-11-21, #631).</param>
/// <param name="HpLeft">The HP the target has left, which the game clamps to 0..max HP.</param>
/// <param name="Kind">The popup's kind (<c>result+0x304</c>): <see cref="MissKind"/> and <see cref="NullKind"/> as
/// logged, <see cref="UnseenKind"/> unknown, <see cref="ResistKind"/> with a number; a weakness is a
/// <paramref name="Style"/>.</param>
/// <param name="Side">Whether the target is a party member, by its record's place among the party's units.</param>
/// <param name="Slot">The party slot of a party member, from 0, or null.</param>
/// <param name="HpMax">The target's max HP, as the request's clamp holds it, or null when unreadable.</param>
/// <param name="Unit">A party member's unit number, the one its slot holds, or null.</param>
/// <param name="Style">The popup's style, the sub-kind at <c>result+0x306</c>: <see cref="PlainStyle"/>,
/// <see cref="CriticalStyle"/> or <see cref="WeakStyle"/>; 0 when not read.</param>
public sealed record BattleHit(
    long Target, int HpChange, int HpLeft, int Kind, BattleSide Side = BattleSide.Unknown, int? Slot = null,
    int? HpMax = null, int? Unit = null, int Style = 0)
{
    /// <summary>The style of an ordinary hit: every hit of 2026-12-01's Debug session (build 548ddc95…, Steam
    /// 18330018) that neither turned a turn icon half nor was heard as a critical (#695,
    /// docs/findings/battle-hit-style-critical-weak-logged.md).</summary>
    public const int PlainStyle = 1;

    /// <summary>The conditions the hit gives its target, the row's <c>+0x8</c> mask; 0 when none or not read. Static
    /// only (docs/findings/battle-hit-row-inflicted-and-removed-conditions-static.md, build 548ddc95…): which bit a
    /// poisoning hit sets is <c>[NEEDS VERIFICATION]</c> by ear.</summary>
    public int Inflicted { get; init; }

    /// <summary>The conditions the hit takes off its target, the row's <c>+0xC</c> mask (the same finding: bits
    /// <c>0x8000</c>, <c>0x20000</c> and <c>0x40000</c> on a target hit for damage); 0 when none or not read.</summary>
    public int Removed { get; init; }

    /// <summary>The style of the one critical hit the maintainer heard in that session (1022335 ms, Power Thrust,
    /// #695); one sample, <c>[NEEDS VERIFICATION]</c> on more.</summary>
    public const int CriticalStyle = 2;

    /// <summary>The style of each hit in that session after which a full turn icon turned half (three hits, 301337,
    /// 528518 and 546225 ms), the press-turn mark of a weakness; only the first was checked as a weakness, by its
    /// Analyse line, so the rest are <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int WeakStyle = 4;

    /// <summary>The kinds the game sends a popup with a number for (docs/findings/battle-hit-result-hp-left-static.md):
    /// 1, <c>0x400</c> and <c>0x1000</c>. The others (4, <c>0x100</c>, <c>0x200</c>) send one without a number.
    /// </summary>
    public bool HasNumber => Kind is 1 or 0x400 or ResistKind;

    /// <summary>The kind of a resisted hit (#1763): in 2026-12-08's run2 (build 548ddc95…) each of the protagonist's
    /// five hits of this kind came right after the game's affinity read of 50 for that unit and the attack's element,
    /// and each of the plain ones after a read of 100; they took about half (3 to 4 against 7 or 8, 8 against 14,
    /// docs/findings/battle-hit-kind-resist-logged.md). On an enemy, <c>[NEEDS VERIFICATION]</c>: four logged with no
    /// affinity read beside them.</summary>
    public const int ResistKind = 0x1000;

    /// <summary>The kind of a miss: one of four party members hit by an area attack got it, with no HP change, while
    /// the rest took damage (docs/findings/battle-hit-kind-miss-null-logged.md); inferred from three samples,
    /// <c>[NEEDS VERIFICATION]</c> by ear.</summary>
    public const int MissKind = 4;

    /// <summary>The kind of a nulled hit: the one sample came on an enemy whose table row nulls the skill's element
    /// (docs/findings/battle-hit-kind-miss-null-logged.md); more samples <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int NullKind = 0x100;

    /// <summary>The third kind with no number, never seen in a log: which result it is is
    /// <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int UnseenKind = 0x200;
}

/// <summary>Told of each target a battle action hit.</summary>
public interface IBattleHitObserver
{
    void Observe(BattleHit hit);
}

/// <summary>An observer that ignores every hit: what the battle hit hook reports to when nothing speaks them.</summary>
public sealed class NoBattleHits : IBattleHitObserver
{
    public void Observe(BattleHit hit)
    {
    }
}

/// <summary>A party member as the game data holds it now (#247): its slot from 0, its unit number, its HP, its max
/// HP when a hit has shown it, else null, its MP when read (#692), and its unit's flags word at <c>+0x0</c> when read
/// (#259), whose bit 22 (<see cref="BackRowBit"/>) is the Formation row, its level when read (#1101), and its five
/// stats St, Ma, En, Ag and Lk when read (#156, <see cref="StatsOffset"/>), and for the Status page its condition bits
/// (<see cref="ConditionsOffset"/>), character EXP (<see cref="UnitExp.CharacterOffset"/>) and equipped item IDs
/// (<see cref="EquipmentOffset"/>) when read, and its buff stages and turns (<see cref="UnitBuffs"/>, #1734) when
/// read.</summary>
public sealed record PartyMember(int Slot, int Unit, int Hp, int? HpMax, int? Mp = null, int? Flags = null,
    int? Level = null, IReadOnlyList<int>? Stats = null, int? Conditions = null, int? Exp = null,
    IReadOnlyList<int>? Equipment = null, UnitBuffs? Buffs = null)
{
    /// <summary>The five base stat bytes' offset in the unit, St to Lk: <c>UnitStat</c> (<c>0x3e6630</c>) returns stat
    /// <c>i</c> as the byte at unit <c>+0x2a + i</c>, clamped 1 to 99, on build 548ddc95…
    /// (docs/findings/level-up-point-distribution-choice-static.md). The Status page adds equipment to them
    /// (<see cref="Menus.StatusStats"/>).</summary>
    public const int StatsOffset = 0x2a;

    /// <summary>The condition bits' offset in the unit, an <c>int</c> (docs/findings/menu-values-party-unit-static.md);
    /// each bit one of <see cref="ConditionNames.Steam18330018"/>.</summary>
    public const int ConditionsOffset = 0x1c;

    /// <summary>The equipped item IDs' offset in the unit: the four <c>int</c>s whose stat bonuses
    /// <c>0x3e67d0</c> adds, on build 548ddc95… (docs/findings/status-page-stats-with-equipment-static.md).</summary>
    public const int EquipmentOffset = 0x1628;

    /// <summary>The number of item IDs at <see cref="EquipmentOffset"/> that add to the stats.</summary>
    public const int EquipmentSlots = 4;

    /// <summary>The number of stats at <see cref="StatsOffset"/>.</summary>
    public const int StatCount = 5;

    /// <summary>The five stats in <paramref name="bytes"/>, or null when fewer were read or one is outside 1 to 99,
    /// the range <c>UnitStat</c> clamps to, so a misread says none.</summary>
    public static IReadOnlyList<int>? StatsOf(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < StatCount)
        {
            return null;
        }
        var stats = new int[StatCount];
        for (var i = 0; i < StatCount; i++)
        {
            if (bytes[i] is < 1 or > 99)
            {
                return null;
            }
            stats[i] = bytes[i];
        }
        return stats;
    }

    private const string NameLabel = "CharaName_PC";

    /// <summary>The unit a member's name label names (#1101, #1102): the <c>nn</c> of <c>CharaName_PCnn_&lt;name&gt;</c>,
    /// as the 2026-11-30 session's party slots matched them on build 548ddc95…
    /// (docs/raw-sources/camp-party-reserve-rows-message-log-2026-11-30.md); null for any other label.</summary>
    public static int? UnitOfName(string? label)
    {
        if (label is null || !label.StartsWith(NameLabel, StringComparison.Ordinal))
        {
            return null;
        }
        var end = label.IndexOf('_', NameLabel.Length);
        return int.TryParse(label.AsSpan(NameLabel.Length, (end < 0 ? label.Length : end) - NameLabel.Length),
            NumberStyles.None, CultureInfo.InvariantCulture, out var unit) ? unit : null;
    }

    /// <summary>The level's offset in the unit: a <c>short</c>, which <c>0x3e62d0</c> returns on build 548ddc95…
    /// (docs/findings/level-up-point-distribution-choice-static.md); the 2026-12-01c session saw unit 1's go from 1 to
    /// 60 on loading a save (docs/findings/party-unit-level-and-max-hp-logged.md).</summary>
    public const int LevelOffset = 0x20;

    /// <summary>The level in the <c>int</c> read at <see cref="LevelOffset"/>: its low <c>short</c>, or null outside
    /// 1 to 99.</summary>
    public static int? LevelOf(int word) => (short)word is var level and >= 1 and <= 99 ? level : null;

    /// <summary>The Formation bit of <see cref="Flags"/>: <c>0x400000</c>, which <c>FormationSet</c> (<c>0xf03f20</c>)
    /// writes and <c>FormationGet</c> (<c>0xf32ed0</c>) reads on build 548ddc95…
    /// (docs/findings/battle-party-swap-and-formation-static.md). Which value is the back row is
    /// <c>[NEEDS VERIFICATION]</c> by ear.</summary>
    public const int BackRowBit = 0x400000;

    /// <summary>The Formation bit, or null when the flags weren't read.</summary>
    public bool? RowBit => Flags is { } flags ? (flags & BackRowBit) != 0 : null;

    /// <summary>What the Party screens say of the member (#922, #1101): "527 max HP" ("527 HP" before a hit showed the
    /// max), "544 MP" when read, and its row when its flags were read (<see cref="RowSays"/>); first "level 59" when
    /// <paramref name="level"/> asks for it, null when unread.</summary>
    public IReadOnlyList<string?> Says(bool level = false) => level ? [LevelSays(), .. Details()] : Details();

    private string? LevelSays() =>
        Level is { } known ? string.Create(CultureInfo.InvariantCulture, $"level {known}") : null;

    private IReadOnlyList<string?> Details() =>
    [
        $"{HpWording.Of(Hp, HpMax)} HP",
        Mp is { } points ? string.Create(CultureInfo.InvariantCulture, $"{points} MP") : null,
        RowSays(RowBit),
    ];

    /// <summary>The row a Formation bit names: set is the back row, clear the front row, as the Order > Party screen
    /// and the camp party list draw it on build 548ddc95… (docs/findings/battle-formation-row-draw-static.md). Null when
    /// the flags weren't read.</summary>
    public static string? RowSays(bool? rowBit) => rowBit switch
    {
        true => "back row",
        false => "front row",
        null => null,
    };
}

/// <summary>Reads the party's members and HP from the game data; empty when it can't.</summary>
public interface IBattleParty
{
    IReadOnlyList<PartyMember> Members();

    /// <summary>Unit <paramref name="unit"/>'s member, in a party slot or a reserve (#1101); null when unreadable. A
    /// reserve's <see cref="PartyMember.Slot"/> is -1. By default only the slots' members.</summary>
    PartyMember? Member(int unit) => Members().FirstOrDefault(member => member.Unit == unit);

    /// <summary>The party slot and unit number whose unit record is at <paramref name="record"/>, or null for none
    /// (#252). By default none.</summary>
    (int Slot, int Unit)? Find(long record) => null;

    /// <summary>The party's Auto Battle tactic, 0 to 5 (<see cref="AutoBattleTactic"/>, #257), or null when unreadable.
    /// By default none.</summary>
    int? Tactic() => null;
}
