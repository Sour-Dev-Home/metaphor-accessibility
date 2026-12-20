using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The rumble rows in "Hear the sounds" (#2288, the heartbeat's #2296): each plays its cue's own pattern, sits in the gallery, and
/// says when the rumble switch is off.</summary>
[Trait("Category", "Unit")]
public sealed class RumbleRowsTests
{
    private readonly List<RumblePattern> played = [];

    [Fact]
    public void EachRowPlaysItsCuesPatternInTheGallery()
    {
        var library = new RumbleRows(new Recording(played));
        var rows = library.Rows();

        foreach (var row in rows)
        {
            Assert.Equal(SoundLibrary.Section, row.Section);
            Assert.Equal(SettingsLayout.HearTheSoundsKey, row.Key);
            Assert.Null(row.Change(ModSettings.Defaults, 1));
        }
        foreach (var entry in RumbleRows.Entries)
        {
            library.Play(entry);
        }

        Assert.Equal(
            [RumblePatterns.Fall, RumblePatterns.High, RumblePatterns.Edge, RumblePatterns.Bump,
                RumblePatterns.HeartbeatDemo],
            played);
        Assert.Equal(
            ["Rumble: drop", "Rumble: high drop", "Rumble: edge", "Rumble: blocked bump", "Rumble: guidance heartbeat"],
            rows.Select(row => row.Spoken));
    }

    [Fact]
    public void ARowSaysWhenTheRumbleSwitchIsOff()
    {
        var row = new RumbleRows(new Recording(played)).Rows()[0];
        var catalogue = SettingCatalogue.From([RumbleSetting.Rumble]);

        Assert.Equal(RumbleRows.OffMeaning, row.Value(ModSettings.Defaults));
        Assert.Equal(
            "One low thump",
            row.Value(ModSettings.Parse("""{ "field": { "rumble": true } }""", catalogue, _ => { })));
    }

    private sealed class Recording(List<RumblePattern> played) : IPadRumble
    {
        public void Play(RumblePattern pattern) => played.Add(pattern);
    }
}
