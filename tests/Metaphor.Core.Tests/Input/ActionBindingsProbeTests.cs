using Metaphor.Core.Input;

namespace Metaphor.Core.Tests.Input;

/// <summary>The Debug probe that settles which action a <c>&lt;PAD_ICON n&gt;</c> draws (#1229): each icon said logs
/// its number, with the live bindings when they changed since the last line.</summary>
[Trait("Category", "Unit")]
public sealed class ActionBindingsProbeTests
{
    private readonly List<string> lines = [];
    private IReadOnlyDictionary<int, ActionBinding>? bindings = new Dictionary<int, ActionBinding>
    {
        [81] = new(0x0800, 0, 0x50),
    };

    [Fact]
    public void TheFirstIconLogsTheBindings()
    {
        Probe().Seen("9");

        Assert.Equal(["pad-icon n=9 bindings=81=pad:0x0800(RB) mouse:0 key:0x50"], lines);
    }

    [Fact]
    public void UnchangedBindingsAreNotRepeated()
    {
        var probe = Probe();
        probe.Seen("9");
        probe.Seen("10");

        Assert.Equal("pad-icon n=10 bindings=same", lines[1]);
    }

    [Fact]
    public void ARemapLogsTheBindingsAgain()
    {
        var probe = Probe();
        probe.Seen("9");
        bindings = new Dictionary<int, ActionBinding> { [81] = new(0x0400, 0, 0x50) };
        probe.Seen("9");

        Assert.Equal("pad-icon n=9 bindings=81=pad:0x0400(LB) mouse:0 key:0x50", lines[1]);
    }

    [Fact]
    public void AnUnreadableMapSaysSo()
    {
        bindings = null;
        Probe().Seen("9");

        Assert.Equal(["pad-icon n=9 bindings=unreadable"], lines);
    }

    private ActionBindingsProbe Probe() => new(() => bindings, lines.Add);
}
