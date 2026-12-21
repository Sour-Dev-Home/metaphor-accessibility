using Metaphor.Composition;
using Metaphor.Core.Announcements;

namespace Metaphor.Settings.Tests;

/// <summary>The Special Experiments count's presses reach its speech as the mod composes it (#2124): the hook layer's
/// port is the count's focus, and a press it hands on is said only while the setting is on.</summary>
[Trait("Category", "Unit")]
public sealed class ExperimentCountPortTests
{
    [Theory]
    [InlineData(true, new[] { "How many to make, 2, up to 5" })]
    [InlineData(false, new string[0])]
    public void TheHooksPortSaysEachPressWhileTheSettingIsOn(bool on, string[] said)
    {
        var announcer = new RecordingAnnouncer();
        var composed = ModCompositionTests.Compose(
            announcer, settingsFile: "{ \"speech\": { \"specialExperiments\": " + (on ? "true" : "false") + " } }");

        var port = ModPorts.Of(composed.Context).ExperimentCount;
        Assert.NotNull(port);
        var before = announcer.Said.Count;
        port.Stepped(1234, 2, 5);

        Assert.Equal(said, announcer.Said.Skip(before).Select(line => line.Text));
    }
}
