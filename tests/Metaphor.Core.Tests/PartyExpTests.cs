using Metaphor.Core.Battle;

namespace Metaphor.Core.Tests;

/// <summary>#1092: a won battle's EXP and archetype EXP, the largest rise in the party units' EXP across it. The
/// numbers are units 1, 2 and 8 of the 2026-12-01 capture
/// (docs/raw-sources/battle-exp-capture-by-ear-2026-12-01.md), whose screen showed 1067 and 467; the rest are made up.
/// </summary>
[Trait("Category", "Unit")]
public sealed class PartyExpTests
{
    private static readonly Dictionary<int, UnitExp> Before = new()
    {
        [1] = new UnitExp(348232, 9, 32990),
        [2] = new UnitExp(337971, 2, 9545),
        [8] = new UnitExp(303971, 3, 18833),
    };

    [Fact]
    public void TheAwardedExpIsTheUnitsRise()
    {
        var after = new Dictionary<int, UnitExp>
        {
            [1] = new UnitExp(349299, 9, 33457),
            [2] = new UnitExp(339038, 2, 10012),
            [8] = new UnitExp(305038, 3, 19300),
        };

        Assert.Equal((1067, 467), PartyExp.Awarded(Before, after));
    }

    [Fact]
    public void AMemberWhoGainedNothingDoesNotLowerIt()
    {
        var after = new Dictionary<int, UnitExp>
        {
            [1] = new UnitExp(349299, 9, 33457),
            [2] = Before[2],
            [8] = Before[8],
        };

        Assert.Equal((1067, 467), PartyExp.Awarded(Before, after));
    }

    [Fact]
    public void AChangedArchetypeOrAnUnreadUnitAddsNoArchetypeExp()
    {
        var after = new Dictionary<int, UnitExp>
        {
            [1] = new UnitExp(349299, 4, 50000),
            [2] = new UnitExp(339038, null, null),
            [5] = new UnitExp(500000, 2, 90000),
        };

        Assert.Equal((1067, 0), PartyExp.Awarded(Before, after));
    }

    [Fact]
    public void NoRiseIsNone() => Assert.Equal((0, 0), PartyExp.Awarded(Before, Before));

    [Fact]
    public void ReadTakesEveryReadableUnit()
    {
        var party = new FakeParty { [1] = new UnitExp(348232, 9, 32990), [8] = new UnitExp(303971, 3, 18833) };

        Assert.Equal([1, 8], PartyExp.Read(party).Keys.Order());
    }

    [Fact]
    public void AUnitWithUnreadArchetypesHasItsCharacterExpOnly() =>
        Assert.Equal(new UnitExp(348232, null, null), UnitExp.From(348232, null));

    private sealed class FakeParty : Dictionary<int, UnitExp>, IPartyExp
    {
        public int LastUnit => 19;

        public UnitExp? Read(int unit) => TryGetValue(unit, out var exp) ? exp : null;
    }
}
