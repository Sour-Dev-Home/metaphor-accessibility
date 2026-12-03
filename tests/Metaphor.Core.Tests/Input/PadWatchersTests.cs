using Metaphor.Core.Input;

namespace Metaphor.Core.Tests.Input;

/// <summary>The pad read fan-out (#218): the hook takes one watcher, so each read reaches every watcher, in order.</summary>
[Trait("Category", "Unit")]
public sealed class PadWatchersTests
{
    [Fact]
    public void EachReadReachesEveryWatcherInOrder()
    {
        var seen = new List<string>();
        var watchers = new PadWatchers(new Watcher("a", seen), new Watcher("b", seen));

        watchers.Pad(1, 0x1000, made: true);

        Assert.Equal(["a 1 4096 True", "b 1 4096 True"], seen);
    }

    private sealed class Watcher(string name, List<string> seen) : IPadWatcher
    {
        public void Pad(int pad, int buttons, bool made) => seen.Add($"{name} {pad} {buttons} {made}");
    }
}
