using System.Buffers.Binary;

namespace Metaphor.Core.Tests;

/// <summary>#935: the current archetype's rank from a party unit's bytes from <c>+0x94</c>, the archetype's
/// <c>u16</c> and then its 60 slots. Made-up units.</summary>
[Trait("Category", "Unit")]
public sealed class ArchetypeRankTests
{
    [Fact]
    public void TheRankIsTheCurrentArchetypesSlotsRankByte()
    {
        var unit = Unit(current: 17, (2, Used: true, ClassId: 4, Rank: 9), (5, Used: true, ClassId: 17, Rank: 16));

        Assert.Equal(16, ArchetypeRank.Of(unit));
    }

    [Fact]
    public void AnUnusedSlotOfTheArchetypeIsNotItsRank()
    {
        var unit = Unit(current: 17, (1, Used: false, ClassId: 17, Rank: 3), (7, Used: true, ClassId: 17, Rank: 12));

        Assert.Equal(12, ArchetypeRank.Of(unit));
    }

    [Fact]
    public void AnArchetypeWithNoSlotHasNoRank() =>
        Assert.Null(ArchetypeRank.Of(Unit(current: 17, (0, Used: true, ClassId: 4, Rank: 9))));

    [Fact]
    public void RankZeroIsUnknown() =>
        Assert.Null(ArchetypeRank.Of(Unit(current: 17, (0, Used: true, ClassId: 17, Rank: 0))));

    [Fact]
    public void AShortReadHasNoRank() =>
        Assert.Null(ArchetypeRank.Of(new byte[ArchetypeRank.Length - 1]));

    private static byte[] Unit(int current, params (int Slot, bool Used, int ClassId, byte Rank)[] slots)
    {
        var bytes = new byte[ArchetypeRank.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, (ushort)current);
        foreach (var (slot, used, classId, rank) in slots)
        {
            // The slots start at unit +0x98, 4 bytes after the archetype at +0x94.
            var at = 4 + slot * 0x5c;
            bytes[at] = used ? (byte)1 : (byte)0;
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at + 4), classId);
            bytes[at + 8] = rank;
        }
        return bytes;
    }
}
