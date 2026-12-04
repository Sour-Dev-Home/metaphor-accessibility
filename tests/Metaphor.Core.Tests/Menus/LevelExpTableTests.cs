using System.Buffers.Binary;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The level table (#1412): each character's 99 rows, the EXP each level starts at, and the EXP to the next
/// level the Status page shows. Made-up rows in the file's layout (docs/findings/level-exp-table-growth-chr.md), with the
/// protagonist's levels 60 and 61 at the thresholds the finding read.</summary>
[Trait("Category", "Unit")]
public sealed class LevelExpTableTests
{
    // Level n starts at n × 1000 EXP, but the protagonist's 60 and 61 at the file's 347772 and 365450, and later ones
    // 1000 apart from there.
    private static byte[] Rows(params int[] characters)
    {
        var bytes = new byte[LevelExpTable.Start + (characters.Length * LevelExpTable.RowSize * LevelExpTable.MaxLevel)];
        var at = LevelExpTable.Start;
        foreach (var character in characters)
        {
            for (var level = 1; level <= LevelExpTable.MaxLevel; level++, at += LevelExpTable.RowSize)
            {
                var exp = (character, level) switch
                {
                    (1, 60) => 347772,
                    (1, > 60) => 365450 + ((level - 61) * 1000),
                    _ => level * 1000,
                };
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at), (ushort)character);
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at + 2), (ushort)level);
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at + 4), (uint)exp);
            }
        }
        return bytes;
    }

    private static readonly LevelExpTable Table = LevelExpTable.Parse(Rows(1, 2))!;

    private static PartyMember Member(int unit, int? level, int? exp) => new(0, unit, 100, 100, Level: level, Exp: exp);

    [Fact]
    public void TheProtagonistAtLevel60Needs15985MoreAsTheScreenShowed() =>
        Assert.Equal(15985, Table.ToNext(Member(1, 60, 349465)));

    [Fact]
    public void EachCharacterReadsTheirOwnRows()
    {
        Assert.Equal(2, Table.Count);
        Assert.Equal(60000, Table.Threshold(2, 60));
        Assert.Equal(1000, Table.ToNext(Member(2, 59, 60000 - 1000)));
    }

    [Theory]
    [InlineData(1, 99, 99000)] // the page draws no gauge at 99
    [InlineData(3, 10, 10500)] // no rows for the character
    [InlineData(1, null, 349465)]
    [InlineData(1, 60, null)]
    [InlineData(1, 60, 365450)] // EXP past the level: a stale read
    [InlineData(1, 60, 300000)] // EXP below the level
    [InlineData(1, 0, 0)]
    public void EXPToNextThatCantBeKnownIsNull(int unit, int? level, int? exp) =>
        Assert.Null(Table.ToNext(Member(unit, level, exp)));

    [Fact]
    public void BytesThatArentWholeBlocksOfNumberedRisingRowsReadNothing()
    {
        Assert.Null(LevelExpTable.Parse(Rows(1).AsSpan(0, LevelExpTable.Start + 1)));
        Assert.Null(LevelExpTable.Parse(new byte[LevelExpTable.Start]));
        var misnumbered = Rows(1);
        misnumbered[LevelExpTable.Start + LevelExpTable.RowSize + 2] = 7;
        Assert.Null(LevelExpTable.Parse(misnumbered));
        var falling = Rows(1);
        BinaryPrimitives.WriteUInt32LittleEndian(falling.AsSpan(LevelExpTable.Start + (5 * LevelExpTable.RowSize) + 4), 1);
        Assert.Null(LevelExpTable.Parse(falling));
        var twoCharacters = Rows(1);
        twoCharacters[LevelExpTable.Start + (98 * LevelExpTable.RowSize)] = 2;
        Assert.Null(LevelExpTable.Parse(twoCharacters));
    }

    [Fact]
    public async Task TheSourceReadsTheTableFromTheArchiveOnce()
    {
        List<string> lines = [];
        var file = Rows(1);
        var source = new LevelExpSource(
            () => CpkArchiveTests.Archive(("COMMON/growth/source/bin", "Growth_CHR.bin", file, file.Length)), lines.Add);

        Assert.Null(source.Table);
        await source.Start();

        Assert.Equal(365450, source.Table?.Threshold(1, 61));
        Assert.StartsWith("level table: 1 characters", Assert.Single(lines), StringComparison.Ordinal);
        Assert.True(source.Start().IsCompleted);
    }

    [Fact]
    public async Task TheSourceSaysWhenTheTableIsMissing()
    {
        List<string> lines = [];
        var source = new LevelExpSource(
            () => CpkArchiveTests.Archive(("COMMON/growth/source/bin", "Other.bin", new byte[4], 4)), lines.Add);

        await source.Start();

        Assert.Null(source.Table);
        Assert.Equal("level table: no readable Growth_CHR.bin in the archive", Assert.Single(lines));
    }
}
