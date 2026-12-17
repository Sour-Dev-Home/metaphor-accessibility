using Metaphor.Composition;
using Metaphor.Core.Announcements;

namespace Metaphor.Settings.Tests;

/// <summary>The cooking quantity step's presses reach its speech as the mod composes it (#2124): the hook layer's port is
/// the step's focus, and a press it hands on is said while the setting is on.</summary>
[Trait("Category", "Unit")]
public sealed class CookingQuantityPortTests
{
    [Fact]
    public void TheHooksPortSaysEachPress()
    {
        var announcer = new RecordingAnnouncer();
        var composed = ModCompositionTests.Compose(
            announcer, settingsFile: "{ \"speech\": { \"cookingQuantity\": true } }");

        var port = ModPorts.Of(composed.Context).CookingQuantity;
        Assert.NotNull(port);
        port.Stepped(1234, 2, 5);

        Assert.Equal("How many to cook, 2, up to 5", announcer.Said[^1].Text);
    }
}
