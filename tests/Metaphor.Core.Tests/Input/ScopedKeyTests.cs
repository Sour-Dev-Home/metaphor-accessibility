using Metaphor.Core.Input;

namespace Metaphor.Core.Tests.Input;

/// <summary>A key that acts only in a scope (#631, moved to Core by #722): pressed alone in it, it acts and is hidden;
/// whether the scope is on is asked once, at the press, and holds until every source lets go.</summary>
[Trait("Category", "Unit")]
public sealed class ScopedKeyTests
{
    private const int Lb = 0x400;
    private const int Up = 0x10;
    private const int KeyC = 0x43;

    private bool inScope = true;
    private int asked;
    private int pressed;

    private ScopedKey Key(int buttons = 0, int key = KeyC, Func<int>? hide = null) =>
        new(() => buttons, () => key, () =>
        {
            asked++;
            return inScope;
        }, () => pressed++, hide);

    [Fact]
    public void InScopeTheKeyAloneActsOnceAndIsHidden()
    {
        var key = Key();

        Assert.Empty(key.Keys([KeyC]));
        Assert.Empty(key.Keys([KeyC]));
        Assert.Equal(1, pressed);
    }

    [Fact]
    public void OutOfScopeItReachesTheGameAndTheScopeIsAskedOnlyAtThePress()
    {
        inScope = false;
        var key = Key();

        Assert.Equal([KeyC], key.Keys([KeyC]));
        inScope = true;
        Assert.Equal([KeyC], key.Keys([KeyC]));

        Assert.Equal(0, pressed);
        Assert.Equal(1, asked);
    }

    [Fact]
    public void OnAPadItHidesOnlyTheButtonsNamedAndAChordWithMoreIsNoPress()
    {
        var key = Key(buttons: Lb | Up, key: 0, hide: () => Up);

        Assert.Equal(Lb | Up | 0x1, key.Pad(0, Lb | Up | 0x1, made: true));
        Assert.Equal(0, pressed);
        Assert.Equal(Lb, key.Pad(0, Lb | Up, made: true));
        Assert.Equal(1, pressed);
    }

    [Fact]
    public void AReadNotMadeIsHandedBackAndNeverActs()
    {
        var key = Key(buttons: Lb);

        Assert.Equal(Lb, key.Pad(0, Lb, made: false));
        Assert.Equal(0, pressed);
    }
}
