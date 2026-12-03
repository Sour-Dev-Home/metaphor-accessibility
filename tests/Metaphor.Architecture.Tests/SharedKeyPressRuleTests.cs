namespace Metaphor.Architecture.Tests;

/// <summary>Rule 20 (#722): a feature keeps no key press of its own; it uses Core's <c>KeyPress</c>.</summary>
[Trait("Category", "Unit")]
public sealed class SharedKeyPressRuleTests
{
    private const string OwnEdge = """
        public sealed class Edge
        {
            private readonly System.Collections.Generic.HashSet<int> holding = new();
            public bool Update(int source, bool held)
            {
                var before = holding.Count > 0;
                if (held) { holding.Add(source); } else { holding.Remove(source); }
                return !before && holding.Count > 0;
            }
        }
        """;

    [Fact]
    public void AFeatureWithItsOwnKeyPressIsAViolationThatNamesTheSharedOne()
    {
        var violations = Rules.FeaturesShareTheKeyPress(Plant.Compile("Metaphor.Features.Bells", OwnEdge));

        var violation = Assert.Single(violations);
        Assert.Contains("Edge keeps its own key press", violation, StringComparison.Ordinal);
        Assert.Contains("Metaphor.Core.Input.KeyPress", violation, StringComparison.Ordinal);
    }

    [Fact]
    public void AKeyPressNestedInAFeatureClassIsAViolation()
    {
        var violations = Rules.FeaturesShareTheKeyPress(
            Plant.Compile("Metaphor.Features.Bells", "public sealed class Controls { " + OwnEdge + " }"));

        Assert.Single(violations);
    }

    [Fact]
    public void CoreMayHoldTheKeyPress()
    {
        Assert.Empty(Rules.FeaturesShareTheKeyPress(Plant.Compile("Metaphor.Core", OwnEdge)));
    }

    [Theory]
    [MemberData(nameof(Scanned.Names), MemberType = typeof(Scanned))]
    public void RealAssembliesComply(string name) => Assert.Empty(Rules.FeaturesShareTheKeyPress(Scanned.Load(name)));
}
