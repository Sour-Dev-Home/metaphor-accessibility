using System.Runtime.InteropServices;

namespace Metaphor.Hooks;

/// <summary>Names a key by its Windows virtual-key code for the player's keyboard layout (#589), as Windows names it:
/// the code to its scan code (<c>MapVirtualKeyW</c>, <c>MAPVK_VK_TO_VSC_EX</c>), then the scan code to the key's name
/// (<c>GetKeyNameTextW</c>), with the extended-key flag <see cref="KeyNameScanCodes"/> decides (#1538). Key
/// Configuration draws each binding as an image per code (docs/findings/settings-screens-inventory-static.md), so the
/// name comes from Windows, never from the game's text. Neither call reads game memory: one takes two numbers, the other
/// writes into the mod's own array.</summary>
internal static class WindowsKeyNames
{
    // MAPVK_VK_TO_VSC_EX: the scan code, with 0xe0 or 0xe1 in the high byte for an extended key.
    private const uint VirtualKeyToScanCodeEx = 4;
    private const int MostKeyCode = 0xFE;
    private const int NameLength = 64;

    /// <summary>The key's name, or null when the code is no key code or Windows has no name for it.</summary>
    public static string? Of(int virtualKey)
    {
        if (virtualKey is <= 0 or > MostKeyCode
            || KeyNameScanCodes.LParam(virtualKey, MapVirtualKeyW((uint)virtualKey, VirtualKeyToScanCodeEx)) is not { } lParam)
        {
            return null;
        }
        var name = new char[NameLength];
        var length = GetKeyNameTextW(lParam, name, name.Length);
        return length > 0 ? new string(name, 0, Math.Min(length, name.Length)) : null;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint MapVirtualKeyW(uint code, uint mapType);

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int GetKeyNameTextW(int lParam, [Out] char[] name, int size);
}
