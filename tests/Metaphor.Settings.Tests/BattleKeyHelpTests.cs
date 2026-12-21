using System.Text.RegularExpressions;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>#2319: the battle's look key and "tell me more" key (#1037) share one pad chord, so the key help and the key
/// list say the action once, with both keyboard keys and the chord once.</summary>
[Trait("Category", "Unit")]
public sealed class BattleKeyHelpTests
{
    private static KeyHelp Help(ModSettings settings) => new(
        BattleKeys.All, () => settings, new RecordingAnnouncer(), () => SettingsMenuBindings.Default,
        () => KeyPlaces.Battle);

    [Fact]
    public void TheKeyHelpNamesBothKeysAndTheChordOnce()
    {
        var line = Help(ModSettings.Defaults).Line(KeyPlaces.Battle);

        Assert.Contains("What the enemy looks like: F3, period or I, or LB with Y on the pad.", line, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(line, "LB with Y"));
        Assert.DoesNotContain("Tell me more", line, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(InputDevice.Keyboard, "F3, period or I")]
    [InlineData(InputDevice.Controller, "LB with Y")]
    public void TheKeyListHasOneRowForTheEnemysLook(InputDevice device, string keys)
    {
        var settings = ModSettings.Defaults;
        var page = new KeyListPages(BattleKeys.All, () => settings, Help(settings), () => null, () => false)
            .Page(device);

        var row = Assert.Single(page.Rows, row => row.Does.Contains("looks like", StringComparison.Ordinal));
        Assert.Equal(keys, row.Keys);
    }

    [Theory]
    [InlineData("""{ "keys": { "battle": { "detailsKey": "none" } } }""", "period or I, or LB with Y on the pad")]
    [InlineData("""{ "keys": { "battle": { "enemyLookKey": "none" } } }""", "F3 or period, or LB with Y on the pad")]
    public void AnUnboundKeyIsLeftOut(string json, string keys)
    {
        var line = Help(ModSettings.Parse(json, SettingCatalogue.Empty, _ => { })).Line(KeyPlaces.Battle);

        Assert.Contains($"What the enemy looks like: {keys}.", line, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSettingsMenusKeyListRowHasTheEnemysLookOnce()
    {
        var row = Assert.Single(
            SettingsMenu.KeyRows(BattleKeys.All), row => row.Spoken.Contains("looks like", StringComparison.Ordinal));

        Assert.Equal("F3, period or I, or LB with Y on the pad", row.Value(ModSettings.Defaults));
    }
}
