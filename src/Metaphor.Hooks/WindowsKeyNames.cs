using System.Runtime.InteropServices;

namespace Metaphor.Hooks;

/// <summary>Names a key by its Windows virtual-key code for the player's keyboard layout (#589), as Windows names it:
/// the code to its scan code (<c>MapVirtualKeyW</c>, <c>MAPVK_VK_TO_VSC_EX</c>, which marks the extended keys), then
/// the scan code to the key's name (<c>GetKeyNameTextW</c>). Key Configuration draws each binding as an image per code
/// (docs/findings/settings-screens-inventory-static.md), so the name comes from Windows, never from the game's text.
/// Neither call reads game memory: one takes two numbers, the other writes into the mod's own array.</summary>
internal static class WindowsKeyNames
{
    // MAPVK_VK_TO_VSC_EX: the scan code, with 0xe0 or 0xe1 in the high byte for an extended key.
    private const uint VirtualKeyToScanCodeEx = 4;
    private const uint ExtendedPrefix = 0xE000;
    private const uint ExtendedPrefixPause = 0xE100;
    // GetKeyNameText's lParam: the scan code in bits 16-23, the extended-key flag in bit 24.
    private const int ScanCodeShift = 16;
    private const int ExtendedFlag = 1 << 24;
    private const int MostKeyCode = 0xFE;
    private const int NameLength = 64;

    /// <summary>The key's name, or null when the code is no key code or Windows has no name for it.</summary>
    public static string? Of(int virtualKey)
    {
        if (virtualKey is <= 0 or > MostKeyCode)
        {
            return null;
        }
        var scan = MapVirtualKeyW((uint)virtualKey, VirtualKeyToScanCodeEx);
        if (scan == 0)
        {
            return null;
        }
        var prefix = scan & 0xFF00;
        if (prefix == ExtendedPrefixPause)
        {
            // Pause's 0xe1 sequence has no single scan code GetKeyNameText names; its low byte is Ctrl's.
            return null;
        }
        var lParam = (int)((scan & 0xFF) << ScanCodeShift) | (prefix == ExtendedPrefix ? ExtendedFlag : 0);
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
