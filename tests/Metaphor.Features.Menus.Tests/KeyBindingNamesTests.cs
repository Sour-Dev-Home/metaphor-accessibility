using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>A Key Configuration binding as words (#589): a key by the namer handed in, a mouse button by the mod's own
/// words, a cleared binding as unassigned, and nothing it can't name.</summary>
[Trait("Category", "Unit")]
public sealed class KeyBindingNamesTests
{
    private static string? Name(int code) => code == 0x41 ? "A" : null;

    [Theory]
    [InlineData(KeyConfigTable.Keyboard, 0x41, "A")]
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
    [InlineData(KeyConfigTable.Controller, 0x41)]
    [InlineData(3, 0x41)]
    public void ABindingWithNoWordsIsNull(int device, int binding)
    {
        Assert.Null(KeyBindingNames.Of(device, binding, Name));
    }
}
