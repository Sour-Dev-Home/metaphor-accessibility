using System.Buffers.Binary;
using System.Text;

namespace Metaphor.ScriptTable;

/// <summary>One <c>Msg_</c> command of a scene's timeline: its start frame and the line index it shows.</summary>
public readonly record struct TimedLine(int StartFrame, int LineIndex);

/// <summary>One command of a scene's timeline: its place in the file (from 0), four-letter code, object id, start frame
/// and duration in frames, and for a <c>Msg_</c> the line index it shows (null for any other code).</summary>
public readonly record struct EvtCommand(int Index, string Code, int ObjectId, int StartFrame, int Duration, int? Line);

/// <summary>An EVT's length in frames (<c>+0x1C</c>) and frame rate (the low 16 bits of <c>+0x20</c>).</summary>
public readonly record struct EvtHeader(int Frames, int FrameRate);

/// <summary>One object of a scene: its id, type (<c>0x01000101</c> a character) and resource ids.</summary>
public readonly record struct EvtObject(int Id, int Type, int Resource, int ResourceSub, int ResourceMinor);

/// <summary>One <c>CSD_</c> camera set (docs/findings/csd-camera-set-static.md): start frame, flag word, position,
/// yaw, pitch and roll in degrees, vertical field of view in degrees, focal length and film height in millimetres.
/// </summary>
public readonly record struct EvtCamera(
    int StartFrame, int Flags, float X, float Y, float Z, float Yaw, float Pitch, float Roll, float Fov, float FocalLength,
    float FilmHeight);

/// <summary>Reads the commands of an in-engine scene's <c>.EVT</c> timeline (#1015, #1016), in the layout of
/// docs/findings/event-and-scene-data-static.md (game build 548ddc95…, Steam build 18330018): magic <c>EVT\0</c>, the
/// command count, offset and record size at <c>+0x40</c>/<c>+0x44</c>/<c>+0x48</c>; each command's code at <c>+0x00</c>,
/// object id at <c>+0x08</c>, start frame at <c>+0x10</c>, duration at <c>+0x14</c>, data offset (from the file's start)
/// and size at <c>+0x18</c>/<c>+0x1C</c>; a <c>Msg_</c>'s line index is the 16-bit word at data <c>+0x04</c>. What a
/// frame is in seconds is <c>[NEEDS VERIFICATION]</c>, so frames stay frames.</summary>
public static class EvtTimeline
{
    private const int HeaderSize = 0x50;
    private const int MinCommandSize = 0x20;

    /// <summary>The <c>Msg_</c> lines in start-frame order (the file's order among equal frames), or null when
    /// <see cref="Commands"/> is.</summary>
    public static IReadOnlyList<TimedLine>? MessageLines(ReadOnlySpan<byte> evt) =>
        Commands(evt) is { } commands
            ? [.. commands.Where(c => c.Line is not null).Select(c => new TimedLine(c.StartFrame, c.Line!.Value))]
            : null;

    /// <summary>Every command in start-frame order (the file's order among equal frames), or null when the bytes
    /// aren't an EVT this reads or a <c>Msg_</c>'s data lies outside the file.</summary>
    public static IReadOnlyList<EvtCommand>? Commands(ReadOnlySpan<byte> evt)
    {
        if (Table(evt, 0x40, MinCommandSize) is not { Count: var count, Offset: var offset, Size: var size })
        {
            return null;
        }
        var commands = new List<EvtCommand>();
        for (var i = 0; i < count; i++)
        {
            var command = evt.Slice(offset + i * size, size);
            int? line = null;
            if (command.StartsWith("Msg_"u8))
            {
                var dataAt = BinaryPrimitives.ReadInt32LittleEndian(command[0x18..]);
                var dataSize = BinaryPrimitives.ReadInt32LittleEndian(command[0x1c..]);
                if (dataAt < 0 || dataSize < 6 || (long)dataAt + dataSize > evt.Length)
                {
                    return null;
                }
                line = BinaryPrimitives.ReadUInt16LittleEndian(evt[(dataAt + 4)..]);
            }
            commands.Add(new(
                i, Encoding.ASCII.GetString(command[..4]), BinaryPrimitives.ReadInt32LittleEndian(command[0x08..]),
                BinaryPrimitives.ReadInt32LittleEndian(command[0x10..]), BinaryPrimitives.ReadInt32LittleEndian(command[0x14..]),
                line));
        }
        // OrderBy is stable, so equal frames keep the file's order.
        return [.. commands.OrderBy(c => c.StartFrame)];
    }

    /// <summary>The choices the timeline puts up (#1946): each <c>Msg_</c> whose data word <c>+0x00</c> has bit
    /// <c>0x2</c> set, as its prompt's line index (<c>+0x04</c>) and its choice's (the 16-bit word at <c>+0x08</c>), in
    /// file order (docs/findings/choice-catalogue.md). Null when <see cref="Commands"/> is, or a choice's data is too
    /// short.</summary>
    public static IReadOnlyList<(int Prompt, int Choice)>? ChoiceLines(ReadOnlySpan<byte> evt)
    {
        if (Commands(evt) is null || Table(evt, 0x40, MinCommandSize) is not { Count: var count, Offset: var offset, Size: var size })
        {
            return null;
        }
        var choices = new List<(int, int)>();
        for (var i = 0; i < count; i++)
        {
            var command = evt.Slice(offset + i * size, size);
            if (!command.StartsWith("Msg_"u8))
            {
                continue;
            }
            var dataAt = BinaryPrimitives.ReadInt32LittleEndian(command[0x18..]);
            var dataSize = BinaryPrimitives.ReadInt32LittleEndian(command[0x1c..]);
            if ((BinaryPrimitives.ReadInt32LittleEndian(evt[dataAt..]) & 0x2) == 0)
            {
                continue;
            }
            if (dataSize < 0x0a)
            {
                return null;
            }
            choices.Add((BinaryPrimitives.ReadUInt16LittleEndian(evt[(dataAt + 4)..]),
                BinaryPrimitives.ReadUInt16LittleEndian(evt[(dataAt + 8)..])));
        }
        return choices;
    }

