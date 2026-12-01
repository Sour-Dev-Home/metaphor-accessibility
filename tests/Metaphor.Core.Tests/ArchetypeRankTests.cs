using System.Buffers.Binary;

namespace Metaphor.Core.Tests;

/// <summary>#935: the current archetype's rank from a party unit's bytes from <c>+0x94</c>, the current slot's index
/// as a <c>u16</c> and then its 60 slots. Units 5's and 2's slots (the rows named Junah and Strohl) are the
/// 2026-11-29 capture's
/// (docs/findings/archetype-rank-slot-and-max-static.md); the rest are made up.</summary>
[Trait("Category", "Unit")]
public sealed class ArchetypeRankTests
{
    [Fact]
    public void JunahsRankIsHerCurrentSlotsNotTheSlotWhoseArchetypeIsTheIndex()
    {
        var unit = Unit(current: 4, Slots([47, 35, 4, 5, 36, 48], [20, 20, 20, 11, 14, 20]));

        // Before the fix the index 4 was read as an archetype ID, found at slot 2: rank 20.
        Assert.Equal(14, ArchetypeRank.Of(unit));
    }

    [Fact]
    public void StrohlsRankIsHisCurrentSlots()
    {
        var unit = Unit(current: 2, Slots([9, 19, 27, 10, 38, 39, 11, 20], [20, 20, 17, 20, 20, 20, 20, 20]));

        // Before the fix no slot held archetype 2, so it said nothing.
        Assert.Equal(17, ArchetypeRank.Of(unit));
    }

    [Fact]
    public void TheCurrentSlotGivesItsArchetypeWithItsRank()
    {
        var unit = Unit(current: 2, Slots([9, 19, 27, 10], [20, 20, 17, 20]));

        Assert.Equal(new ArchetypeSlot(27, 17), ArchetypeRank.Current(unit));
    }

    [Fact]
    public void AnUnusedCurrentSlotHasNoRank() =>
        Assert.Null(ArchetypeRank.Of(Unit(current: 1, (1, Used: false, ClassId: 17, Rank: 3))));

    [Fact]
    public void ASlotPastTheLastHasNoRank() =>
        Assert.Null(ArchetypeRank.Of(Unit(current: 60, (0, Used: true, ClassId: 60, Rank: 9))));

    [Fact]
    public void RankZeroIsUnknown() =>
        Assert.Null(ArchetypeRank.Of(Unit(current: 0, (0, Used: true, ClassId: 17, Rank: 0))));

    [Fact]
    public void TheCurrentSlotGivesItsIndexAndExp()
    {
        // Unit 4 in the 2026-12-01 capture: slot 9's EXP, unit +0x3e0, was 30258 (#1092).
        var unit = Unit(current: 9, (9, Used: true, ClassId: 32, Rank: 16));
        BinaryPrimitives.WriteInt32LittleEndian(unit.AsSpan(4 + 9 * 0x5c + 0xc), 30258);

        Assert.Equal((9, 30258), ArchetypeRank.CurrentExp(unit));
    }

    [Fact]
    public void AnUnusedCurrentSlotHasNoExp() =>
        Assert.Null(ArchetypeRank.CurrentExp(Unit(current: 1, (1, Used: false, ClassId: 17, Rank: 3))));

    [Fact]
    public void AShortReadHasNoRank() =>
        Assert.Null(ArchetypeRank.Of(new byte[ArchetypeRank.Length - 1]));

    private static (int Slot, bool Used, int ClassId, byte Rank)[] Slots(int[] classIds, byte[] ranks) =>
        [.. classIds.Select((classId, slot) => (slot, true, classId, ranks[slot]))];

    private static byte[] Unit(int current, params (int Slot, bool Used, int ClassId, byte Rank)[] slots)
    {
        var bytes = new byte[ArchetypeRank.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, (ushort)current);
        foreach (var (slot, used, classId, rank) in slots)
        {
            // The slots start at unit +0x98, 4 bytes after the index at +0x94.
            var at = 4 + slot * 0x5c;
            bytes[at] = used ? (byte)1 : (byte)0;
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at + 4), classId);
            bytes[at + 8] = rank;
        }
        return bytes;
    }
}
