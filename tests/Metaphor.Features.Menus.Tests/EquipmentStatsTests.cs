using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Equipment item list's rows by item ID (#923) and the gear stats on the details key (#932). The list's
/// row carries the focused item's ID (<see cref="ScreenEvent.RowId"/>), which the equipment tables
/// (<see cref="IEquipmentItems"/>) turn into its name label's hash; a worn item is found by its name's label. The stats
/// are said before the description, spelled out (Attack, Hit, Defence, Evasion) whatever the game's own
/// abbreviations (System_General_01 to _04, loaded below) say. Hook events in,
/// announcements and details out; made-up file text, serials and stats.</summary>
[Trait("Category", "Unit")]
public sealed class EquipmentStatsTests
{
    private const string SlotsClass = "EquipPartsChoice@ope@ui@app";
    private const string ItemsClass = "EquipMenuItemList@ope@ui@app";
    private const int Settle = 0x1;
    private const int Seeker = 9441;
    private const int WeaponSlotLabel = 1511;
    private const int Sword = 2500;
    private const int Mail = 2501;
    private const int Ring = 2502;
    private const int SwordId = 0x0001;
    private const int MailId = 0x1007;
    private const int RingId = 0x3002;
    private const int SpearId = 0x0002;
    private const int ShortEffect = 4900;
    private const int LongEffect = 4901;

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors = new();
    private readonly EquipmentFocus equipment;
    private bool on = true;
    private bool tablesOn = true;
    private bool changesOn;
    private string? protagonist;
    private readonly List<PartyMember> party = [];

    private sealed class FakeParty(List<PartyMember> members) : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members() => members;

