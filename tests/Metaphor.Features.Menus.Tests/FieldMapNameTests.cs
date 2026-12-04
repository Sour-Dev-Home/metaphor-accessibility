using Metaphor.Core.Announcements;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The field map's name strip (#586): when the strip is set to a place, the name composed for it is said,
/// remembered by the place's id. Made-up names only.</summary>
[Trait("Category", "Unit")]
public sealed class FieldMapNameTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly FieldMapName strip;

    public FieldMapNameTests()
    {
        strip = new FieldMapName(announcer, new TextCleaner(TextCleanerRules.None));
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void TheComposedNameIsSaidWhenTheStripIsSetToItsPlace()
    {
        strip.Composed(12, "Grey Coast, <COLOR 2>Lower Caves");
        strip.Shown(12);

        Assert.Equal(["Grey Coast, Lower Caves"], Said());
        AssertStatus(announcer.Said.Single());
    }

    // #1485: a status line, queued, lasting, in the area's own set.
    private static void AssertStatus(Announcement said)
    {
        Assert.False(said.Interrupt);
        Assert.Equal(SpeechKind.Status, said.Kind);
        Assert.Equal(StatusLine.Area, said.Set?.Source);
        Assert.True(said.Lasting);
    }

    // #1485: the strip was set to map 371 again as a scene ended, then to map 372 of the same name.
    [Fact]
    public void TheSamePlaceOrTheSameNameSetAgainIsNotSaidAgain()
    {
        strip.Composed(371, "Oceana, Forsaken Tower");
        strip.Composed(372, "Oceana, Forsaken Tower");

        Assert.NotNull(strip.Shown(371));
        Assert.Null(strip.Shown(371));
        Assert.Null(strip.Shown(372));
        Assert.Null(strip.Shown(371));

        Assert.Equal(["Oceana, Forsaken Tower"], Said());
    }

    [Fact]
    public void AnAreaLineDroppedUnsaidIsSaidTheNextTimeThePlaceShows()
    {
        strip.Composed(371, "Oceana, Forsaken Tower");
        strip.Shown(371);

        announcer.Said[0].OnDropped!(); // The stop key cleared it while it waited.
        strip.Shown(371);

        Assert.Equal(["Oceana, Forsaken Tower", "Oceana, Forsaken Tower"], Said());
    }

    [Fact]
    public void ARealAreaChangeStillSaysTheNewArea()
    {
        var released = new FieldMapName(announcer, new TextCleaner(TextCleanerRules.None), announcer);

        released.Shown(371, "Oceana, Forsaken Tower");
        released.Shown(380, "Grand Trad, Sunlumeo Street");
        released.Shown(371, "Oceana, Forsaken Tower");

        Assert.Equal(["Oceana, Forsaken Tower", "Grand Trad, Sunlumeo Street", "Oceana, Forsaken Tower"], Said());
    }

    [Fact]
    public void APlaceSetAgainWithoutBeingComposedIsStillSaid()
    {
        strip.Composed(12, "Grey Coast, Lower Caves");
        strip.Composed(13, "Grey Coast, Upper Caves");
        strip.Shown(12);
        strip.Shown(13);
        strip.Shown(12);

        Assert.Equal(["Grey Coast, Lower Caves", "Grey Coast, Upper Caves", "Grey Coast, Lower Caves"], Said());
    }

    [Fact]
    public void APlaceWhoseNameWasNotReadSaysNothing()
    {
        strip.Composed(12, null);
        strip.Composed(13, "<COLOR 2>");
        strip.Shown(12);
        strip.Shown(13);
        strip.Shown(14);

        Assert.Empty(Said());
    }

    [Fact]
    public void WithNoComposedNameThePlacesOwnNameIsSaidThroughThePlaceOutput()
    {
        var place = new RecordingAnnouncer();
        var released = new FieldMapName(announcer, new TextCleaner(TextCleanerRules.None), place);

        Assert.Equal("Grey Coast, Lower Caves", released.Shown(12, "Grey Coast, Lower Caves"));

        Assert.Empty(Said());
        var said = Assert.Single(place.Said);
        Assert.Equal("Grey Coast, Lower Caves", said.Text);
        AssertStatus(said);
    }

    [Fact]
    public void AComposedNameWinsOverThePlacesOwnName()
    {
        var place = new RecordingAnnouncer();
        var released = new FieldMapName(announcer, new TextCleaner(TextCleanerRules.None), place);
        released.Composed(12, "Grey Coast, Lower Caves");

        released.Shown(12, "Somewhere else");

        Assert.Equal(["Grey Coast, Lower Caves"], Said());
        Assert.Empty(place.Said);
    }

    [Fact]
    public void ThePlacesOwnNameIsNotSaidWithoutAPlaceOutputOrAName()
    {
        strip.Shown(12, "Grey Coast, Lower Caves");
        var released = new FieldMapName(announcer, new TextCleaner(TextCleanerRules.None), new RecordingAnnouncer());

        Assert.Null(released.Shown(13, null));
        Assert.Null(released.Shown(14, "<COLOR 2>"));
        Assert.Empty(Said());
    }
}
