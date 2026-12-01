using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>A Key Configuration binding as words (#589): a key by the namer handed in, a punctuation key by its word, a
/// mouse button by the mod's own words, a pad button by its pinned name or its bit, a cleared binding as unassigned, and
/// nothing it can't name.</summary>
[Trait("Category", "Unit")]
public sealed class KeyBindingNamesTests
{
    private static string? Name(int code) => code switch
    {
        0x41 => "A",
        0xBE => ".",
        0xBC => ",",
        0xBF => "/",
        0xBA => ";",
        0xDE => "'",
        0xE2 => "<",
        0xDC => "\\",
        _ => null,
    };

    [Theory]
    [InlineData(KeyConfigTable.Keyboard, 0x41, "A")]
    [InlineData(KeyConfigTable.Keyboard, 0xBE, "Period")]
    [InlineData(KeyConfigTable.Keyboard, 0xBC, "Comma")]
    [InlineData(KeyConfigTable.Keyboard, 0xBF, "Slash")]
    [InlineData(KeyConfigTable.Keyboard, 0xBA, "Semicolon")]
    [InlineData(KeyConfigTable.Keyboard, 0xDE, "Apostrophe")]
    [InlineData(KeyConfigTable.Keyboard, 0xE2, "Less than")]
    [InlineData(KeyConfigTable.Keyboard, 0xDC, "Backslash")]
    [InlineData(KeyConfigTable.Mouse, 0xBE, "Period")]
    [InlineData(KeyConfigTable.Controller, 0x4000, "A")]
    [InlineData(KeyConfigTable.Controller, 0x8000, "X")]
    [InlineData(KeyConfigTable.Controller, 0x1000, "Y")]
    [InlineData(KeyConfigTable.Controller, 0x0100, "LT")]
    [InlineData(KeyConfigTable.Controller, 0x0008, "Menu")]
    [InlineData(KeyConfigTable.Controller, 0x0004, "R3")]
    [InlineData(KeyConfigTable.Controller, 0x2000, "B")]
    [InlineData(KeyConfigTable.Controller, 0x0001, "View")]
    [InlineData(KeyConfigTable.Controller, 0x0002, "L3")]
    [InlineData(KeyConfigTable.Controller, 0x0010, "D-pad up")]
    [InlineData(KeyConfigTable.Controller, 0x0020, "D-pad right")]
    [InlineData(KeyConfigTable.Controller, 0x0040, "D-pad down")]
    [InlineData(KeyConfigTable.Controller, 0x0080, "D-pad left")]
    [InlineData(KeyConfigTable.Controller, 0x0200, "RT")]
    [InlineData(KeyConfigTable.Controller, 0x0400, "LB")]
    [InlineData(KeyConfigTable.Controller, 0x0800, "RB")]
    [InlineData(KeyConfigTable.Controller, 0x4400, "LB and A")]
    [InlineData(KeyConfigTable.Controller, 0x2001, "B and View")]
    [InlineData(KeyConfigTable.Controller, -3, "right stick")]
    [InlineData(KeyConfigTable.Controller, -2, "left stick")]
    [InlineData(KeyConfigTable.Controller, 0, KeyBindingNames.Unassigned)]
    [InlineData(KeyConfigTable.Keyboard, KeyBindingNames.KeyCleared, KeyBindingNames.Unassigned)]
    [InlineData(KeyConfigTable.Mouse, 1, "left mouse button")]
    [InlineData(KeyConfigTable.Mouse, 6, "mouse button 5")]
    [InlineData(KeyConfigTable.Mouse, 0, KeyBindingNames.Unassigned)]
    [InlineData(KeyConfigTable.Mouse, 0x41, "A")]
    public void ABindingIsSaidByItsDevicesWords(int device, int binding, string said)
    {
        Assert.Equal(said, KeyBindingNames.Of(device, binding, Name));
    }

    [Theory]
    [InlineData(KeyConfigTable.Keyboard, 0x42)]
    [InlineData(KeyConfigTable.Keyboard, 0)]
    [InlineData(KeyConfigTable.Keyboard, 0x1FF)]
    [InlineData(3, 0x41)]
    [InlineData(KeyConfigTable.Controller, -1)]
    [InlineData(KeyConfigTable.Controller, -4)]
    [InlineData(KeyConfigTable.Controller, int.MinValue)]
    public void ABindingWithNoWordsIsNull(int device, int binding)
    {
        Assert.Null(KeyBindingNames.Of(device, binding, Name));
    }
}
