using Metaphor.Core.Battle;

namespace Metaphor.Features.Menus.Tests;

/// <summary>Who wears an item (#157), from each present unit's equipped item IDs. Made-up units, IDs and names.</summary>
[Trait("Category", "Unit")]
public sealed class EquipmentWearersTests
{
    private const int Sword = 0x0005;

    private static readonly Dictionary<int, string> Names = new() { [1] = "Will", [2] = "Strohl", [3] = "Hulkenberg", [4] = "Heismay" };

    private sealed class FakeParty(params PartyMember[] members) : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members() => members;

        public PartyMember? Member(int unit) => members.FirstOrDefault(member => member.Unit == unit);
    }

    private static PartyMember Unit(int unit, int flags, params int[] equipment) =>
        new(-1, unit, 100, null, Flags: flags, Equipment: equipment);

    private static EquipmentWearers Wearers(params PartyMember[] members) =>
        new(new FakeParty(members), unit => Names.GetValueOrDefault(unit));

    [Fact]
    public void AMemberWearingTheItemIsNamed()
    {
        var wearers = Wearers(Unit(1, 1, 0x0001), Unit(2, 1, Sword, 0x1003));

        Assert.Equal("worn by Strohl", wearers.Says(Sword, except: "Will"));
    }

    [Fact]
    public void TheFocusedCharacterIsLeftOut()
    {
        var wearers = Wearers(Unit(2, 1, Sword));

        Assert.Null(wearers.Says(Sword, except: "strohl"));
    }

    [Fact]
    public void SeveralWearersAreJoinedWithAnd()
    {
        var wearers = Wearers(Unit(2, 1, Sword), Unit(3, 1, Sword), Unit(4, 1, Sword));

        Assert.Equal("worn by Strohl, Hulkenberg and Heismay", wearers.Says(Sword, except: "Will"));
    }

    // A unit whose present bit is clear hasn't joined; its default gear isn't anyone's.
    [Fact]
    public void AUnitNotPresentIsNotNamed()
    {
        var wearers = Wearers(Unit(3, 0x400000, Sword));

        Assert.Null(wearers.Says(Sword, except: null));
    }

    [Fact]
    public void AnEmptySlotsIdNamesNoOne()
    {
        var wearers = Wearers(Unit(2, 1, 0x1000));

        Assert.Empty(wearers.Of(0x1000, except: null));
    }

    [Fact]
    public void UnreadFlagsOrEquipmentNameNoOne()
    {
        var wearers = Wearers(new PartyMember(-1, 2, 100, null, Equipment: [Sword]), new PartyMember(-1, 3, 100, null, Flags: 1));

        Assert.Empty(wearers.Of(Sword, except: null));
    }
}
