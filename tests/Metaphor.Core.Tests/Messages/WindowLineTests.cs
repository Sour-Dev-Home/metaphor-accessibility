using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Messages;

/// <summary>The state of the line the message window holds (#1759,
/// docs/findings/early-line-request-is-deferred-static.md).</summary>
[Trait("Category", "Unit")]
public sealed class WindowLineTests
{
    [Theory]
    [InlineData(1, 0, -1, true)]
    [InlineData(2, 2, -1, true)]
    [InlineData(0, 1, -1, true)]
    [InlineData(1, 0, 3, false)]
    [InlineData(1, 0, 0, false)]
    [InlineData(0, 0, -1, false)]
    public void ALineIsStillUpUntilItStartsToClose(int state, int choice, int closing, bool up)
    {
        var line = new byte[WindowLine.Length];
        BitConverter.TryWriteBytes(line.AsSpan(0x48), state);
        BitConverter.TryWriteBytes(line.AsSpan(0x78), choice);
        BitConverter.TryWriteBytes(line.AsSpan(0x68), closing);

        var read = WindowLine.From(line);

        Assert.Equal(new WindowLine(state, choice, closing), read);
        Assert.Equal(up, read.StillUp);
    }
}
