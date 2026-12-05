using System.Buffers.Binary;

namespace Metaphor.Core;

/// <summary>Where the field reward stack's probe (#544) starts and what it reads, game build 548ddc95…, Steam build
/// 18330018, Ghidra 12.2 (docs/findings/new-entry-notice-vf5-probe-silent.md): <c>FieldRewardBgLayout::vf20</c>
/// (<c>0xc7d480</c>) plays open animation <c>0xc40</c>, and <c>FieldRewardLayout::vf20</c> (<c>0xc7d4d0</c>) opens a
/// part at its own <c>+0x30</c>. In the 2026-12-05 session the object at the background part's <c>-0x30</c> had no
/// class every time, so the probe no longer assumes that offset: it looks back from the part for the stack's vtable
/// (<see cref="StackVtableRva"/>). Where the stack sits is <c>[NEEDS VERIFICATION]</c>.</summary>
public static class RewardStackLayout
{
    /// <summary>The background part's class, as the layout hook names it.</summary>
    public const string PartClass = "FieldRewardBgLayout@ui@app";

    /// <summary>The part's open animation, 3136.</summary>
    public const int OpenAnimation = 0xc40;

    /// <summary>The stack's class, checked before its memory is read.</summary>
    public const string StackClass = "FieldRewardLayout@ui@app";

    /// <summary>The stack's vtable, <c>.?AVFieldRewardLayout@ui@app@@</c> (Ghidra <c>vtable app::ui::FieldRewardLayout</c>).
    /// </summary>
    public const long StackVtableRva = 0x21a8600;

    /// <summary>Bytes read from the stack: past its last part (<c>+0x2c350</c>) by more than the <c>+0x6bf8</c> field
    /// <c>StackLine::vf20</c> (<c>0xc7d9d0</c>) reads. The stack's real size is <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int Length = 0x34000;

    /// <summary>How many bytes before the part the probe looks for the stack: no more than it reads, so a match
    /// further back, which can't hold the part, is never taken.</summary>
    public const int SearchWindow = Length;

    /// <summary>Scans after the open, the first at once: the stack opens with the field's other layouts, and the
    /// notice shows about 2 s later for about 3 s (#544, 2026-11-22), so one scan at the open misses it.</summary>
    public const int ScanCount = 11;

    /// <summary>The time between scans.</summary>
    public const int ScanIntervalMilliseconds = 1000;

    /// <summary>True when the layout hook's call is the reward stack opening.</summary>
    public static bool Opens(string? layoutClass, int? animation) =>
        layoutClass == PartClass && animation == OpenAnimation;

    /// <summary>The address of the nearest 8-byte-aligned qword in <paramref name="before"/> (copied from
    /// <paramref name="start"/>, ending at the part) that holds <paramref name="vtable"/>, or null.</summary>
    public static long? FindStack(ReadOnlySpan<byte> before, long start, long vtable)
    {
        var first = (int)((8 - (start & 7)) & 7);
        var last = first + ((before.Length - 8 - first) & ~7);
        for (var at = last; at >= first; at -= 8)
        {
            if (BinaryPrimitives.ReadInt64LittleEndian(before[at..]) == vtable)
            {
                return start + at;
            }
        }
        return null;
    }

    /// <summary>The strings in <paramref name="now"/> that <paramref name="previous"/> doesn't hold at the same offset.
    /// </summary>
    public static IReadOnlyList<(int Offset, string Text)> Changed(
        IReadOnlyList<(int Offset, string Text)> previous, IReadOnlyList<(int Offset, string Text)> now)
    {
        var seen = previous.ToHashSet();
        return now.Where(found => !seen.Contains(found)).ToList();
    }
}
