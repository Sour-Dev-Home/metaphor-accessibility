using Metaphor.Core.Settings;

namespace Metaphor.Core.Tests.Settings;

/// <summary>The names the settings file stores keys and buttons by (#1166): F2 can bind any key the game's keyboard
/// read lists, so every such code has a name that reads back to it.</summary>
[Trait("Category", "Unit")]
public sealed class BindingNamesTests
{
    [Theory]
    [InlineData(0x4B, "K")]
    [InlineData(0x35, "5")]
    [InlineData(0x74, "F5")]
    [InlineData(0xDB, "[")]
    [InlineData(0x20, "Space")]
    [InlineData(0x2E, "Delete")]
    [InlineData(0x63, "Numpad3")]
    [InlineData(0x86, "F23")]
    [InlineData(0xBA, "0xBA")]
    public void AKeyIsWrittenByItsNameOrItsCode(int code, string name)
    {
        Assert.Equal(name, BindingNames.KeyName(code));
        Assert.Equal(code, BindingNames.Key(name));
    }

    [Fact]
    public void EveryCodeTheKeyboardReadListsReadsBackToItself()
    {
        // The game's keyboard read walks codes 8 to 0xEF (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
        foreach (var code in Enumerable.Range(8, 0xEF - 8 + 1))
        {
            Assert.Equal(code, BindingNames.Key(BindingNames.KeyName(code)));
        }
    }

    [Theory]
    [InlineData("0x00")]
    [InlineData("0xFF")]
    [InlineData("0xZZ")]
    [InlineData("Ctrl")]
    public void ANameOutsideTheKeyboardReadIsNoKey(string name) => Assert.Null(BindingNames.Key(name));

    [Theory]
    [InlineData(0x0004, "RS")]
    [InlineData(0x0002, "LS")]
    [InlineData(0x0100 | 0x0200, "LT+RT")]
    public void ButtonsAreWrittenByTheirNames(int mask, string name)
    {
        Assert.Equal(name, BindingNames.ButtonsName(mask));
        Assert.Equal(mask, BindingNames.Buttons(name));
    }

    [Fact]
    public void NothingIsWrittenAsNone()
    {
        Assert.Equal(BindingNames.None, BindingNames.KeyName(0));
        Assert.Equal(BindingNames.None, BindingNames.ButtonsName(0));
    }
}
