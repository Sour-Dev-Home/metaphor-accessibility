using Metaphor.Hooks;

namespace Metaphor.Core.Tests.Menus;

// What the hook layer hands GetKeyNameTextW (#1538): KeyNameScanCodes.LParam in src/Metaphor.Hooks/KeyNameScanCodes.cs,
// compiled into this project. The scan codes are what MapVirtualKeyW (MAPVK_VK_TO_VSC_EX) returned on Windows 11
// (docs/raw-sources/mapvirtualkey-extended-keys-2026-12-04.md).
[Trait("Category", "Unit")]
public sealed class KeyNameScanCodesTests
{
    private const int Extended = 1 << 24;

    // MapVirtualKeyW gives the navigation keys no 0xe0 prefix, so without the flag Windows names the numpad key.
    [Theory]
    [InlineData(0x26, 0x0048u)] // Up
    [InlineData(0x28, 0x0050u)] // Down
    [InlineData(0x25, 0x004Bu)] // Left
    [InlineData(0x27, 0x004Du)] // Right
    [InlineData(0x24, 0x0047u)] // Home
    [InlineData(0x23, 0x004Fu)] // End
    [InlineData(0x21, 0x0049u)] // Page Up
    [InlineData(0x22, 0x0051u)] // Page Down
    [InlineData(0x2D, 0x0052u)] // Insert
    [InlineData(0x2E, 0x0053u)] // Delete
    [InlineData(0x90, 0x0045u)] // Num Lock, which without the flag is named Pause
    public void TheNavigationKeysAreNamedAsExtendedKeys(int virtualKey, uint scan)
    {
        Assert.Equal((int)(scan << 16) | Extended, KeyNameScanCodes.LParam(virtualKey, scan));
    }

    [Theory]
    [InlineData(0x68, 0x0048u)] // Numpad 8: the same scan code as Up
    [InlineData(0x4C, 0x0026u)] // L
    [InlineData(0x0D, 0x001Cu)] // Enter
    public void OtherKeysKeepTheirScanCodeAlone(int virtualKey, uint scan)
    {
        Assert.Equal((int)(scan << 16), KeyNameScanCodes.LParam(virtualKey, scan));
    }

    [Theory]
    [InlineData(0xA3, 0xE01Du)] // Right Ctrl
    [InlineData(0x6F, 0xE035u)] // Numpad divide
    public void AnE0PrefixSetsTheFlag(int virtualKey, uint scan)
    {
        Assert.Equal((int)((scan & 0xFF) << 16) | Extended, KeyNameScanCodes.LParam(virtualKey, scan));
    }

    [Theory]
    [InlineData(0x13, 0xE11Du)] // Pause
    [InlineData(0x41, 0u)]
    public void NoScanCodeOrPausesSequenceHasNoName(int virtualKey, uint scan)
    {
        Assert.Null(KeyNameScanCodes.LParam(virtualKey, scan));
    }
}
