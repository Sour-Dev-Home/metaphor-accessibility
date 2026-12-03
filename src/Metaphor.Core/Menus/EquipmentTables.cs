using System.Buffers.Binary;
using System.Globalization;

namespace Metaphor.Core.Menus;

/// <summary>One stat the Equipment screen shows for an item (#932): which (<see cref="Attack"/>, <see cref="Hit"/>,
/// <see cref="Defence"/>, <see cref="Evasion"/>) and its value.</summary>
public sealed record EquipmentStat(int Kind, int Value)
{
    /// <summary>A weapon's ATK.</summary>
    public const int Attack = 0;

    /// <summary>A weapon's HIT.</summary>
    public const int Hit = 1;

    /// <summary>Armour's or gear's DEF.</summary>
    public const int Defence = 2;

    /// <summary>Armour's or gear's EVA.</summary>
    public const int Evasion = 3;
}

/// <summary>An equipment item's record: its item ID, its name label's hash (32 hex digits, as
/// <c>MessageLibrary.LabelHash</c> gives), its stats in the order the screen shows them, and what it adds to St, Ma,
/// En, Ag and Lk (#156), signed, empty when unread.</summary>
public sealed record EquipmentItem(int Id, string NameHash, IReadOnlyList<EquipmentStat> Stats)
{
    /// <summary>What the item adds to St, Ma, En, Ag and Lk, in that order; empty when unread.</summary>
    public IReadOnlyList<int> Bonuses { get; init; } = [];
}

/// <summary>Equipment items by item ID or by name (#923, #932).</summary>
public interface IEquipmentItems
{
    /// <summary>The item with ID <paramref name="id"/>, or null when it isn't known.</summary>
    EquipmentItem? ById(int id);

    /// <summary>The item whose name label hashes to <paramref name="labelHash"/> (any case), or null.</summary>
    EquipmentItem? ByName(string labelHash);
}

/// <summary>The weapon, armour, gear and accessory tables (#923, #932), read from the player's own <c>base.cpk</c>.
/// Each is a <c>u16</c> record count, then the records. An item ID's bits 12 to 15 pick the table (0 weapons, 1 armour,
/// 2 gear, 3 accessories) and its low 12 bits the record. A record holds its name label's MD5, and the weapon's ATK and
/// HIT or the armour's and gear's DEF and EVA as <c>u16</c>s; an accessory has neither. Build 548ddc95… (Steam build
/// 18330018), docs/findings/equipment-tables-names-and-stats.md.</summary>
public sealed class EquipmentTables : IEquipmentItems
{
    /// <summary>The tables' paths in the archive, in category order.</summary>
    public static IReadOnlyList<string> Paths { get; } =
    [
        "COMMON/battle/table/ItemWeapon.TBL",
        "COMMON/battle/table/ItemArmor.TBL",
        "COMMON/battle/table/ItemSubArmor.TBL",
        "COMMON/battle/table/ItemAccessory.TBL",
    ];

    /// <summary>The largest table read; the build's largest, the weapons', is 64,946 bytes.</summary>
    public const int MaxSize = 0x20000;

    /// <summary>A weapon record's size.</summary>
    public const int WeaponRecord = 0x90;

    /// <summary>An armour or gear record's size.</summary>
    public const int ArmourRecord = 0x58;

    /// <summary>An accessory record's size.</summary>
    public const int AccessoryRecord = 0x54;

    private const int CountSize = 2;
    private const int HashSize = 16;

    /// <summary>The number of stat bonuses a record holds, St to Lk.</summary>
    public const int BonusCount = 5;

    // Per category: record size, name hash offset, each stat the screen shows, in its order, with its u16 offset, then
    // the offset of the St to Lk bonus bytes, which 0x3bc940's getters read
    // (docs/findings/equipment-tables-names-and-stats.md).
    private static readonly (int Size, int HashAt, (int Kind, int At)[] Stats, int BonusAt)[] Layouts =
    [
        (WeaponRecord, 0x5e, [(EquipmentStat.Attack, 0x10), (EquipmentStat.Hit, 0x12)], 0x14),
        (ArmourRecord, 0x26, [(EquipmentStat.Defence, 0x0e), (EquipmentStat.Evasion, 0x10)], 0x12),
        (ArmourRecord, 0x26, [(EquipmentStat.Defence, 0x0e), (EquipmentStat.Evasion, 0x10)], 0x12),
        (AccessoryRecord, 0x22, [], 0x0e),
    ];

    private static readonly string NoHash = new('0', HashSize * 2);

    private readonly Dictionary<int, EquipmentItem> byId;
    private readonly Dictionary<string, EquipmentItem> byName;

    private EquipmentTables(Dictionary<int, EquipmentItem> byId)
    {
        this.byId = byId;
        byName = new(StringComparer.OrdinalIgnoreCase);
        foreach (var item in byId.Values)
        {
            byName.TryAdd(item.NameHash, item);
        }
    }

    /// <summary>The item with ID <paramref name="id"/>, or null for an empty record or an ID no table holds.</summary>
    public EquipmentItem? ById(int id) => byId.TryGetValue(id, out var item) ? item : null;

    /// <summary>The item whose name label hashes to <paramref name="labelHash"/> (any case), or null.</summary>
    public EquipmentItem? ByName(string labelHash)
    {
        ArgumentNullException.ThrowIfNull(labelHash);
        return byName.TryGetValue(labelHash, out var item) ? item : null;
    }

    /// <summary>What was read, for the log.</summary>
    public string Describe() => string.Create(CultureInfo.InvariantCulture, $"equipment tables: {byId.Count} items");

    /// <summary>The tables, in <see cref="Paths"/> order, or null when one isn't its count of whole records.</summary>
    public static EquipmentTables? Parse(
        ReadOnlySpan<byte> weapons, ReadOnlySpan<byte> armour, ReadOnlySpan<byte> gear, ReadOnlySpan<byte> accessories)
    {
        var items = new Dictionary<int, EquipmentItem>();
        return Add(items, 0, weapons) && Add(items, 1, armour) && Add(items, 2, gear) && Add(items, 3, accessories)
            ? new EquipmentTables(items)
            : null;
    }

    private static bool Add(Dictionary<int, EquipmentItem> items, int category, ReadOnlySpan<byte> table)
    {
        var (size, hashAt, stats, bonusAt) = Layouts[category];
        if (table.Length < CountSize || table.Length > MaxSize)
        {
            return false;
        }
        var count = BinaryPrimitives.ReadUInt16LittleEndian(table);
        if (table.Length != CountSize + (count * size) || count > 0x1000)
        {
            return false;
        }
        for (var index = 0; index < count; index++)
        {
            var record = table.Slice(CountSize + (index * size), size);
            var hash = Convert.ToHexString(record.Slice(hashAt, HashSize));
            if (hash == NoHash)
            {
                continue;
            }
            var values = new EquipmentStat[stats.Length];
            for (var at = 0; at < stats.Length; at++)
            {
                values[at] = new EquipmentStat(stats[at].Kind, BinaryPrimitives.ReadUInt16LittleEndian(record[stats[at].At..]));
            }
            var bonuses = new int[BonusCount];
            for (var stat = 0; stat < BonusCount; stat++)
            {
                bonuses[stat] = (sbyte)record[bonusAt + stat];
            }
            var id = (category << 12) | index;
            items[id] = new EquipmentItem(id, hash, values) { Bonuses = bonuses };
        }
        return true;
    }
}
