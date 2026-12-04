namespace Metaphor.Hooks;

// What WindowsKeyNames hands GetKeyNameTextW for a virtual-key code and the scan code MapVirtualKeyW
// (MAPVK_VK_TO_VSC_EX) gave it (#589, #1538). Plain C# with no Windows types, so Core's tests compile it in.

/// <summary>The <c>lParam</c> for <c>GetKeyNameTextW</c>: the scan code in bits 16-23, the extended-key flag in bit 24.
/// <c>MapVirtualKeyW</c> marks an extended scan code with 0xe0 in its high byte, but on Windows 11 (10.0.26200) it
/// returns the arrows, Home, End, Page Up, Page Down, Insert and Delete without it, so they were named as the numpad
/// keys ("Num 8" for Up), and Num Lock as Pause (docs/raw-sources/mapvirtualkey-extended-keys-2026-12-04.md). Those
/// codes always get the flag: Microsoft lists the navigation keys as extended keys, and Num Lock is named only with
/// it.</summary>
internal static class KeyNameScanCodes
{
    private const uint ExtendedPrefix = 0xE000;
    private const uint ExtendedPrefixPause = 0xE100;
    private const int ScanCodeShift = 16;
    private const int ExtendedFlag = 1 << 24;

    // VK_PRIOR, VK_NEXT, VK_END, VK_HOME, VK_LEFT, VK_UP, VK_RIGHT, VK_DOWN, VK_INSERT, VK_DELETE, VK_NUMLOCK.
    private static readonly HashSet<int> AlwaysExtended = [0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E, 0x90];

    /// <summary>The <c>lParam</c> naming <paramref name="virtualKey"/> by <paramref name="scan"/>, or null when there is
    /// no scan code, or it is Pause's 0xe1 sequence, which has no single scan code <c>GetKeyNameTextW</c> names (its low
    /// byte is Ctrl's).</summary>
    public static int? LParam(int virtualKey, uint scan)
    {
        if (scan == 0)
        {
            return null;
        }
        var prefix = scan & 0xFF00;
        if (prefix == ExtendedPrefixPause)
        {
            return null;
        }
        var extended = prefix == ExtendedPrefix || AlwaysExtended.Contains(virtualKey);
        return (int)((scan & 0xFF) << ScanCodeShift) | (extended ? ExtendedFlag : 0);
    }
}
