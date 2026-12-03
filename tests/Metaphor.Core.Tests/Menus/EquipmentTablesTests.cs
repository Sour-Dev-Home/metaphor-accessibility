using System.Buffers.Binary;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The equipment tables (#923, #932): an item ID's category picks the table and its low 12 bits the record,
/// whose name label hash finds the name and whose stats are the ones the Equipment screen shows. Made-up records in
/// the four tables' layouts (docs/findings/equipment-tables-names-and-stats.md).</summary>
[Trait("Category", "Unit")]
public sealed class EquipmentTablesTests
{
    private static readonly EquipmentTables Tables = EquipmentTables.Parse(
        Table(EquipmentTables.WeaponRecord, 0x5e, "WeaponName_BOW_15", (0x10, 299), (0x12, 99), (0x14, 4),
            (0x16, 0xfe)),
        Table(EquipmentTables.ArmourRecord, 0x26, "ArmorName_Clothes_23", (0x0e, 270), (0x10, 6), (0x12, 5)),
        Table(EquipmentTables.ArmourRecord, 0x26, "SubarmorName_BOOTS_21", (0x0e, 125), (0x10, 7)),
        Table(EquipmentTables.AccessoryRecord, 0x22, "AccessoryName_Earring_22", (0x0e, 3)))!;

    // A table of two records, its u16 count first; record 1 holds the name hash and the u16 values, record 0 is empty.
    private static byte[] Table(int size, int hashAt, string label, params (int At, int Value)[] values)
    {
        var bytes = new byte[2 + (2 * size)];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, 2);
        var record = bytes.AsSpan(2 + size, size);
        Convert.FromHexString(MessageLibrary.LabelHash(label)).CopyTo(record[hashAt..]);
        foreach (var (at, value) in values)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(record[at..], (ushort)value);
        }
        return bytes;
    }

    [Theory]
    [InlineData(0x0001, "WeaponName_BOW_15")]
    [InlineData(0x1001, "ArmorName_Clothes_23")]
    [InlineData(0x2001, "SubarmorName_BOOTS_21")]
    [InlineData(0x3001, "AccessoryName_Earring_22")]
    public void AnItemIdsCategoryPicksTheTableAndItsLowBitsTheRecord(int id, string label) =>
        Assert.Equal(MessageLibrary.LabelHash(label), Tables.ById(id)?.NameHash);

    [Fact]
    public void AWeaponSaysAttackThenHit() => Assert.Equal(
        [new EquipmentStat(EquipmentStat.Attack, 299), new EquipmentStat(EquipmentStat.Hit, 99)], Tables.ById(0x0001)!.Stats);

    [Theory]
    [InlineData(0x1001, 270, 6)]
    [InlineData(0x2001, 125, 7)]
    public void ArmourAndGearSayDefenceThenEvasion(int id, int defence, int evasion) => Assert.Equal(
        [new EquipmentStat(EquipmentStat.Defence, defence), new EquipmentStat(EquipmentStat.Evasion, evasion)],
        Tables.ById(id)!.Stats);

    [Fact]
    public void AnAccessoryHasNoStatColumn() => Assert.Empty(Tables.ById(0x3001)!.Stats);

    // St to Lk bonuses, signed bytes: weapons from +0x14, armour and gear from +0x12, accessories from +0xe.
    [Theory]
    [InlineData(0x0001, new[] { 4, 0, -2, 0, 0 })]
    [InlineData(0x1001, new[] { 5, 0, 0, 0, 0 })]
    [InlineData(0x2001, new[] { 0, 0, 0, 0, 0 })]
    [InlineData(0x3001, new[] { 3, 0, 0, 0, 0 })]
    public void EachItemReadsItsStatBonusesAtItsCategorysOffset(int id, int[] bonuses) =>
        Assert.Equal(bonuses, Tables.ById(id)!.Bonuses);

    [Theory]
    [InlineData(0x0000)]
    [InlineData(0x0002)]
    [InlineData(0x4003)]
    [InlineData(-1)]
    [InlineData(0xffff)]
    public void AnEmptyRecordAnIdPastTheTableOrAnotherCategoryHasNone(int id) => Assert.Null(Tables.ById(id));

    [Fact]
    public void AWornItemsNameFindsItsRecord() =>
        Assert.Equal(0x1001, Tables.ByName(MessageLibrary.LabelHash("ArmorName_Clothes_23").ToLowerInvariant())?.Id);

    [Fact]
    public void ATableThatIsntWholeRecordsReadsNothing()
    {
        var weapons = Table(EquipmentTables.WeaponRecord, 0x5e, "WeaponName_BOW_15");
        Assert.Null(EquipmentTables.Parse(weapons.AsSpan(0, weapons.Length - 1), weapons, weapons, weapons));
    }

    [Fact]
    public void ATableWhoseCountDisagreesWithItsLengthReadsNothing()
    {
        var weapons = Table(EquipmentTables.WeaponRecord, 0x5e, "WeaponName_BOW_15");
        BinaryPrimitives.WriteUInt16LittleEndian(weapons, 3);
        var armour = Table(EquipmentTables.ArmourRecord, 0x26, "ArmorName_Clothes_23");
        var accessories = Table(EquipmentTables.AccessoryRecord, 0x22, "AccessoryName_Earring_22");
        Assert.Null(EquipmentTables.Parse(weapons, armour, armour, accessories));
    }

    [Fact]
    public async Task TheSourceReadsTheFourTablesFromTheArchiveOnce()
    {
        List<string> lines = [];
        var weapons = Table(EquipmentTables.WeaponRecord, 0x5e, "WeaponName_BOW_15", (0x10, 299));
        var armour = Table(EquipmentTables.ArmourRecord, 0x26, "ArmorName_Clothes_23");
        var accessories = Table(EquipmentTables.AccessoryRecord, 0x22, "AccessoryName_Earring_22");
        var source = new EquipmentTableSource(
            () => CpkArchiveTests.Archive(
                ("COMMON/battle/table", "ItemWeapon.TBL", weapons, weapons.Length),
                ("COMMON/battle/table", "ItemArmor.TBL", armour, armour.Length),
                ("COMMON/battle/table", "ItemSubArmor.TBL", armour, armour.Length),
                ("COMMON/battle/table", "ItemAccessory.TBL", accessories, accessories.Length)),
            lines.Add);

        Assert.Null(source.Tables);
        await source.Start();

        Assert.Equal(299, source.Tables?.ById(0x0001)?.Stats[0].Value);
        Assert.StartsWith("equipment tables: 4 items", Assert.Single(lines), StringComparison.Ordinal);
        Assert.True(source.Start().IsCompleted);
    }

    [Fact]
    public async Task TheSourceSaysWhenATableIsMissing()
    {
        List<string> lines = [];
        var weapons = Table(EquipmentTables.WeaponRecord, 0x5e, "WeaponName_BOW_15");
        var source = new EquipmentTableSource(
            () => CpkArchiveTests.Archive(("COMMON/battle/table", "ItemWeapon.TBL", weapons, weapons.Length)), lines.Add);

        await source.Start();

        Assert.Null(source.Tables);
        Assert.Equal(
            "equipment tables: ItemWeapon.TBL Read, ItemArmor.TBL NotFound, ItemSubArmor.TBL NotFound, ItemAccessory.TBL NotFound",
            Assert.Single(lines));
    }

    [Theory]
    [InlineData(0, 1, 0x2468)]
    [InlineData(5, 18, 0x247c)]
    [InlineData(1535, 1536, 0x3c64)]
    public void AnItemListRowInsideTheCountIsReadFourBytesPerRow(int row, int count, int offset) =>
        Assert.Equal(offset, EquipMenuItems.IdOffset(row, count));

    [Theory]
    [InlineData(1, 1)]
    [InlineData(-1, 1)]
    [InlineData(0, 0)]
    [InlineData(0, EquipMenuItems.MaxRows + 1)]
    public void AnItemListRowPastTheCountOrAnUnlikelyCountReadsNothing(int row, int count) =>
        Assert.Null(EquipMenuItems.IdOffset(row, count));

    [Fact]
    public void ADebugBuildLogsTheItemListsCountAndFirstRows() =>
        Assert.Contains(new OwnerStateSpan(0x2458, 0x120), CursorScreens.Of(EquipMenuItems.ScreenClass, null).OwnerStates);

    // #217: the sort keys' count, keys and the shown key's position, so a session maps each key to its on-screen label.
    [Fact]
    public void ADebugBuildLogsTheItemListsSortFields() =>
        Assert.Contains(new OwnerStateSpan(0x3f0, 0x34), CursorScreens.Of(EquipMenuItems.ScreenClass, null).OwnerStates);
}