        public PartyMember? Member(int unit) => members.FirstOrDefault(member => member.Unit == unit);
    }

    public EquipmentStatsTests()
    {
        var serials = new MessageSerials([
            new SerialRange("message/system/System_Message.msg", 1479, 40),
            new SerialRange(MessageSerials.EquipmentNames, Sword, 4),
            new SerialRange(MessageSerials.EquipmentDescriptions, Sword + 1206, 3),
            new SerialRange(MessageSerials.ArchetypeNames, Seeker, 1),
            new SerialRange(MessageSerials.EquipmentEffects, ShortEffect, 2),
        ]);
        messages.ObserveFiles(serials);
        messages.Compiled(new MessageFileCompiled("EN/message/system/Equip_Message_3.msg", 14, string.Join("\n\n",
            Entry("EquipEffect_COLD", "Stops the cold."),
            Entry("EquipEffect_LONG", "Restores some HP after each enemy is defeated in battle."))));
        string[] words = ["", "ATK", "HIT", "DEF", "EVA"];
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 21, string.Join("\n\n",
            Enumerable.Range(0, 40).Select(at => Entry($"System_General_{at:00}", at < words.Length ? words[at] : $"Text {at}")))));
        messages.Compiled(new MessageFileCompiled("EN/message/ATCategoryName.msg", 30, Entry("ATCategoryName_01", "Seeker")));
        messages.Compiled(new MessageFileCompiled("EN/message/system/Equip_Message_1.msg", 12, string.Join("\n\n",
            Entry("WeaponName_SSWORD_01", "Sword"), Entry("ArmorName_Heavy_07", "Mail"),
            Entry("AccessoryName_Ring_02", "Ring"), Entry("WeaponName_SPEAR_01", "Spear"))));
        messages.Compiled(new MessageFileCompiled("EN/message/system/Equip_Message_2.msg", 13, string.Join("\n\n",
            Entry("WeaponText_SSWORD_01", "A plain blade."), Entry("ArmorText_Heavy_07", "Heavy armour."),
            Entry("AccessoryText_Ring_02", "A ring."))));
        var items = new FakeItems(
            new EquipmentItem(SwordId, MessageLibrary.LabelHash("WeaponName_SSWORD_01"),
                [new(EquipmentStat.Attack, 299), new(EquipmentStat.Hit, 99)]),
            new EquipmentItem(MailId, MessageLibrary.LabelHash("ArmorName_Heavy_07"),
                [new(EquipmentStat.Defence, 270), new(EquipmentStat.Evasion, 6)]),
            new EquipmentItem(RingId, MessageLibrary.LabelHash("AccessoryName_Ring_02"), []),
            new EquipmentItem(SpearId, MessageLibrary.LabelHash("WeaponName_SPEAR_01"),
                [new(EquipmentStat.Attack, 320), new(EquipmentStat.Hit, 90)]));
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        equipment = new EquipmentFocus(serials, announcer, new TextCleaner(TextCleanerRules.None))
        {
            DescriptionsOn = () => on,
            Equipment = items,
            EquipmentOn = () => tablesOn,
            ChangesOn = () => changesOn,
            Party = new FakeParty(party),
            ProtagonistName = () => protagonist,
            MemberName = unit => unit == 2 ? "Tamsin" : null,
        };
        // As MenusModule wires it: the focus hears each cursor record before the menu screens do.
        cursors.Observe(equipment);
        cursors.Observe(screens);
        screens.Observe(equipment);
        messages.ObserveSerials(equipment);
    }

    private sealed class FakeItems(params EquipmentItem[] items) : IEquipmentItems
    {
        public EquipmentItem? ById(int id) => items.FirstOrDefault(item => item.Id == id);

        public EquipmentItem? ByName(string labelHash) =>
            items.FirstOrDefault(item => string.Equals(item.NameHash, labelHash, StringComparison.OrdinalIgnoreCase));
    }

    private static string Entry(string label, string text) => $"//--------\n@{label}\n{{\n{text}\n<WAIT>\n}}";

    private void ItemRow(int index, int? id) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Settle, Result: 1, Top: index, Row: 0, Flags: 0x66,
            ItemsClass, Count: 18, RowId: id));

    private string? ItemDetails(int index, int? id) =>
        equipment.Details(new ScreenEvent(ScreenChange.FocusMoved, EquipmentFocus.Items, ItemsClass, index, 18, RowId: id));

    private string? SlotDetails(int index) =>
        equipment.Details(new ScreenEvent(ScreenChange.FocusMoved, EquipmentFocus.Slots, SlotsClass, index, 5));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    // The slot row whose list opens: 1 weapons, 2 armour, 4 accessories.
    private void Slot(int index) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Settle, Result: 1, Top: index, Row: 0, Flags: 0x66,
            SlotsClass, Count: 5));

    // #923, 2026-11-30: the replacement list's rows said "3 of 18" only.
    [Fact]
    public void AnItemListRowIsNamedByItsItemId()
    {
        Slot(2);
        ItemRow(2, MailId);
        Slot(1);
        ItemRow(1, SwordId);

        Assert.Equal(["Mail, 3 of 18", "Sword, 2 of 18"], Said().Where(line => !line.StartsWith("Text", StringComparison.Ordinal)));
    }

    [Fact]
    public void ARowWhoseItemIsUnknownOrNotTheSlotsKindSaysItsPosition()
    {
        Slot(2);
        ItemRow(2, 0x1fff);
        ItemRow(3, null);
        ItemRow(4, SwordId);

        Assert.Equal(["3 of 18", "4 of 18", "5 of 18"], Said().Skip(1));
    }

    // #932: the description said the item's text only, not its stats.
    [Fact]
    public void AWornItemsDetailsSayItsStatsThenItsDescription()
    {
        messages.Resolved(new SerialResolved(Seeker, 8));
        messages.Resolved(new SerialResolved(WeaponSlotLabel, 21));
        messages.Resolved(new SerialResolved(Sword, 8));
        messages.Resolved(new SerialResolved(Sword + 1206, EquipmentFocus.DescriptionFlags));
        messages.Resolved(new SerialResolved(WeaponSlotLabel + 1, 21));
        messages.Resolved(new SerialResolved(Mail, 8));
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Settle, Result: 1, Top: 1, Row: 0, Flags: 0x66,
            SlotsClass, Count: 5));

        Assert.Equal("Attack 299, Hit 99. A plain blade.", SlotDetails(1));
        Assert.Equal("Defence 270, Evasion 6.", SlotDetails(2));
    }

    private void FetchBlock()
    {
        messages.Resolved(new SerialResolved(Seeker, 8));
        messages.Resolved(new SerialResolved(WeaponSlotLabel, 21));
        messages.Resolved(new SerialResolved(Sword, 8));
        messages.Resolved(new SerialResolved(WeaponSlotLabel + 1, 21));
        messages.Resolved(new SerialResolved(Mail, 8));
    }

    // #217, 2026-12-03: the slot list said "Weapon, Wind God's Gale, 2 of 5" with no stats.
    [Fact]
    public void ASlotRowSaysItsWornItemsStatsBeforeItsPosition()
    {
        FetchBlock();
        Slot(1);
        Slot(2);

        Assert.Equal(["Text 32, Sword, Attack 299, Hit 99, 2 of 5", "Text 33, Mail, Defence 270, Evasion 6, 3 of 5"],
            Said().Where(line => line.StartsWith("Text", StringComparison.Ordinal)));
    }

    [Fact]
    public void ASlotRowLeavesTheStatsOutWhileTheTablesAreOff()
    {
        tablesOn = false;
        FetchBlock();
        Slot(1);

        Assert.Equal("Text 32, Sword, 2 of 5", Said().Last());
    }

    [Fact]
    public void AnItemListRowsDetailsSayItsStatsThenItsDescription()
    {
        Slot(2);
        Assert.Equal("Defence 270, Evasion 6. Heavy armour.", ItemDetails(0, MailId));
        Assert.Null(ItemDetails(2, 0x1fff));
        Assert.Null(ItemDetails(3, null));
        Slot(4);
        Assert.Equal("A ring.", ItemDetails(1, RingId));
    }

    // The item IDs and stats wait on a by-ear check, so they follow equipmentMenu while it is tested.
    [Fact]
    public void WithTheTablesOffRowsSayPositionsAndSlotsTheDescriptionOnly()
    {
        tablesOn = false;
        messages.Resolved(new SerialResolved(Seeker, 8));
        messages.Resolved(new SerialResolved(WeaponSlotLabel, 21));
        messages.Resolved(new SerialResolved(Sword, 8));
        messages.Resolved(new SerialResolved(Sword + 1206, EquipmentFocus.DescriptionFlags));
        Slot(1);
        // The list opens on the worn row, named by the slot's item as before; the next row has no fetched name.
        ItemRow(1, 0x0002);
        ItemRow(2, SwordId);

        Assert.Equal("A plain blade.", SlotDetails(1));
        Assert.Null(ItemDetails(2, SwordId));
        Assert.Equal("3 of 18", Said().Last());
    }

    [Fact]
    public void TheItemListsDetailsAreSilentWhileTheSettingIsOff()
    {
        Slot(2);
        on = false;

        Assert.Null(ItemDetails(0, MailId));
    }

    // #217, by ear 2026-12-04: the block fetched each worn item's effect (Equip_Message_3.msg, flags 6) just before its
    // name, and the mod said none of them. Here the sword has a short effect, the mail none and the ring one.
    private void FetchBlockWithEffects(int swordEffect)
    {
        messages.Resolved(new SerialResolved(Seeker, 8));
        messages.Resolved(new SerialResolved(swordEffect, EquipmentFocus.EffectFlags));
        messages.Resolved(new SerialResolved(WeaponSlotLabel, 21));
        messages.Resolved(new SerialResolved(Sword, 8));
        messages.Resolved(new SerialResolved(Sword + 1206, EquipmentFocus.DescriptionFlags));
        messages.Resolved(new SerialResolved(WeaponSlotLabel + 1, 21));
        messages.Resolved(new SerialResolved(Mail, 8));
        messages.Resolved(new SerialResolved(Mail + 1206, EquipmentFocus.DescriptionFlags));
        messages.Resolved(new SerialResolved(ShortEffect, EquipmentFocus.EffectFlags));
        messages.Resolved(new SerialResolved(WeaponSlotLabel + 3, 21));
        messages.Resolved(new SerialResolved(Ring, 8));
        messages.Resolved(new SerialResolved(Ring + 1206, EquipmentFocus.DescriptionFlags));
    }

    [Fact]
    public void AWornItemsDetailsSayTheEffectFetchedBeforeItsNameAfterItsDescription()
    {
        FetchBlockWithEffects(ShortEffect);
        Slot(1);

        Assert.Equal("Attack 299, Hit 99. A plain blade. Stops the cold.", SlotDetails(1));
        Assert.Equal("Defence 270, Evasion 6. Heavy armour.", SlotDetails(2));
    }

    [Fact]
    public void ASlotRowSaysAShortEffectAfterTheStats()
    {
        FetchBlockWithEffects(ShortEffect);
        Slot(1);
        Slot(2);

        Assert.Equal(["Text 32, Sword, Attack 299, Hit 99, Stops the cold, 2 of 5", "Text 33, Mail, Defence 270, Evasion 6, 3 of 5"],
            Said().Where(line => line.StartsWith("Text", StringComparison.Ordinal)));
    }

    [Fact]
    public void ALongEffectIsLeftToTheDetailsKey()
    {
        FetchBlockWithEffects(LongEffect);
        Slot(1);

        Assert.Equal("Text 32, Sword, Attack 299, Hit 99, 2 of 5", Said().Last());
        Assert.EndsWith("A plain blade. Restores some HP after each enemy is defeated in battle.", SlotDetails(1));
    }

    [Fact]
    public void AnEffectBeforeAWornNameFetchedAgainDoesNotGoToTheNextSlot()
    {
        messages.Resolved(new SerialResolved(Seeker, 8));
        messages.Resolved(new SerialResolved(Sword, 8));
        messages.Resolved(new SerialResolved(ShortEffect, EquipmentFocus.EffectFlags));
        messages.Resolved(new SerialResolved(Sword, 8));
        messages.Resolved(new SerialResolved(Mail, 8));
        Slot(2);

        Assert.Equal("Text 33, Mail, Defence 270, Evasion 6, 3 of 5", Said().Last());
    }

    // An accessory's description already says its effect (Dodger Ring's on 2026-12-04), so its effect isn't said again.
    [Fact]
    public void AnAccessorysEffectIsNotSaidTwice()
    {
        FetchBlockWithEffects(LongEffect);
        Slot(4);

        Assert.Equal("Text 35, Ring, 5 of 5", Said().Last());
        Assert.Equal("A ring.", SlotDetails(4));
    }

    private void SortedRow(int index, int? id, int sort) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Settle, Result: 1, Top: index, Row: 0, Flags: 0x66,
            ItemsClass, Count: 18, Mode: sort, RowId: id));

    // #1368: after a sort (LB/RB steps the list's sort position) the worn item's row says "equipped" wherever it moved,
    // and the row the list opened on, now another item, doesn't.
    [Fact]
    public void AfterASortTheWornItemsRowSaysEquippedWhereverItMoved()
    {
        FetchBlock();
        Slot(1);
        SortedRow(0, SwordId, sort: 0);
        SortedRow(0, SpearId, sort: 1);
        SortedRow(3, SwordId, sort: 1);

        Assert.Equal(["Sword, equipped, 1 of 18", "Sorted by Hit, Spear, 1 of 18", "Sword, equipped, 4 of 18"], Said().TakeLast(3));
    }

    // #157: the item list showed a row's change against the worn item only as arrows, and its wearer only as a face.
    [Fact]
    public void ARowSaysItsChangeAgainstTheWornItemAndWhoElseWearsIt()
    {
        changesOn = true;
        protagonist = "Wren";
        party.Add(new PartyMember(-1, 2, 100, null, Flags: 1, Equipment: [SpearId]));
        FetchBlock();
        Slot(1);
        ItemRow(0, SwordId);
        ItemRow(1, SpearId);

        Assert.Equal(["Sword, equipped, 1 of 18", "Spear, Attack up 21, Hit down 9, worn by Tamsin, 2 of 18"], Said().TakeLast(2));
    }

    [Fact]
    public void TheFocusedCharacterIsNotNamedAsAWearer()
    {
        changesOn = true;
        protagonist = "Wren";
        party.Add(new PartyMember(-1, 1, 100, null, Flags: 1, Equipment: [SwordId]));
        FetchBlock();
        Slot(1);
        ItemRow(0, SwordId);

        Assert.Equal("Sword, equipped, 1 of 18", Said().Last());
    }

    // Review of #157: with the focused character's name unknown they'd be named on their own item, so no one is.
    [Fact]
    public void WithoutTheFocusedCharactersNameNoWearerIsSaid()
    {
        changesOn = true;
        party.Add(new PartyMember(-1, 2, 100, null, Flags: 1, Equipment: [SpearId]));
        FetchBlock();
        Slot(1);
        ItemRow(0, SwordId);
        ItemRow(1, SpearId);

        Assert.Equal("Spear, Attack up 21, Hit down 9, 2 of 18", Said().Last());
    }

    [Fact]
    public void WhileTheChangesAreOffARowSaysNeither()
    {
        party.Add(new PartyMember(-1, 2, 100, null, Flags: 1, Equipment: [SpearId]));
        FetchBlock();
        Slot(1);
        ItemRow(0, SwordId);
        ItemRow(1, SpearId);

        Assert.Equal("Spear, 2 of 18", Said().Last());
    }

    // Equips: the party's units as the game leaves them after a confirm on the item list or the swap.
    private void Wear(int unit, int itemId)
    {
        var at = party.FindIndex(member => member.Unit == unit);
        party[at] = party[at] with { Equipment = [itemId] };
    }

    private void TwoMembers()
    {
        changesOn = true;
        protagonist = "Wren";
        party.Add(new PartyMember(-1, 1, 100, null, Flags: 1, Equipment: [SwordId]));
        party.Add(new PartyMember(-1, 2, 100, null, Flags: 1, Equipment: [SpearId]));
        FetchBlock();
        Slot(1);
        ItemRow(0, SwordId);
        ItemRow(1, SpearId);
    }

    // #157: equipping said nothing; back on the slots, the slot line came with no word of what changed.
    [Fact]
    public void BackOnTheSlotsAnEquipSaysWhatWasEquippedAndWhoItWasSwappedWith()
    {
        TwoMembers();
        Wear(1, SpearId);
        Wear(2, SwordId);
        Slot(1);

        Assert.StartsWith("Equipped Spear, swapped with Tamsin, ", Said().Last(), StringComparison.Ordinal);
    }

    [Fact]
    public void AnItemTakenFromSomeoneWhoGetsNothingBackSaysTakenFrom()
    {
        TwoMembers();
        Wear(1, SpearId);
        Wear(2, 0x0000);
        Slot(1);

        Assert.StartsWith("Equipped Spear, taken from Tamsin, ", Said().Last(), StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnwornItemSaysOnlyEquipped()
    {
        TwoMembers();
        party.RemoveAt(1);
        Wear(1, SpearId);
        Slot(1);

        Assert.StartsWith("Equipped Spear, Text 32, ", Said().Last(), StringComparison.Ordinal);
    }

    [Fact]
    public void LeavingTheListWithNoChangeSaysNoResult()
    {
        TwoMembers();
        Slot(1);

        Assert.StartsWith("Text 32, ", Said().Last(), StringComparison.Ordinal);
    }

    [Fact]
    public void WhileTheChangesAreOffAnEquipSaysNoResult()
    {
        TwoMembers();
        changesOn = false;
        Wear(1, SpearId);
        Slot(1);

        Assert.StartsWith("Text 32, ", Said().Last(), StringComparison.Ordinal);
    }
}
