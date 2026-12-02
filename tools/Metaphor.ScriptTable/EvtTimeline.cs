using System.Buffers.Binary;

namespace Metaphor.ScriptTable;

/// <summary>One <c>Msg_</c> command of a scene's timeline: its start frame and the line index it shows.</summary>
public readonly record struct TimedLine(int StartFrame, int LineIndex);

/// <summary>Reads the message lines of an in-engine scene's <c>.EVT</c> timeline (#1015), in the layout of
/// docs/findings/event-and-scene-data-static.md (game build 548ddc95…, Steam build 18330018): magic <c>EVT\0</c>, the
/// command count, offset and record size at <c>+0x40</c>/<c>+0x44</c>/<c>+0x48</c>; each command's code at <c>+0x00</c>,
/// start frame at <c>+0x10</c>, data offset (from the file's start) and size at <c>+0x18</c>/<c>+0x1C</c>; a
/// <c>Msg_</c>'s line index is the 16-bit word at data <c>+0x04</c>. What a frame is in seconds is
/// <c>[NEEDS VERIFICATION]</c>, so frames stay frames.</summary>
public static class EvtTimeline
{
    private const int HeaderSize = 0x50;
    private const int MinCommandSize = 0x20;

    /// <summary>The <c>Msg_</c> lines in start-frame order (the file's order among equal frames), or null when the
    /// bytes aren't an EVT this reads or a command points outside the file.</summary>
    public static IReadOnlyList<TimedLine>? MessageLines(ReadOnlySpan<byte> evt)
    {
        if (evt.Length < HeaderSize || !evt.StartsWith("EVT\0"u8))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadInt32LittleEndian(evt[0x40..]);
        var offset = BinaryPrimitives.ReadInt32LittleEndian(evt[0x44..]);
        var size = BinaryPrimitives.ReadInt32LittleEndian(evt[0x48..]);
        if (count < 0 || offset < HeaderSize || size < MinCommandSize || (long)offset + (long)count * size > evt.Length)
        {
            return null;
        }
        var lines = new List<TimedLine>();
        for (var i = 0; i < count; i++)
        {
            var command = evt.Slice(offset + i * size, size);
            if (!command.StartsWith("Msg_"u8))
            {
                continue;
            }
            var frame = BinaryPrimitives.ReadInt32LittleEndian(command[0x10..]);
            var dataAt = BinaryPrimitives.ReadInt32LittleEndian(command[0x18..]);
            var dataSize = BinaryPrimitives.ReadInt32LittleEndian(command[0x1c..]);
            if (dataAt < 0 || dataSize < 6 || (long)dataAt + dataSize > evt.Length)
            {
                return null;
            }
            lines.Add(new(frame, BinaryPrimitives.ReadUInt16LittleEndian(evt[(dataAt + 4)..])));
        }
        // OrderBy is stable, so equal frames keep the file's order.
        return [.. lines.OrderBy(line => line.StartFrame)];
    }
}
