using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The shop's pick of who wears new gear (#1917): each row's member by its character ID, and what the gear
/// changes against what they wear in its slot. Hook events in, announcements out; made-up names and stats only.
/// </summary>
[Trait("Category", "Unit")]
public sealed class ShopEquipPickFocusTests
{
    private const string PickClass = "ShopCharaSelChoice@ope@ui@app";
    private const int Settle = 0x1;
    private const int NewSword = 0x0005;
    private const int OldSword = 0x0002;
    private const int OldMail = 0x1003;
    private const int Ring = 0x3001;
    private const int OtherRing = 0x3002;

    private static readonly Dictionary<int, string> Names = new() { [2] = "Strohl", [3] = "Hulkenberg", [4] = "Heismay" };

    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors;
    private long now = 50_000;

    public ShopEquipPickFocusTests()
    {
        cursors = new CursorEvents(() => now);
        var screens = new MenuScreens(KnownScreens.All, _ => true);
        screens.MenusRead(open: true);
        var focus = new ShopEquipPickFocus(announcer)
        {
            ProtagonistName = () => "Will",
            MemberName = id => Names.GetValueOrDefault(id),
            Equipment = new FakeItems(
                Weapon(NewSword, 120, 90), Weapon(OldSword, 100, 95), new EquipmentItem(Ring, "ring", []),
                new EquipmentItem(OtherRing, "other ring", [])),
            Party = new FakeParty(
                Unit(1, OldSword, OldMail, 0, Ring), Unit(2, NewSword, OldMail, 0, 0), Unit(3, 0, OldMail, 0, OtherRing)),
        };
        cursors.Observe(screens);
        screens.Observe(focus);
        screens.Observe(new UnknownScreenFocus(announcer));
    }

    private static EquipmentItem Weapon(int id, int attack, int hit) =>
        new(id, $"w{id}", [new EquipmentStat(EquipmentStat.Attack, attack), new EquipmentStat(EquipmentStat.Hit, hit)]);

    private static PartyMember Unit(int unit, params int[] equipment) =>
        new(Slot: unit - 1, unit, Hp: 100, HpMax: 100, Flags: 1, Equipment: equipment);

    private sealed class FakeParty(params PartyMember[] members) : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members() => members;

        public PartyMember? Member(int unit) => members.FirstOrDefault(member => member.Unit == unit);
    }

    private sealed class FakeItems(params EquipmentItem[] items) : IEquipmentItems
    {
        public EquipmentItem? ById(int id) => items.FirstOrDefault(item => item.Id == id);

        public EquipmentItem? ByName(string labelHash) => null;
    }

    private void Cursor(int index, int count, int? character, int? gear) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Settle, Result: 1, Top: index, Row: 0, Flags: 0x46,
            PickClass, count, RowId: character, Shown: gear));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void EachRowSaysTheMemberAndWhatTheGearChangesAgainstTheirSlot()
    {
        Cursor(0, count: 3, character: 1, gear: NewSword);
        now += 10;
        Cursor(1, count: 3, character: 2, gear: NewSword);

        Assert.Equal(
            ["Who equips it, Will, Attack up 20, Hit down 5, 1 of 3", "Strohl, equipped, 2 of 3"], Said());
    }

    [Fact]
    public void AMemberWithAnEmptySlotOrUnreadGearIsSaidByName()
    {
        Cursor(0, count: 2, character: 3, gear: NewSword);
        now += 10;
        Cursor(1, count: 2, character: 4, gear: null);

        Assert.Equal(["Who equips it, Hulkenberg, 1 of 2", "Heismay, 2 of 2"], Said());
    }

    [Fact]
    public void GearWithNoStatsComparesNothing()
    {
        Cursor(0, count: 1, character: 3, gear: Ring);

        Assert.Equal(["Who equips it, Hulkenberg, 1 of 1"], Said());
    }

    [Fact]
    public void AnUnreadRowIsSaidByPosition()
    {
        Cursor(0, count: 2, character: null, gear: NewSword);

        Assert.Equal(["Who equips it, 1 of 2"], Said());
    }
}
