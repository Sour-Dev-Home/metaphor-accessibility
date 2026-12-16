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

    // #1719: the battle's party detail keys are said by name, though the file writes them by hex.
    [Theory]
    [InlineData(0xDB, "left bracket")]
    [InlineData(0xBD, "minus")]
    [InlineData(0xBB, "equals")]
    [InlineData(0xBA, "semicolon")]
    [InlineData(0xDE, "apostrophe")]
    public void PunctuationKeysAreSaidByName(int code, string spoken) =>
        Assert.Equal(spoken, BindingNames.SpokenKey(code));

    [Fact]
    public void EveryCodeTheKeyboardReadListsReadsBackToItself()
    {
        // The game's keyboard read walks codes 8 to 0xEF (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
        foreach (var code in Enumerable.Range(8, 0xEF - 8 + 1).Where(BindingNames.Listed))
        {
            Assert.Equal(code, BindingNames.Key(BindingNames.KeyName(code)));
        }
    }

    // The raw source's two skip tables: Shift, Ctrl and Alt by their shared codes, Escape listed, the browser keys and
    // 0xC3 to 0xDA skipped, the brackets and OEM keys listed.
    [Theory]
    [InlineData(0x10, false)]
    [InlineData(0x12, false)]
    [InlineData(0x0C, false)]
    [InlineData(0x1B, true)]
    [InlineData(0x0D, true)]
    [InlineData(0xA6, false)]
    [InlineData(0xB7, false)]
    [InlineData(0xBA, true)]
    [InlineData(0xC3, false)]
    [InlineData(0xDA, false)]
    [InlineData(0xDB, true)]
    [InlineData(0xEF, true)]
    public void OnlyTheCodesTheKeyboardReadListsAreKeys(int code, bool listed) =>
        Assert.Equal(listed, BindingNames.Listed(code));

    [Theory]
    [InlineData("0x00")]
    [InlineData("0xFF")]
    [InlineData("0x10")]
    [InlineData("0xB0")]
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

    [Fact]
    public void AChordIsSaidAsItsHeldButtonsWithTheLastOrTheButtonAlone()
    {
        Assert.Equal("LT and RT with Y", BindingNames.SpokenChord(0x0100 | 0x0200, 0x1000));
        Assert.Equal("Y", BindingNames.SpokenChord(0, 0x1000));
        Assert.Null(BindingNames.SpokenChord(0x0100, 0));
    }
}
