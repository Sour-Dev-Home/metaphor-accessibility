using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Item screen's gear stats on the details key (#932): an equipment row's details say its Attack and Hit,
/// or Defence and Evasion, before its description, as the Equipment item list's do. The row's name label's hash finds
/// its record in the equipment tables (docs/findings/equipment-tables-names-and-stats.md). Hook events in, details out;
/// made-up file text, serials and stats.</summary>
[Trait("Category", "Unit")]
public sealed class ItemStatsTests
{
    private const string ListClass = "ItemMenuChoice@ope@ui@app";
    private const int Settle = 0x1;
    private const int ItemFirst = 300;
    private const int ItemDescriptionFirst = 400;
    private const int Sword = 2500;
    private const int Mail = 2501;
    private const int DescriptionOffset = 1206;

    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors = new();
    private readonly ItemFocus items;
    private bool statsOn = true;

    public ItemStatsTests()
    {
        var serials = new MessageSerials([
            new SerialRange("message/system/System_Message.msg", 1470, 50),
            new SerialRange(MessageSerials.EquipmentNames, Sword, 2),
            new SerialRange(MessageSerials.EquipmentDescriptions, Sword + DescriptionOffset, 2),
            new SerialRange(MessageSerials.ItemNames, ItemFirst, 1),
            new SerialRange(MessageSerials.ItemDescriptions, ItemDescriptionFirst, 1),
        ]);
        messages.ObserveFiles(serials);
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 21, string.Join("\n\n",
            Enumerable.Range(0, 50).Select(at => Entry($"System_General_{at:00}", $"Text {at}")))));
        messages.Compiled(new MessageFileCompiled("EN/message/system/Equip_Message_1.msg", 12,
            string.Join("\n\n", Entry("WeaponName_SSWORD_01", "Sword"), Entry("ArmorName_Heavy_01", "Mail"))));
        messages.Compiled(new MessageFileCompiled("EN/message/system/Equip_Message_2.msg", 13,
            string.Join("\n\n", Entry("WeaponText_SSWORD_01", "A plain blade"), Entry("ArmorText_Heavy_01", "Heavy armour"))));
        messages.Compiled(new MessageFileCompiled("EN/message/system/Item_Message_1.msg", 21, Entry("ItemName_000", "Tonic")));
        messages.Compiled(new MessageFileCompiled("EN/message/system/Item_Message_2.msg", 22,
            Entry("ItemText_000", "Heals a little")));
        var tables = new FakeItems(
            new EquipmentItem(0x0001, MessageLibrary.LabelHash("WeaponName_SSWORD_01"),
                [new EquipmentStat(EquipmentStat.Attack, 120), new EquipmentStat(EquipmentStat.Hit, 95)]),
            new EquipmentItem(0x1001, MessageLibrary.LabelHash("ArmorName_Heavy_01"),
                [new EquipmentStat(EquipmentStat.Defence, 40), new EquipmentStat(EquipmentStat.Evasion, 3)]));
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        items = new ItemFocus(serials, new RecordingAnnouncer(), new TextCleaner(TextCleanerRules.None))
        {
            Equipment = tables,
            StatsOn = () => statsOn,
        };
        cursors.Observe(items);
        cursors.Observe(screens);
        screens.Observe(items);
        messages.ObserveSerials(items);
    }

    private static string Entry(string label, string text) => $"//--------\n@{label}\n{{\n{text}\n<WAIT>\n}}";

    private void OneRow(int name, int description)
    {
        messages.Resolved(new SerialResolved(name, ItemFocus.NameFlags));
        messages.Resolved(new SerialResolved(description, ItemFocus.DescriptionFlags));
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Settle, Result: 1, Top: 0, Row: 0, Flags: 0x66,
            ListClass, 1));
    }

    private string? Details() =>
        items.Details(new ScreenEvent(ScreenChange.FocusMoved, ItemFocus.List, ListClass, 0, 1));

    [Fact]
    public void AWeaponRowSaysItsAttackAndHitBeforeItsDescription()
    {
        OneRow(Sword, Sword + DescriptionOffset);

        Assert.Equal("Attack 120, Hit 95. A plain blade", Details());
    }

    [Fact]
    public void AnArmourRowSaysItsDefenceAndEvasion()
    {
        OneRow(Mail, Mail + DescriptionOffset);

        Assert.Equal("Defence 40, Evasion 3. Heavy armour", Details());
    }

    [Fact]
    public void AnItemThatIsNotGearSaysNoStats()
    {
        OneRow(ItemFirst, ItemDescriptionFirst);

        Assert.Equal("Heals a little", Details());
    }

    [Fact]
    public void AWeaponRowSaysNoStatsWhileTheSettingIsOff()
    {
        statsOn = false;
        OneRow(Sword, Sword + DescriptionOffset);

        Assert.Equal("A plain blade", Details());
    }

    private sealed class FakeItems(params EquipmentItem[] records) : IEquipmentItems
    {
        public EquipmentItem? ById(int id) => records.FirstOrDefault(item => item.Id == id);

        public EquipmentItem? ByName(string labelHash) =>
            records.FirstOrDefault(item => string.Equals(item.NameHash, labelHash, StringComparison.OrdinalIgnoreCase));
    }
}
