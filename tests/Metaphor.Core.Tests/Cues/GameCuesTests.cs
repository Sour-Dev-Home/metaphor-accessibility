using Metaphor.Core.Cues;

namespace Metaphor.Core.Tests.Cues;

/// <summary>The game's own cues handed to the features that hear them (#809).</summary>
[Trait("Category", "Unit")]
public sealed class GameCuesTests
{
    private sealed class Heard : IGameCueObserver
    {
        public List<int> Cues { get; } = [];

        public void Played(int cue) => Cues.Add(cue);
    }

    [Fact]
    public void AnObserverHearsEachCueWhileWanted()
    {
        var cues = new GameCues();
        var heard = new Heard();
        var on = true;
        cues.Observe(heard, () => on);

        cues.Played(4);
        on = false;
        cues.Played(2107);

        Assert.Equal([4], heard.Cues);
    }

    [Fact]
    public void AnyIsWhetherAnObserverWantsCues()
    {
        var cues = new GameCues();
        Assert.False(cues.Any);
        var on = false;
        cues.Observe(new Heard(), () => on);
        Assert.False(cues.Any);
        on = true;
        Assert.True(cues.Any);
    }
}