    /// <summary>The scene's length and frame rate, or null when the bytes aren't an EVT this reads. The upper half of
    /// <c>+0x20</c> is non-zero in some files and isn't part of the rate (the finding's step 6).</summary>
    public static EvtHeader? Header(ReadOnlySpan<byte> evt) =>
        evt.Length < HeaderSize || !evt.StartsWith("EVT\0"u8)
            ? null
            : new EvtHeader(BinaryPrimitives.ReadInt32LittleEndian(evt[0x1c..]), BinaryPrimitives.ReadUInt16LittleEndian(evt[0x20..]));

    /// <summary>Every object in the file's order (count, offset and record size at <c>+0x30</c>/<c>+0x34</c>/
    /// <c>+0x38</c>; id <c>+0x00</c>, type <c>+0x04</c>, resource <c>+0x10</c>, its sub and minor ids the 16-bit words
    /// at <c>+0x14</c>/<c>+0x16</c>), or null when the bytes aren't an EVT this reads.</summary>
    public static IReadOnlyList<EvtObject>? Objects(ReadOnlySpan<byte> evt)
    {
        if (Table(evt, 0x30, MinObjectSize) is not { Count: var count, Offset: var offset, Size: var size })
        {
            return null;
        }
        var objects = new List<EvtObject>(count);
        for (var i = 0; i < count; i++)
        {
            var o = evt.Slice(offset + i * size, size);
            objects.Add(new(
                BinaryPrimitives.ReadInt32LittleEndian(o), BinaryPrimitives.ReadInt32LittleEndian(o[0x04..]),
                BinaryPrimitives.ReadInt32LittleEndian(o[0x10..]), BinaryPrimitives.ReadInt16LittleEndian(o[0x14..]),
                BinaryPrimitives.ReadInt16LittleEndian(o[0x16..])));
        }
        return objects;
    }

    /// <summary>Every <c>CSD_</c> camera set in start-frame order, or null when the bytes aren't an EVT this reads or
    /// a <c>CSD_</c>'s data is shorter than its fields or lies outside the file. The layout is
    /// docs/findings/csd-camera-set-static.md's: flag word <c>+0x00</c>, position <c>+0x04</c>..<c>+0x0C</c>, yaw,
    /// pitch, roll <c>+0x10</c>..<c>+0x18</c>, field of view <c>+0x1C</c>, focal length <c>+0x20</c>, film height
    /// <c>+0x24</c>. The field order is EvtTool's P5 one (tge-was-taken/EvtTool, commit 92c539ba,
    /// <c>src/EvtTool/Commands/CsdCommandData.cs</c>, no licence file: layout facts only, no code copied; CREDITS.md),
    /// checked against Metaphor's files in that finding.</summary>
    public static IReadOnlyList<EvtCamera>? Cameras(ReadOnlySpan<byte> evt)
    {
        if (Table(evt, 0x40, MinCommandSize) is not { Count: var count, Offset: var offset, Size: var size })
        {
            return null;
        }
        var cameras = new List<EvtCamera>();
        for (var i = 0; i < count; i++)
        {
            var command = evt.Slice(offset + i * size, size);
            if (!command.StartsWith("CSD_"u8))
            {
                continue;
            }
            var dataAt = BinaryPrimitives.ReadInt32LittleEndian(command[0x18..]);
            var dataSize = BinaryPrimitives.ReadInt32LittleEndian(command[0x1c..]);
            if (dataAt < 0 || dataSize < CameraFieldsSize || (long)dataAt + dataSize > evt.Length)
            {
                return null;
            }
            var d = evt.Slice(dataAt, CameraFieldsSize);
            cameras.Add(new(
                BinaryPrimitives.ReadInt32LittleEndian(command[0x10..]), BinaryPrimitives.ReadInt32LittleEndian(d),
                Float(d, 0x04), Float(d, 0x08), Float(d, 0x0c), Float(d, 0x10), Float(d, 0x14), Float(d, 0x18),
                Float(d, 0x1c), Float(d, 0x20), Float(d, 0x24)));
        }
        return [.. cameras.OrderBy(c => c.StartFrame)];
    }

    private static float Float(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadSingleLittleEndian(data[at..]);

    private const int MinObjectSize = 0x18;

    // The camera fields read: the flag word through the film height.
    private const int CameraFieldsSize = 0x28;

    // A table's count, offset and record size at header +at, when the magic is there and the table lies in the file.
    private static (int Count, int Offset, int Size)? Table(ReadOnlySpan<byte> evt, int at, int minSize)
    {
        if (evt.Length < HeaderSize || !evt.StartsWith("EVT\0"u8))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadInt32LittleEndian(evt[at..]);
        var offset = BinaryPrimitives.ReadInt32LittleEndian(evt[(at + 4)..]);
        var size = BinaryPrimitives.ReadInt32LittleEndian(evt[(at + 8)..]);
        return count < 0 || offset < HeaderSize || size < minSize || (long)offset + (long)count * size > evt.Length
            ? null
            : (count, offset, size);
    }
}
