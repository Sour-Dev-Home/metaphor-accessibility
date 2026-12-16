using Metaphor.Core.Input;

namespace Metaphor.Core.Tests.Input;

/// <summary>What a screen of the mod's own keeps as it closes (#2074): each button and key held then, until it is let go
/// on every pad, and nothing of a pad that went away.</summary>
[Trait("Category", "Unit")]
public sealed class HeldInputTests
{
    private const int A = 0x4000;
    private const int B = 0x2000;
    private const int W = 0x57;

    private readonly HeldInput held = new();

    [Fact]
    public void EachReadTellsWhatWentDown()
    {
        Assert.Equal(A, held.Pad(0, A));
        Assert.Equal(B, held.Pad(0, A | B));
        Assert.Equal([W], held.Keys([W]));
        Assert.Empty(held.Keys([W]));
    }

    [Fact]
    public void WhatIsHeldIsKeptUntilLetGo()
    {
        held.Pad(0, A);
        held.Keys([W]);

        held.KeepAll();

        held.Pad(0, A | B);
        Assert.Equal(B, held.Hand(A | B));
        held.Pad(0, 0);
        Assert.False(held.KeepsPad);
        Assert.Empty(held.Hand([W]));
        held.Keys([]);
        Assert.False(held.KeepsKeys);
    }

    // Steam Input's second pad (#225), at rest or a mirror of the first.
    [Fact]
    public void AnotherPadsReadLetsNothingGoAndAMirroredPressIsKeptToo()
    {
        held.Pad(0, B);
        held.KeepAll();

        held.Pad(1, 0);
        Assert.Equal(0, held.Hand(B));
        held.Pad(1, B);
        held.Pad(0, 0);
        Assert.Equal(0, held.Hand(B));
        held.Pad(1, 0);

        Assert.False(held.KeepsPad);
    }

    // docs/raw-sources/pad-read-return-session5-2026-11-17.md: up to 207 ms, the keyboard's with it.
    [Fact]
    public void AGapLetsNothingGoAndIsNoNewPressAfterwards()
    {
        held.Pad(0, B);
        held.Keys([W]);
        held.KeepAll();

        Assert.False(held.Unread(0, 0));
        Assert.False(held.Unread(0, 207));
        held.KeysUnread();
        Assert.Empty(held.Keys([]));

        Assert.Equal(0, held.Pad(0, B));
        Assert.Empty(held.Keys([W]));
        Assert.Equal(0, held.Hand(B));
        Assert.Empty(held.Hand([W]));
        Assert.False(held.Unread(0, 5000)); // a new gap, timed from its own start
    }

    [Fact]
    public void APadThatWentAwayHoldsNothing()
    {
        held.Pad(0, B);
        held.KeepAll();

        Assert.False(held.Unread(0, 5000));
        Assert.False(held.Unread(0, 5000 + HeldInput.GoneAfter - 1));
        Assert.True(held.KeepsPad);
        Assert.True(held.Unread(0, 5000 + HeldInput.GoneAfter));

        Assert.False(held.KeepsPad);
        Assert.Equal(B, held.Pad(0, B));
    }
}
