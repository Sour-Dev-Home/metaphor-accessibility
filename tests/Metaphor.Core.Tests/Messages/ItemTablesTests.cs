using System.Buffers.Binary;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Messages;

/// <summary>The item tables an <c>&lt;ITEM n&gt;</c> tag's number goes through (#83, #108): its bits 12 to 15 pick the
/// table, its low 12 bits the record, which holds its name label's hash. Made-up records in the tables' layouts
/// (docs/findings/item-tag-numbers-are-item-ids.md).</summary>
[Trait("Category", "Unit")]
public sealed class ItemTablesTests
{
    private static readonly EquipmentTables Equipment = EquipmentTables.Parse(
        Table(EquipmentTables.WeaponRecord, 0x5e, "WeaponName_BOW_15"),
        Table(EquipmentTables.ArmourRecord, 0x26, "ArmorName_Clothes_23"),
        Table(EquipmentTables.ArmourRecord, 0x26, "SubarmorName_BOOTS_21"),
        Table(EquipmentTables.AccessoryRecord, 0x22, "AccessoryName_Earring_22"))!;

    private static readonly ItemTables Tables = ItemTables.Parse(
        Equipment,
        Table(ItemTables.ConsumableRecord, 0x14, "ItemName_Consumable_01"),
        Table(ItemTables.EventRecord, 0x10, "ItemName_Valuables_01"))!;

    // A table of two records, its u16 count first; record 1 holds the name hash, record 0 is empty.
    private static byte[] Table(int size, int hashAt, string label)
    {
        var bytes = new byte[2 + (2 * size)];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, 2);
        Convert.FromHexString(MessageLibrary.LabelHash(label)).CopyTo(bytes.AsSpan(2 + size + hashAt));
        return bytes;
    }

    [Theory]
    [InlineData(0x4001, "ItemName_Consumable_01")]
    [InlineData(0x5001, "ItemName_Valuables_01")]
    [InlineData(0x0001, "WeaponName_BOW_15")]
    [InlineData(0x1001, "ArmorName_Clothes_23")]
    [InlineData(0x2001, "SubarmorName_BOOTS_21")]
    [InlineData(0x3001, "AccessoryName_Earring_22")]
    public void AnItemIdsCategoryPicksTheTableAndItsLowBitsTheRecord(int id, string label) =>
        Assert.Equal(MessageLibrary.LabelHash(label), Tables.LabelHashOf(id));

    [Theory]
    [InlineData(0x4000)]
    [InlineData(0x4002)]
    [InlineData(0x5002)]
    [InlineData(0x6001)]
    [InlineData(0xfffe)]
    [InlineData(0xffff)]
    [InlineData(-1)]
    public void AnEmptyRecordOrAnIdNoTableHoldsHasNoLabel(int id) => Assert.Null(Tables.LabelHashOf(id));

    [Fact]
    public void ATableThatIsntItsCountOfWholeRecordsIsRefused()
    {
        var consumables = Table(ItemTables.ConsumableRecord, 0x14, "ItemName_Consumable_01");

        Assert.Null(ItemTables.Parse(Equipment, consumables.AsSpan(0, consumables.Length - 1), []));
    }

    [Fact]
    public void ThePathsAreTheEquipmentTablesThenTheConsumablesAndTheEventItems() => Assert.Equal(
        [.. EquipmentTables.Paths, "COMMON/battle/table/ItemConsumable.TBL", "COMMON/battle/table/ItemEvent.TBL"],
        ItemTables.Paths);
}
