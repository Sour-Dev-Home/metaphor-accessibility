using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Messages;

/// <summary>#1720: a message variable's slot as a number for a Royal Virtue rise's amount, and as the Debug log's
/// capture of it.</summary>
[Trait("Category", "Unit")]
public sealed class MessageVariablesTests
{
    private static byte[] Slot(int value, byte tag)
    {
        var slot = new byte[MessageVariables.Length];
        BitConverter.GetBytes(value).CopyTo(slot, 0);
        slot[0x20] = tag;
        return slot;
    }

    [Fact]
    public void ASerialIsReadUnderTag2Only()
    {
        Assert.Equal(0x43d, MessageVariables.Serial(Slot(0x43d, 2)));
        Assert.Null(MessageVariables.Serial(Slot(0x43d, 1)));
        Assert.Null(MessageVariables.Serial(Slot(0x43d, 0)));
        Assert.Null(MessageVariables.Serial(new byte[0x20]));
    }

    [Fact]
    public void AnIntSlotIsItsNumber()
    {
        Assert.Equal(3, MessageVariables.Number(Slot(3, 1)));
        Assert.Equal(-1, MessageVariables.Number(Slot(-1, 1)));
    }

    [Fact]
    public void ASerialOrStringSlotOrAShortReadIsNoNumber()
    {
        Assert.Null(MessageVariables.Number(Slot(0x1a6c, 2)));
        Assert.Null(MessageVariables.Number(Slot(3, 3)));
        Assert.Null(MessageVariables.Number(new byte[0x20]));
    }

    [Fact]
    public void TheLogNamesEachNonEmptySlotsValueAndTag()
    {
        Assert.Equal(" v4=0x3/1", MessageVariables.Describe(4, Slot(3, 1)));
        Assert.Equal(" v0=0x1a6c/2", MessageVariables.Describe(0, Slot(0x1a6c, 2)));
        Assert.Equal("", MessageVariables.Describe(1, Slot(0, 0)));
        Assert.Equal("", MessageVariables.Describe(1, []));
    }
}
