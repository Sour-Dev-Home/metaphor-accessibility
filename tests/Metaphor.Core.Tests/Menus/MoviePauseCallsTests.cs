using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The movie manager's pause calls handed to the features that hear them (#1540).</summary>
[Trait("Category", "Unit")]
public sealed class MoviePauseCallsTests
{
    private sealed class Heard : IMoviePauseCallObserver
    {
        public List<(int Id, bool On)> Calls { get; } = [];

        public void Paused(int id, bool paused) => Calls.Add((id, paused));
    }

    [Fact]
    public void AnObserverHearsEachPauseWhileWanted()
    {
        var pauses = new MoviePauseCalls();
        var heard = new Heard();
        var on = true;
        pauses.Observe(heard, () => on);

        pauses.Paused(10, paused: true);
        on = false;
        pauses.Paused(10, paused: false);

        Assert.Equal([(10, true)], heard.Calls);
    }

    [Fact]
    public void AnyIsWhetherAnObserverWantsPauses()
    {
        var pauses = new MoviePauseCalls();
        Assert.False(pauses.Any);
        var on = false;
        pauses.Observe(new Heard(), () => on);
        Assert.False(pauses.Any);
        on = true;
        Assert.True(pauses.Any);
    }
}
