using System.Buffers.Binary;

namespace Metaphor.Core.Battle;

/// <summary>A word on a thread's stack that points at or into one of the battle's enemy records (#253): the record's
/// index in the list, the word's offset from the start of the stack read, and how far into the record it points.
/// </summary>
public readonly record struct StackUnit(int Index, int StackOffset, int Into);

/// <summary>Which enemy records the thread fetching an enemy's name holds on its stack (#253). On build 548ddc95… the
/// target's name fetch comes from code in <c>.text1</c> that isn't read, and the name serial is shared by same-named
/// enemies (docs/findings/battle-target-unit-on-the-name-fetch-stack.md). The game's code calling the fetch may hold the
/// targeted unit in a saved register or a local, so the nearest record on the stack is the candidate target;
/// <c>[NEEDS VERIFICATION]</c> by ear. The hook layer reads its own thread's stack; this only searches the bytes.
/// </summary>
public static class StackUnits
{
    /// <summary>The most words <see cref="Find"/> gives.</summary>
    public const int MaxFound = 8;

    /// <summary>The bytes of a record a word may point into: the party unit's length (<c>0x16A8</c>); that an
    /// enemy's is as long is <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int RecordBytes = 0x16A8;

    /// <summary>Each aligned 8-byte word of <paramref name="stack"/>, nearest the read's start first, that points at or
    /// into a non-zero entry of <paramref name="records"/>, at most <see cref="MaxFound"/>.</summary>
    public static IReadOnlyList<StackUnit> Find(ReadOnlySpan<byte> stack, IReadOnlyList<long> records, int recordBytes)
    {
        ArgumentNullException.ThrowIfNull(records);
        if (records.Count == 0)
        {
            return [];
        }
        var found = new List<StackUnit>();
        for (var at = 0; at + 8 <= stack.Length && found.Count < MaxFound; at += 8)
        {
            var word = BinaryPrimitives.ReadInt64LittleEndian(stack[at..]);
            if (word == 0)
            {
                continue;
            }
            // The record the word points nearest the start of, should records lie closer than recordBytes apart.
            StackUnit? best = null;
            for (var index = 0; index < records.Count; index++)
            {
                var into = word - records[index];
                if (records[index] != 0 && into >= 0 && into < recordBytes && (best is null || into < best.Value.Into))
                {
                    best = new StackUnit(index, at, (int)into);
                }
            }
            if (best is { } unit)
            {
                found.Add(unit);
            }
        }
        return found;
    }
}
