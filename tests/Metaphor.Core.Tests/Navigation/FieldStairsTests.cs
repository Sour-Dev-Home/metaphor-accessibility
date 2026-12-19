using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>The stairs of the edges files (#2216), from made-up JSON and the shipped files.</summary>
[Trait("Category", "Unit")]
public sealed class FieldStairsTests
{
    [Fact]
    public void ParseKeepsTheStairsRunsWithTheirEndsAndWayUpAndLeavesRampsAndBrokenRunsOut()
    {
        const string Json = """
            {"field":"f_0001_001","slopes":[
              {"kind":"ramp","bottom":[0,0,0],"top":[0,50,500],"up":[0,1]},
              {"kind":"stairs","bottom":[1,2,3],"top":[4,50,6],"up":[0.6,0.8]},
              {"kind":"stairs","bottom":[1,2,3],"up":[0,1]},
              {"kind":"stairs","bottom":[1,2,3],"top":[4,5,6],"up":[0,1,2]}]}
            """;

        var (field, stairs) = FieldStairs.Parse(new MemoryStream(Encoding.UTF8.GetBytes(Json)));

        Assert.Equal("f_0001_001", field);
        var run = Assert.Single(stairs);
        Assert.Equal(new Vector3(1, 2, 3), run.Bottom);
        Assert.Equal(new Vector3(4, 50, 6), run.Top);
        Assert.Equal(new Vector2(0.6f, 0.8f), run.Up);
    }

    [Fact]
    public void TheReleasedFieldsShipTheirStairs()
    {
        Assert.NotEmpty(FieldStairs.For(150, 6));
        Assert.Empty(FieldStairs.For(9999, 999));
    }
}
