using Metaphor.Core.Settings;
using Metaphor.Features.Field;

namespace Metaphor.Settings.Tests;

/// <summary>#2456: with LB held, D-pad Left is the thing before on the nearby list, Right the next, Up "where am I" and
/// Down the guidance beep (they were Up, Down, Left and Right). A player's own binding is kept; the old defaults
/// written out by "Reset all keys" are read as the new ones (<see cref="SupersededBindings"/>).</summary>
[Trait("Category", "Unit")]
public sealed class NearbyPadDefaultsTests
{
    private const int Up = 0x0010;
    private const int Right = 0x0020;
    private const int Down = 0x0040;
    private const int Left = 0x0080;
    private const int Y = 0x1000;

    private static FieldBindings Read(string keys)
    {
        var settings = ModSettings.Parse($$"""{ "keys": { "field": { {{keys}} } } }""", SettingCatalogue.Empty, _ => { });
        return FieldBindings.From(settings);
    }

    private static (int Previous, int Next, int Place, int Guide) Chords(FieldBindings b) =>
        (b.PreviousButton, b.NextButton, b.PlaceButton, b.GuideButton);

    [Fact]
    public void TheDefaultsAreLeftRightUpAndDown()
    {
        Assert.Equal((Left, Right, Up, Down), Chords(FieldBindings.Default));
        Assert.Equal((Left, Right, Up, Down), Chords(Read("")));
    }

    [Theory]
    [InlineData("\"previousButton\": \"DpadUp\", \"nextButton\": \"DpadDown\", \"placeButton\": \"DpadLeft\", \"guideButton\": \"DpadRight\"")] // Reset all keys
    [InlineData("\"nextButton\": \"DpadDown\"")]
    [InlineData("\"guideButton\": \"DpadRight\", \"placeButton\": \"DpadLeft\"")]
    public void OldDefaultsWrittenOutAreReadAsTheNewDefaults(string keys)
    {
        Assert.Equal((Left, Right, Up, Down), Chords(Read(keys)));
    }

    [Theory]
    [InlineData("\"previousButton\": \"Y\"", Y, Right, Up, Down)]
    [InlineData("\"previousButton\": \"Y\", \"nextButton\": \"DpadDown\", \"placeButton\": \"DpadLeft\", \"guideButton\": \"DpadRight\"", Y, Down, Left, Right)]
    [InlineData("\"guideButton\": \"none\", \"nextButton\": \"DpadDown\"", Left, Down, Up, 0)]
    public void APlayersOwnBindingIsKept(string keys, int previous, int next, int place, int guide)
    {
        Assert.Equal((previous, next, place, guide), Chords(Read(keys)));
    }
}
