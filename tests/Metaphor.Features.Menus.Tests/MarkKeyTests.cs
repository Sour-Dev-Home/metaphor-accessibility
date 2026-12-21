using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The mark key (#597): each press writes a numbered marker to the report log and plays the mark cue, and the
/// key never reaches the game while the feature is on.</summary>
[Trait("Category", "Unit")]
public sealed class MarkKeyTests
{
    private const int F7 = 0x76;
    private const int F8 = 0x77;
    private const int W = 0x57;

    private readonly Report report = new();
    private readonly Cues cues = new();
    private ModSettings settings = ModSettings.Defaults;

    private long now;

    private MarkKey Key() => new(() => settings, cues, report, () => now);

    [Fact]
    public void ThePressWritesAMarkerAndPlaysTheCue()
    {
        Key().Keys([F8]);

        Assert.Equal([1], report.Marks);
        Assert.Equal([Cue.Mark], cues.Played);
    }

    [Fact]
    public void HoldingTheKeyIsOnePressAndEachNewPressCountsUp()
    {
        var key = Key();

        key.Keys([F8]);
        key.Keys([F8]);
        key.Keys([]);
        key.Keys([W, F8]);

        Assert.Equal([1, 2], report.Marks);
    }

    [Fact]
    public void TheKeyNeverReachesTheGameAndOtherKeysDo()
    {
        Assert.Equal([W], Key().Keys([W, F8]));
    }

    [Fact]
    public void TheDefaultKeyIsF8() => Assert.Equal(F8, MarkKey.DefaultKey);

    [Fact]
    public void TheSettingsFileMovesTheKey()
    {
        settings = ModSettings.Parse(
            """{ "keys": { "report": { "markKey": "F9" } } }""", SettingCatalogue.Of<MenusFeature>(), _ => { });
        var key = Key();

        Assert.Equal([F8], key.Keys([F8]));
        key.Keys([0x78]);

        Assert.Equal([1], report.Marks);
    }

    [Fact]
    public void TurnedOffTheKeyGoesToTheGameAndNothingIsWritten()
    {
        settings = ModSettings.Parse(
            """{ "report": { "markKey": false } }""", SettingCatalogue.Of<MenusFeature>(), _ => { });

        Assert.Equal([F8], Key().Keys([F8]));
        Assert.Empty(report.Marks);
        Assert.Empty(cues.Played);
    }

    // #1721: LT and RT held, then Menu, like the settings chord (LT and RT, then View).
    private const int Chord = 0x0308;

    [Fact]
    public void TheDefaultChordIsLtRtAndMenu() => Assert.Equal(Chord, MarkKey.DefaultButtons);

    [Fact]
    public void OtherPadButtonsPassThrough() => Assert.Equal(0x0400, Key().Pad(0, 0x0400, made: true));

    [Fact]
    public void TheChordHeldForASecondWritesOneMarkerAndPlaysTheCue()
    {
        var key = Key();

        key.Pad(0, Chord, made: true);
        now = 999;
        key.Pad(0, Chord, made: true);
        Assert.Empty(report.Marks);
        now = 1000;
        key.Pad(0, Chord, made: true);
        now = 5000;
        key.Pad(0, Chord, made: true);

        Assert.Equal([1], report.Marks);
        Assert.Equal([Cue.Mark], cues.Played);
    }

    [Fact]
    public void ATapOfTheChordWritesNothing()
    {
        var key = Key();

        key.Pad(0, Chord, made: true);
        now = 400;
        key.Pad(0, Chord, made: true);
        key.Pad(0, 0, made: true);
        now = 5000;
        key.Pad(0, 0x0001, made: true);

        Assert.Empty(report.Marks);
    }

    [Fact]
    public void LettingGoAndHoldingAgainMarksAgain()
    {
        var key = Key();

        key.Pad(0, Chord, made: true);
        now = 1000;
        key.Pad(0, Chord, made: true);
        key.Pad(0, 0, made: true);
        key.Pad(0, Chord, made: true);
        now = 2000;
        key.Pad(0, Chord, made: true);

        Assert.Equal([1, 2], report.Marks);
    }

    [Fact]
    public void TheGameNeverSeesTheChordButOneButtonAloneGoesThrough()
    {
        var key = Key();

        Assert.Equal(0x0400, key.Pad(0, Chord | 0x0400, made: true));
        Assert.Equal(0x0008, key.Pad(0, 0x0008, made: true));
    }

    [Fact]
    public void ANotMadeReadFiresNothing()
    {
        var key = Key();

        key.Pad(0, Chord, made: false);
        now = 5000;
        Assert.Equal(Chord, key.Pad(0, Chord, made: false));

        Assert.Empty(report.Marks);
    }

    [Fact]
    public void TurnedOffTheChordGoesToTheGame()
    {
        settings = ModSettings.Parse(
            """{ "report": { "markKey": false } }""", SettingCatalogue.Of<MenusFeature>(), _ => { });
        var key = Key();

        key.Pad(0, Chord, made: true);
        now = 5000;

        Assert.Equal(Chord, key.Pad(0, Chord, made: true));
        Assert.Empty(report.Marks);
    }

    [Fact]
    public void TheSettingsFileMovesTheChord()
    {
        settings = ModSettings.Parse(
            """{ "keys": { "report": { "markButtons": "LS+RS" } } }""", SettingCatalogue.Of<MenusFeature>(), _ => { });
        var key = Key();

        key.Pad(0, Chord, made: true);
        now = 5000;
        key.Pad(0, Chord, made: true);
        Assert.Empty(report.Marks);
        key.Pad(0, 0x0006, made: true);
        now = 6000;
        key.Pad(0, 0x0006, made: true);
        now = 7000;
        key.Pad(0, 0x0006, made: true);

        Assert.Equal([1], report.Marks);
    }

    // #1586: F7, the Debug "interesting" mark, tells the trail, plays the mark cue and says what it marked; F8's count
    // is untouched, and the game never sees F7. It says nothing was recorded, so F7 pressed for F8 is heard (#1975).
    [Fact]
    public void TheInterestingKeyTellsTheTrailAndSaysNothingWasRecorded()
    {
        var told = 0;
        var said = new RecordingAnnouncer();
        var key = new MarkKey(() => settings, cues, report, () => now) { Interesting = () => told++, Speech = said };

        var passed = key.Keys([W, F7]);
        key.Keys([F7]);
        key.Keys([]);
        key.Keys([F7]);

        Assert.Equal(2, told);
        Assert.Equal([W], passed);
        Assert.Empty(report.Marks);
        Assert.Equal([Cue.Mark, Cue.Mark], cues.Played);
        Assert.Equal(
            ["Marked as interesting, no recording", "Marked as interesting, no recording"], said.Said.Select(line => line.Text));
    }

    [Fact]
    public void WithoutTheTrailF7GoesToTheGame()
    {
        Assert.Equal([F7], Key().Keys([F7]));
        Assert.Empty(cues.Played);
    }

    private sealed class Report : ISessionReport
    {
        public List<int> Marks { get; } = [];

        public void Mark(int number) => Marks.Add(number);

        public void Silent(ScreenEvent change)
        {
        }

        public void SilentListFull(int limit)
        {
        }
    }

    private sealed class Cues : ICuePlayer
    {
        public List<Cue> Played { get; } = [];

        public void Play(Cue cue) => Played.Add(cue);

        public void Play(Cue cue, double pan) => Played.Add(cue);

        public void Hold(ToneChannel channel, HeldTone tone)
        {
        }

        public void Silence(ToneChannel channel)
        {
        }
    }

    // #2407: backslash, the mark key's second key.
    [Fact]
    public void BackslashMarksAsF8Does()
    {
        Assert.Equal([W], Key().Keys([W, 0xDC]));

        Assert.Equal([1], report.Marks);
    }

    // #2407: backslash, the mark key's second key.
    [Fact]
    public void BackslashMarksAsF8Does()
    {
        Assert.Equal([W], Key().Keys([W, 0xDC]));

        Assert.Equal([1], report.Marks);
    }
}
