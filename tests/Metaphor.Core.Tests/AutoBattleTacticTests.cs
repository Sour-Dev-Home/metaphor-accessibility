using Metaphor.Core.Battle;

namespace Metaphor.Core.Tests;

/// <summary>The party's Auto Battle tactic word (#257): a tactic number 0 to 5 in the low 16 bits, named by serial
/// 1536 plus the number. Made-up words only.</summary>
[Trait("Category", "Unit")]
public sealed class AutoBattleTacticTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 5)]
    [InlineData(0x7fff0001, 1)]
    public void TheLow16BitsAreTheTactic(int word, int tactic) => Assert.Equal(tactic, AutoBattleTactic.Of(word));

    [Theory]
    [InlineData(6)]
    [InlineData(0xffff)]
    public void ANumberPastTheSixTacticsIsNone(int word) => Assert.Null(AutoBattleTactic.Of(word));

    [Theory]
    [InlineData(0, 1536)]
    [InlineData(1, 1537)]
    [InlineData(5, 1541)]
    public void EachTacticIsNamedByItsSerial(int tactic, int serial) =>
        Assert.Equal(serial, AutoBattleTactic.SerialOf(tactic));
}
