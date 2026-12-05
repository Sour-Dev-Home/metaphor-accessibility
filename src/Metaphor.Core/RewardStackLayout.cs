namespace Metaphor.Core;

/// <summary>Where the field reward stack's probe (#544) starts and what it reads, game build 548ddc95…, Steam build
/// 18330018, Ghidra 12.2 (docs/findings/new-entry-notice-vf5-probe-silent.md): <c>FieldRewardBgLayout::vf20</c>
/// (<c>0xc7d480</c>) plays open animation <c>0xc40</c>, and <c>FieldRewardLayout::vf20</c> (<c>0xc7d4d0</c>) opens that
/// part at its own <c>+0x30</c> and other parts at <c>+0x22580</c> and <c>+0x2c350</c>. That the background part is
/// the one at <c>+0x30</c> is <c>[NEEDS VERIFICATION]</c>; the probe checks the stack's class first.</summary>
public static class RewardStackLayout
{
    /// <summary>The background part's class, as the layout hook names it.</summary>
    public const string PartClass = "FieldRewardBgLayout@ui@app";

    /// <summary>The part's open animation, 3136.</summary>
    public const int OpenAnimation = 0xc40;

    /// <summary>The stack's class, checked before its memory is read.</summary>
    public const string StackClass = "FieldRewardLayout@ui@app";

    /// <summary>The background part's offset in the stack.</summary>
    public const int PartOffset = 0x30;

    /// <summary>Bytes read from the stack: past its last part (<c>+0x2c350</c>) by more than the <c>+0x6bf8</c> field
    /// <c>StackLine::vf20</c> (<c>0xc7d9d0</c>) reads. The stack's real size is <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int Length = 0x34000;

    /// <summary>True when the layout hook's call is the reward stack opening.</summary>
    public static bool Opens(string? layoutClass, int? animation) =>
        layoutClass == PartClass && animation == OpenAnimation;

    /// <summary>The stack that owns the background part at <paramref name="part"/>.</summary>
    public static long StackOf(long part) => part - PartOffset;
}
