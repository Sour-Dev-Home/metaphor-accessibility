using Mono.Cecil;

namespace Metaphor.Architecture.Tests;

/// <summary>The movie play hook tells the movie cue pause each play (#2160), so a described movie's cues and start hold
/// land on the movie just played rather than on another movie stepping beside it.</summary>
[Trait("Category", "Unit")]
public sealed class MoviePlayHookTests
{
    [Fact]
    public void ThePlayHookHandsEachPlayToTheCuePause()
    {
        var observe = Scanned.Load(Rules.HookLayer).MainModule.GetType("Metaphor.Hooks.MoviePlayListener")
            .Methods.Single(method => method.Name == "Observe");

        Assert.Contains(
            observe.Body.Instructions.Select(instruction => instruction.Operand).OfType<MethodReference>(),
            called => called.DeclaringType.FullName == "Metaphor.Core.Menus.IMovieCuePause" && called.Name == "Played");
    }
}
