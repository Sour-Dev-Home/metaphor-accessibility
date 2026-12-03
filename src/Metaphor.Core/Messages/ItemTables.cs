using System.Buffers.Binary;
using System.Globalization;
using Metaphor.Core.Menus;

namespace Metaphor.Core.Messages;

/// <summary>Each item ID's name label hash, which an <c>&lt;ITEM n&gt;</c> tag's number is (#83, #108). An ID's bits 12
/// to 15 pick a table and its low 12 bits the record: categories 0 to 3 are the <see cref="EquipmentTables"/>, 4
/// <c>ItemConsumable.TBL</c> (records of <see cref="ConsumableRecord"/> bytes, the hash at <c>+0x14</c>) and 5
/// <c>ItemEvent.TBL</c> (<see cref="EventRecord"/> bytes, the hash at <c>+0x10</c>), each a <c>u16</c> count then the
/// records. Build 548ddc95… (Steam build 18330018), docs/findings/item-tag-numbers-are-item-ids.md.</summary>
public sealed class ItemTables
{
    /// <summary>The consumables' table in the archive.</summary>
    public const string ConsumablePath = "COMMON/battle/table/ItemConsumable.TBL";

    /// <summary>The event items' table (valuables, scenario items, follower gifts) in the archive.</summary>
    public const string EventPath = "COMMON/battle/table/ItemEvent.TBL";

    /// <summary>The tables read, in order: the equipment tables', then the consumables' and the event items'.</summary>
    public static IReadOnlyList<string> Paths { get; } = [.. EquipmentTables.Paths, ConsumablePath, EventPath];

    /// <summary>A consumable record's size.</summary>
    public const int ConsumableRecord = 0x34;

    /// <summary>An event item record's size.</summary>
    public const int EventRecord = 0x40;

    private const int ConsumableCategory = 4;
    private const int EventCategory = 5;
    private const int CountSize = 2;
    private const int HashSize = 16;
    private static readonly string NoHash = new('0', HashSize * 2);

    private readonly EquipmentTables equipment;
    private readonly Dictionary<int, string> hashes;

    private ItemTables(EquipmentTables equipment, Dictionary<int, string> hashes)
    {
        this.equipment = equipment;
        this.hashes = hashes;
    }

    /// <summary>The name label hash (as <see cref="MessageLibrary.LabelHash"/> gives) of item <paramref name="id"/>, or
    /// null for an empty record or an ID no table holds.</summary>
    public string? LabelHashOf(int id) =>
        hashes.TryGetValue(id, out var hash) ? hash : equipment.ById(id)?.NameHash;

    /// <summary>What was read, for the log.</summary>
    public string Describe() =>
        string.Create(CultureInfo.InvariantCulture, $"item tables: {hashes.Count} items and {equipment.Describe()}");

    /// <summary>The tables, or null when the consumables' or the event items' isn't its count of whole records.</summary>
    public static ItemTables? Parse(EquipmentTables equipment, ReadOnlySpan<byte> consumables, ReadOnlySpan<byte> events)
    {
        ArgumentNullException.ThrowIfNull(equipment);
        var hashes = new Dictionary<int, string>();
        return Add(hashes, ConsumableCategory, ConsumableRecord, 0x14, consumables)
            && Add(hashes, EventCategory, EventRecord, 0x10, events)
            ? new ItemTables(equipment, hashes)
            : null;
    }

    private static bool Add(Dictionary<int, string> hashes, int category, int size, int hashAt, ReadOnlySpan<byte> table)
    {
        if (table.Length < CountSize || table.Length > EquipmentTables.MaxSize)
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
            var hash = Convert.ToHexString(table.Slice(CountSize + (index * size) + hashAt, HashSize));
            if (hash != NoHash)
            {
                hashes[(category << 12) | index] = hash;
            }
        }
        return true;
    }
}
