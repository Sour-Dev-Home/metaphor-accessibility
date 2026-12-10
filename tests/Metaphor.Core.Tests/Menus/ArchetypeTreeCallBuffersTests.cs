using Metaphor.Hooks;

namespace Metaphor.Core.Tests.Menus;

// The buffers the Archetype Tree hook hands the game's node position getter and cursor move (#1798):
// src/Metaphor.Hooks/ArchetypeTreeCallBuffers.cs, compiled into this project by its project file. Widths from
// docs/findings/archetype-tree-cursor-jump-static.md (game build 548ddc95…, Steam 18330018).
public class ArchetypeTreeCallBuffersTests
{
    // Each buffer is at least four times the widest access through it, and never under 64 bytes.
    private const int Margin = 4;

    [Fact]
    public void BufferCoversTheGetterStoreWithMargin()
    {
        Assert.Equal(8, ArchetypeTreeCallBuffers.NodePositionStoreBytes);
        Assert.True(ArchetypeTreeCallBuffers.Bytes >= ArchetypeTreeCallBuffers.NodePositionStoreBytes * Margin);
    }

    [Fact]
    public void BufferCoversTheMoveReadWithMargin()
    {
        Assert.Equal(8, ArchetypeTreeCallBuffers.MoveCursorReadBytes);
        Assert.True(ArchetypeTreeCallBuffers.Bytes >= ArchetypeTreeCallBuffers.MoveCursorReadBytes * Margin);
    }

    // #933: the study cost reads the class ID the hook pins.
    [Fact]
    public void BufferCoversTheStudyCostReadWithMargin()
    {
        Assert.Equal(4, ArchetypeTreeCallBuffers.StudyCostReadBytes);
        Assert.True(ArchetypeTreeCallBuffers.Ints * sizeof(int) >= ArchetypeTreeCallBuffers.StudyCostReadBytes * Margin);
    }

    [Fact]
    public void BuffersAre64BytesOfFloats()
    {
        Assert.True(ArchetypeTreeCallBuffers.Bytes >= 64);
        Assert.Equal(ArchetypeTreeCallBuffers.Bytes, ArchetypeTreeCallBuffers.Floats * sizeof(float));
        Assert.Equal(ArchetypeTreeCallBuffers.Bytes, ArchetypeTreeCallBuffers.Ints * sizeof(int));
    }

    // Only floats the getter writes are read back, never ones the mod's array merely holds.
    [Fact]
    public void OnlyTheStoredFloatsAreRead()
    {
        Assert.True(ArchetypeTreeCallBuffers.FloatsRead * sizeof(float) <= ArchetypeTreeCallBuffers.NodePositionStoreBytes);
    }
}
