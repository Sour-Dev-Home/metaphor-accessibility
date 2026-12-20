using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;
using Metaphor.Core.Tests.Navigation;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The route check's planner (#2224) goes over the action crossings, holes and ladders by the row's flags, as
/// the mod does with <c>field.routeCrossings</c> on: map 169's upper floor is reached over its stair top's hole, and
/// map 215's lower deck by a ladder. A made-up mesh of two areas 320 units apart; no game data.</summary>
[Trait("Category", "Unit")]
public sealed class ObjectiveRouteCheckPlannerTests
{
    private const int Waits = 0x2b54;
    private const int Shuts = 0x2e04;
    private static readonly Vector3 Near = new(50, 0, 50);
    private static readonly Vector3 Far = new(800, 0, 250);

    [Theory]
    [InlineData(true, RouteOutcome.Found)]
    [InlineData(false, RouteOutcome.NoPath)]
    public void ADropThatWaitsForAFlagIsTakenWhenTheRowSetsIt(bool set, RouteOutcome outcome) =>
        Assert.Equal(outcome, Plan(
            $$"""{"crossings":[{"at":[400,0,170],"size":[300,300,300],"land":[560,0,170],"kind":2,"flag":"0x2b54"}]}""",
            set ? [Waits] : []));

    [Theory]
    [InlineData(false, RouteOutcome.Found)]
    [InlineData(true, RouteOutcome.NoPath)]
    public void ALadderIsShutWhileTheRowSetsItsShuttingFlag(bool set, RouteOutcome outcome) =>
        Assert.Equal(outcome, Plan(
            $$"""{"ladders":[{"id":10,"at":[400,0,170],"bottom":[400,0,170],"top":[560,0,170],"area":0,"topArea":1,"flag":null,"until":"0x2e04","on":true}]}""",
            set ? [Shuts] : []));

    private static RouteOutcome Plan(string spots, HashSet<int> flags)
    {
        var links = FieldLinks.Parse(new MemoryStream(Encoding.UTF8.GetBytes(
            $$"""{"fields":[{"field":"x",{{spots[1..^1]}}}]}""")))["x"];
        var mesh = new WalkGraph(NavMeshFile.Parse(NavBytes.File(
            [NavBytes.Layer.Open(0, 0, 16, 20).Entry(), NavBytes.Layer.Open(2, 0, 16, 20).Entry()], cellSize: 20, tileCells: 16, climb: 50))!);
        return ObjectiveRouteCheck.Planner(map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(mesh), flags.Contains,
            (_, _) => links).Plan(1, Near, Far).Outcome;
    }
}
