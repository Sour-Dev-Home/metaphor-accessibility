using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>#1446: the field's sounds are quiet only while the settings menu is open and <c>field.quietInSettings</c>
/// is on, which it is by default.</summary>
[Trait("Category", "Unit")]
public sealed class SettingsMenuQuietTests
{
    private static ModSettings Parse(string json) =>
        ModSettings.Parse(json, SettingCatalogue.Of<SettingsMenuFeature>(), _ => { });

    [Fact]
    public void OnByDefaultSoAnOpenMenuIsQuiet()
    {
        Assert.True(SettingsMenuQuiet.Wanted(Parse("{}"), menuOpen: true));
    }

    [Fact]
    public void ACloseMenuIsNeverQuiet()
    {
        Assert.False(SettingsMenuQuiet.Wanted(Parse("{}"), menuOpen: false));
    }

    [Fact]
    public void TurnedOffTheOpenMenuIsNotQuiet()
    {
        Assert.False(SettingsMenuQuiet.Wanted(Parse("""{ "field": { "quietInSettings": false } }"""), menuOpen: true));
    }
}
