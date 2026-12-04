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

    // #1486: the skill a target screen is for is the skill or Synthesis row focused last, with or without a cost said.
    [Fact]
    public void TheLastSkillOrSynthesisRowSaidIsTheFocusedSkill()
    {
        var additions = new BattleListAdditions();
        Assert.Null(additions.FocusedSkill);

        additions.SkillRowOf(900);
        Assert.Equal(900, additions.FocusedSkill);
        additions.SynthesisRowOf(901);
        Assert.Equal(901, additions.FocusedSkill);
    }
}
