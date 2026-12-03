using Metaphor.Core.Battle;

namespace Metaphor.Core.Tests;

/// <summary>#1092: the results screen's rewards record, read at the offsets
/// docs/findings/battle-results-screen-numbers-static.md gives. The totals are the 2026-12-01d screen's (EXP 1067,
/// archetype EXP 467, money 444, MAG 1559); the base and percent words beside them are made up.</summary>
[Trait("Category", "Unit")]
public sealed class BattleResultNumbersTests
{
    private static byte[] Record(int exp, int archetypeExp, int money, int mag)
    {
        var record = new byte[BattleResultNumbers.Length + 8];
        void Put(int offset, int value) => BitConverter.GetBytes(value).CopyTo(record, offset);
        // Each kind: total, base, percent.
        Put(0x0, exp);
        Put(0x4, 900);
        Put(0x8, 100);
        Put(0xc, archetypeExp);
        Put(0x10, 400);
        Put(0x14, 100);
        Put(0x18, money);
        Put(0x1c, 300);
        Put(0x20, 150);
        Put(0x24, mag);
        Put(0x28, 1500);
        Put(0x2c, 100);
        return record;
    }

    [Fact]
    public void TheTotalsAreTheFirstWordOfEachKind() =>
        Assert.Equal(new BattleResultNumbers(1067, 467, 444, 1559),
            BattleResultNumbers.Read(Record(1067, 467, 444, 1559)));

    [Fact]
    public void AShortRecordReadsAsNothing() =>
        Assert.Null(BattleResultNumbers.Read(Record(1067, 467, 444, 1559).AsSpan(0, BattleResultNumbers.Length - 1)));

    [Fact]
    public void ANegativeTotalReadsAsNothing() =>
        Assert.Null(BattleResultNumbers.Read(Record(1067, -1, 444, 1559)));
}
