using Metaphor.Core.Battle;

namespace Metaphor.Core.Tests;

/// <summary>The battle lists' additions carry a Synthesis's partner needs (#1104) from where the battle module says they
/// come from; none until then. Made-up serials and lines only.</summary>
[Trait("Category", "Unit")]
public sealed class BattleListAdditionsNeedsTests
{
    [Fact]
    public void NeedsAreEmptyUntilASourceIsAddedThenComeFromIt()
    {
        var additions = new BattleListAdditions();
        Assert.Empty(additions.NeedsOf(7));

        additions.AddNeeds(serial => serial == 7 ? [new SynthesisNeed([[1, 2]])] : []);

        Assert.Equal("1,2", Assert.Single(additions.NeedsOf(7)).ToString());
        Assert.Empty(additions.NeedsOf(8));
    }
}
