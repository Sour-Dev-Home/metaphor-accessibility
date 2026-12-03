using Metaphor.Core.Battle;

namespace Metaphor.Core.Tests;

/// <summary>The game's known-affinity bits (#255): bit <c>id*9+element</c> from the data block's
/// <see cref="KnownAffinities.Offset"/> (docs/findings/analyse-known-affinities-static.md).</summary>
public sealed class KnownAffinitiesTests
{
    // The 2026-12-01c session's capture: Strike found on ids 49, 57 and 65 set word +0x34 bit 27, +0x40 bit 3 and
    // +0x48 bit 11 from Offset (data +0x23828, +0x23834, +0x2383c); Light on id 49 +0x38 bit 0; Fire on id 57 +0x40 bit 4.
    [Theory]
    [InlineData(49, 0x34, 27, AffinityElement.Strike)]
    [InlineData(57, 0x40, 3, AffinityElement.Strike)]
    [InlineData(65, 0x48, 11, AffinityElement.Strike)]
    [InlineData(49, 0x38, 0, AffinityElement.Light)]
    [InlineData(57, 0x40, 4, AffinityElement.Fire)]
    public void TheCapturedBitsAreTheEnemysElements(int id, int word, int bit, AffinityElement element)
    {
        var block = new byte[KnownAffinities.Length];
        var at = word * 8 + bit;
        block[at >> 3] |= (byte)(1 << (at & 7));

        Assert.Equal(1 << (int)element, Mask(block, id));
        Assert.Equal(0, Mask(block, id + 1));
        Assert.Equal(0, Mask(block, id - 1));
    }

    [Fact]
    public void AllNineFoundIsEveryElementButAlmighty()
    {
        // 0x37fdc0 sets an enemy's nine bits at once.
        var block = new byte[KnownAffinities.Length];
        for (var at = 50 * 9; at < 51 * 9; at++)
        {
            block[at >> 3] |= (byte)(1 << (at & 7));
        }

        Assert.Equal((1 << (int)AffinityElement.Almighty) - 1, Mask(block, 50));
        Assert.Equal(0, Mask(block, 49));
        Assert.Equal(0, Mask(block, 51));
    }

    [Fact]
    public void AnIdPastTheBlockHasNoBytes()
    {
        Assert.Equal((0, 2), KnownAffinities.Bytes(0));
        Assert.Equal((KnownAffinities.Length - 2, 2), KnownAffinities.Bytes(KnownAffinities.LastId));
        Assert.Null(KnownAffinities.Bytes(KnownAffinities.LastId + 1));
        Assert.Null(KnownAffinities.Bytes(-1));
    }

    [Fact]
    public void TheAnalyseAllAbilityKnowsEveryElementOfAnEnemyItDoesNotLeaveOut()
    {
        // 0x37fa90: the ability's flag knows all nine unless Enemy.TBL's flags leave the enemy out (#1409).
        const int strike = 1 << (int)AffinityElement.Strike;
        Assert.Equal(KnownAffinities.All, KnownAffinities.Known(strike, analyseAll: true, enemyFlags: 0x2));
        Assert.Equal(strike, KnownAffinities.Known(strike, analyseAll: true, enemyFlags: KnownAffinities.ExceptedFlag));
        Assert.Equal(strike, KnownAffinities.Known(strike, analyseAll: false, enemyFlags: 0));
        Assert.Equal(strike, KnownAffinities.Known(strike, analyseAll: null, enemyFlags: 0));
        Assert.Equal(0x1ff, KnownAffinities.All);
    }

    // Reads the two bytes the game's bits for id are in, as the hook does.
    private static int Mask(byte[] block, int id)
    {
        var (offset, length) = KnownAffinities.Bytes(id)!.Value;
        return KnownAffinities.Mask(id, block.AsSpan(offset, length));
    }
}
