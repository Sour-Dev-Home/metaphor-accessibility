using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The travel map's destination panel (#545): each destination shown is said by its name and detail line,
/// cutting off the last, from the message references the panel is handed
/// (docs/findings/travel-map-destination-text-static.md). Made-up file text only.</summary>
[Trait("Category", "Unit")]
public sealed class TravelMapDestinationTests
{
    // As in play: the names in a shared file compiled under one id, each region's detail lines in a file of its own.
    private const int Places = 4;
    private const int Lines = 124;

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageFilesById files = new();
    private long now;
    private readonly TravelMapDestination destination;

    public TravelMapDestinationTests()
    {
        files.Observe(new MessageFileCompiled("EN/message/Test_Places.msg", Places,
            Source("Test_Place", "Harbour", "Old Mill<COLOR 3>", "")));
        files.Observe(new MessageFileCompiled("EN/message/system/Test_Lines.msg", Lines,
            Source("Test_Line", "A town by the sea.", "Grain is ground here.")));
        destination = new TravelMapDestination(files, announcer, new TextCleaner(TextCleanerRules.None), () => now);
    }

    private static string Source(string label, params string[] texts) =>
        string.Join("\n\n", texts.Select((text, i) => $"@{label}_{i:000}\n{{\n{text}\n}}"));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void EachDestinationIsSaidByNameThenDetailCuttingOffTheLast()
    {
        destination.Shown(new(Places, 0), new(Lines, 0));
        now += 100;
        destination.Shown(new(Places, 1), new(Lines, 1));

        Assert.Equal(["Harbour. A town by the sea.", "Old Mill. Grain is ground here."], Said());
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }

    // By ear 2026-12-05 (#1579): the travel map's opening line was cut after 23 ms by the place under the pin.
    [Fact]
    public void AfterQueueNextOnlyTheNextDestinationWithinTheWindowQueues()
    {
        destination.QueueNext();
        destination.Shown(new(Places, 0), new(Lines, 0));
        destination.Shown(new(Places, 1), new(Lines, 1));
        destination.QueueNext();
        now += TravelMapDestination.RepeatMilliseconds;
        destination.Shown(new(Places, 0), new(Lines, 0));

        Assert.Equal([false, true, true], announcer.Said.Select(said => said.Interrupt));
    }

    [Fact]
    public void AQuietedShowingAfterQueueNextUsesItUp()
    {
        destination.Shown(new(Places, 0), new(Lines, 0));
        destination.QueueNext();
        destination.Shown(new(Places, 0), new(Lines, 0));
        destination.Shown(new(Places, 1), new(Lines, 1));

        Assert.Equal([true, true], announcer.Said.Select(said => said.Interrupt));
    }

    [Fact]
    public void AnUnknownPartIsLeftOutAndNothingIsSaidWithoutEither()
    {
        destination.Shown(new(Places, 0), new(Lines, 5));
        destination.Shown(null, new(Lines, 1));
        destination.Shown(new(Places, 2), null);
        destination.Shown(new(12, 0), new(13, 0));

        Assert.Equal(["Harbour", "Grain is ground here."], Said());
    }

    [Fact]
    public void TheSameDestinationRedrawnSoonIsNotSaidAgainButIsLater()
    {
        destination.Shown(new(Places, 0), new(Lines, 0));
        now += TravelMapDestination.RepeatMilliseconds - 1;
        destination.Shown(new(Places, 0), new(Lines, 0));
        now += TravelMapDestination.RepeatMilliseconds;
        destination.Shown(new(Places, 0), new(Lines, 0));

        Assert.Equal(["Harbour. A town by the sea.", "Harbour. A town by the sea."], Said());
    }

    [Fact]
    public void MovingAwayAndBackSaysTheDestinationAgainAtOnce()
    {
        destination.Shown(new(Places, 0), new(Lines, 0));
        destination.Shown(new(Places, 1), new(Lines, 1));
        destination.Shown(new(Places, 0), new(Lines, 0));

        Assert.Equal(3, Said().Count());
    }

    [Fact]
    public void APlaceTheListJumpedToIsNotSaidAgainButTheNextOneIs()
    {
        destination.Quiet(new(Places, 1));
        now += 100;
        destination.Shown(new(Places, 1), new(Lines, 1));
        now += 100;
        destination.Shown(new(Places, 0), new(Lines, 0));

        Assert.Equal(["Harbour. A town by the sea."], Said());
    }

    [Fact]
    public void AQuietPlaceShownTooLateIsSaid()
    {
        destination.Quiet(new(Places, 1));
        now += TravelMapDestination.RepeatMilliseconds;
        destination.Shown(new(Places, 1), new(Lines, 1));

        Assert.Equal(["Old Mill. Grain is ground here."], Said());
    }
}
