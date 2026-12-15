using System.Buffers.Binary;
using System.Globalization;

namespace Metaphor.Core.Messages;

/// <summary>The message manager's five message variables, the <c>&lt;V n&gt;</c> tags, read as numbers (#1720). A slot
/// is 0x28 bytes, its first <c>u32</c> a value and its byte at <c>+0x20</c> the tag, 1 for an int
/// (docs/findings/battle-banner-name-variable-static.md, build 548ddc95…, Steam build 18330018). That a Royal Virtue
/// rise's amount is a tag 1 int in the slot its line names is <c>[NEEDS VERIFICATION]</c>: no session has logged a
/// rise, so dev mode logs each slot with the shown line (<see cref="Describe"/>).</summary>
public static class MessageVariables
{
    /// <summary>How many slots there are.</summary>
    public const int Count = 5;

    /// <summary>A whole slot's length.</summary>
    public const int Length = 0x28;

    private const int TagAt = 0x20;
    private const byte IntTag = 1;
    private const byte SerialTag = 2;

    /// <summary>The int a whole slot holds under tag 1; null for any other tag or a short read.</summary>
    public static int? Number(ReadOnlySpan<byte> slot) =>
        slot.Length >= Length && slot[TagAt] == IntTag ? BinaryPrimitives.ReadInt32LittleEndian(slot) : null;

    /// <summary>The message serial a whole slot holds under tag 2; null for any other tag or a short read (#1974).
    /// </summary>
    public static int? Serial(ReadOnlySpan<byte> slot) =>
        slot.Length >= Length && slot[TagAt] == SerialTag ? BinaryPrimitives.ReadInt32LittleEndian(slot) : null;

    /// <summary>A slot for the log: " v2=0x3/1" (its first <c>u32</c> and its tag), or nothing for an empty slot (all
    /// zero up to the tag) or a short read.</summary>
    public static string Describe(int index, ReadOnlySpan<byte> slot)
    {
        if (slot.Length < Length || (slot[TagAt] == 0 && BinaryPrimitives.ReadUInt32LittleEndian(slot) == 0))
        {
            return "";
        }
        return string.Create(CultureInfo.InvariantCulture,
            $" v{index}=0x{BinaryPrimitives.ReadUInt32LittleEndian(slot):x}/{slot[TagAt]}");
    }
}
