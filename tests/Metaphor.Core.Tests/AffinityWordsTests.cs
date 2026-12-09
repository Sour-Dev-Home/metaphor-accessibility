using Metaphor.Core.Battle;

namespace Metaphor.Core.Tests;

/// <summary>An archetype's row of affinity entries in words (#160), grouped as an enemy's are (#164).</summary>
[Trait("Category", "Unit")]
public sealed class AffinityWordsTests
{
    private static AffinityEntry[] Row(params (AffinityElement Element, AffinityFlags Flags)[] set)
    {
        var row = Enumerable.Repeat(new AffinityEntry(20, AffinityFlags.None), 19).ToArray();
        foreach (var (element, flags) in set)
        {
            row[(int)element] = new AffinityEntry(20, flags);
        }
        return row;
    }

    [Fact]
    public void ARowSaysItsWeaknessesThenItsResistances()
    {
        var row = Row((AffinityElement.Fire, AffinityFlags.Weak), (AffinityElement.Wind, AffinityFlags.Resist),
            (AffinityElement.Dark, AffinityFlags.Resist));

        Assert.Equal("weak to Fire, resists Wind and Dark", AffinityWords.Describe(row));
    }

    [Fact]
    public void APlainRowSaysNothing() => Assert.Null(AffinityWords.Describe(Row()));

    // Entries 10 to 18 are the ailments; only the ten elements are said.
    [Fact]
    public void AilmentEntriesAreLeftOut()
    {
        var row = Row();
        row[12] = new AffinityEntry(20, AffinityFlags.Weak);

        Assert.Null(AffinityWords.Describe(row));
    }
}
