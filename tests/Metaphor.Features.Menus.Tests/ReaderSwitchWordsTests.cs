using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>What the automatic speech switch says (#2077): one name, and the way back in the buttons of the device last
/// used, with changed bindings; the settings menu where the device has no binding for it.</summary>
[Trait("Category", "Unit")]
public sealed class ReaderSwitchWordsTests
{
    private static ModSettings Parse(string json) => ModSettings.Parse(json, SettingCatalogue.Empty, _ => { });

    [Fact]
    public void OffNamesTheWayBackOnTheDeviceLastUsed()
    {
        Assert.Equal(
            "Automatic speech off: press LB and RB to turn it on.",
            ReaderSwitchWords.OffLine(ModSettings.Defaults, InputDevice.Controller));
        Assert.Equal(
            "Automatic speech off: press T to turn it on.",
            ReaderSwitchWords.OffLine(ModSettings.Defaults, InputDevice.Keyboard));
        Assert.Equal("Automatic speech on", ReaderSwitchWords.OnLine);
    }

    [Fact]
    public void ChangedBindingsAreSaid()
    {
        var settings = Parse("""{ "keys": { "dialogue": { "readerKey": "Q", "readerButtons": "LT+RT" } } }""");

        Assert.Equal(
            "Automatic speech off: press Q to turn it on.", ReaderSwitchWords.OffLine(settings, InputDevice.Keyboard));
        Assert.Equal(
            "Automatic speech off: press LT and RT to turn it on.",
            ReaderSwitchWords.OffLine(settings, InputDevice.Controller));
    }

    [Fact]
    public void WithNoBindingOnTheDeviceItNamesTheSettingsMenu()
    {
        var settings = Parse("""{ "keys": { "dialogue": { "readerButtons": "none" } } }""");

        var said = ReaderSwitchWords.OffLine(settings, InputDevice.Controller);

        Assert.StartsWith("Automatic speech off: open the settings menu with ", said, StringComparison.Ordinal);
        Assert.DoesNotContain("press", said, StringComparison.Ordinal);
        Assert.Equal(
            "Automatic speech off: press T to turn it on.", ReaderSwitchWords.OffLine(settings, InputDevice.Keyboard));
    }

    [Fact]
    public void BeforeAnyPressNamesBothDevices()
    {
        Assert.Equal(
            "Automatic speech is off: press T, or LB and RB on the pad to turn it on.",
            ReaderSwitchWords.Reminder(ModSettings.Defaults, device: null));
    }

    [Fact]
    public void TheKeyHelpUsesTheSameName()
    {
        Assert.Equal("Turn automatic speech on or off", MenuKeys.Reader.Does);
        Assert.DoesNotContain(MenuKeys.All, entry => entry.Key.Does.Contains("reader", StringComparison.OrdinalIgnoreCase));
    }
}
