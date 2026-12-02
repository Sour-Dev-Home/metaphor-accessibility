using Metaphor.Core.Input;

namespace Metaphor.Core.Tests.Input;

/// <summary>A button icon draws the current button of the action whose default it is (#1229).</summary>
[Trait("Category", "Unit")]
public sealed class PadIconButtonsTests
{
    private const int Lb = 0x0400;
    private const int Rb = 0x0800;

    // Lock On is input action 48 (default LB); 73 is the Field local map (default RB).
    private static Dictionary<int, ActionBinding> Defaults() => new()
    {
        [9] = new(Lb, 0, 0),
        [37] = new(Lb, 0, 0),
        [48] = new(Lb, 0, 0),
        [60] = new(Lb, 0, 0),
        [84] = new(Lb, 0, 0),
        [73] = new(Rb, 0, 0),
        [81] = new(Rb, 0, 0),
    };

    [Fact]
    public void DefaultBindingsSayTheDefaultButton()
    {
        Assert.Equal(Lb, PadIconButtons.Current(Lb, Defaults()));
    }

    [Fact]
    public void ARebindOfOneActionSaysItsCurrentButton()
    {
        var live = Defaults();
        live[48] = new ActionBinding(Rb, 0, 0);

        Assert.Equal(Rb, PadIconButtons.Current(Lb, live));
    }

    [Fact]
    public void ASwapIsReadFromTheActionsWhoseDefaultTheIconNames()
    {
        var live = Defaults();
        live[48] = new ActionBinding(Rb, 0, 0);
        live[73] = new ActionBinding(Lb, 0, 0);

        Assert.Equal(Rb, PadIconButtons.Current(Lb, live));
        Assert.Equal(Lb, PadIconButtons.Current(Rb, live));
    }

    [Fact]
    public void AnUnreadableMapFallsBackToTheDefault()
    {
        Assert.Equal(Lb, PadIconButtons.Current(Lb, null));
    }

    [Fact]
    public void ActionsMissingFromTheMapAreIgnored()
    {
        Assert.Equal(Lb, PadIconButtons.Current(Lb, new Dictionary<int, ActionBinding>()));
    }

    [Fact]
    public void SeveralActionsReboundToDifferentButtonsStayOnTheDefault()
    {
        var live = Defaults();
        live[48] = new ActionBinding(Rb, 0, 0);
        live[9] = new ActionBinding(0x1000, 0, 0);

        Assert.Equal(Lb, PadIconButtons.Current(Lb, live));
    }

    [Fact]
    public void SeveralActionsReboundToTheSameButtonSayThatButton()
    {
        var live = Defaults();
        live[48] = new ActionBinding(Rb, 0, 0);
        live[9] = new ActionBinding(Rb, 0, 0);

        Assert.Equal(Rb, PadIconButtons.Current(Lb, live));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    [InlineData(0x0c00)]
    public void ARebindToNoSayableButtonStaysOnTheDefault(int pad)
    {
        var live = Defaults();
        live[48] = new ActionBinding(pad, 0, 0);

        Assert.Equal(Lb, PadIconButtons.Current(Lb, live));
    }

    [Fact]
    public void AMaskThatIsNoDefaultButtonIsReturnedAsIs()
    {
        Assert.Equal(0x1234, PadIconButtons.Current(0x1234, Defaults()));
    }
}
