using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The travel map's trip line (#2201): a destination's days and whether it is open, from the travel data's
/// shape (docs/findings/travel-network-static.md). Made-up data and file text only.</summary>
[Trait("Category", "Unit")]
public sealed class TravelTripsTests
{
    // Point 0 needs nothing; 1 needs flag 10 and flag 11 clear; 2 has no days; 3 is never shown; 4's days are out of
    // range.
    private const string Region = """
        {
          "format": 1,
          "region": "Test",
          "destinations": [
            { "id": 0, "days": 1, "needs": [], "needsOff": [] },
            { "id": 1, "days": 2, "needs": [10], "needsOff": [11] },
            { "id": 2, "needs": [10], "needsOff": [] },
            { "id": 3, "days": 3, "needs": [], "needsOff": [], "disabled": true },
            { "id": 4, "days": 7, "needs": [], "needsOff": [] }
          ],
          "routes": []
        }
        """;

    private readonly List<string> problems = [];
    private readonly Dictionary<int, bool> flags = [];
    private readonly TravelTrips trips;

    public TravelTripsTests() =>
        trips = TravelTrips.Parse(new Dictionary<int, string> { [0] = Region }, problems.Add);

    private bool? Flag(int flag) => flags.TryGetValue(flag, out var set) ? set : null;

    [Fact]
    public void AnOpenDestinationSaysItsDaysAndOpen()
    {
        flags[10] = true;
        flags[11] = false;

        Assert.Equal("1 day, open", trips.Line(new TravelPlace(0, 0), Flag));
        Assert.Equal("2 days, open", trips.Line(new TravelPlace(0, 1), Flag));
        Assert.Empty(problems);
    }

    [Fact]
    public void ADestinationWhoseFlagsDontHoldIsClosed()
    {
        flags[10] = true;
        flags[11] = true;

        Assert.Equal("2 days, closed", trips.Line(new TravelPlace(0, 1), Flag));
        Assert.Equal("3 days, closed", trips.Line(new TravelPlace(0, 3), Flag));
    }

    [Fact]
    public void UnknownDaysSayOnlyWhetherItIsOpen()
    {
        flags[10] = false;

        Assert.Equal("closed", trips.Line(new TravelPlace(0, 2), Flag));
        Assert.Equal("open", trips.Line(new TravelPlace(0, 4), Flag));
    }

    [Fact]
    public void AnUnreadFlagSaysOnlyTheDays() =>
        Assert.Equal("2 days", trips.Line(new TravelPlace(0, 1), Flag));

    [Fact]
    public void NeitherKnownOrAnUnknownPlaceSaysNothing()
    {
        Assert.Null(trips.Line(new TravelPlace(0, 2), Flag));
        Assert.Null(trips.Line(new TravelPlace(0, 9), Flag));
        Assert.Null(trips.Line(new TravelPlace(1, 0), _ => true));
    }

    [Fact]
    public void ARegionThatBreaksTheSchemaIsLeftOutAndSaid()
    {
        var broken = TravelTrips.Parse(new Dictionary<int, string> { [0] = "{ \"destinations\": 3 }", [1] = Region },
            problems.Add);

        Assert.Null(broken.Line(new TravelPlace(0, 0), _ => true));
        Assert.Equal("1 day, open", broken.Line(new TravelPlace(1, 0), _ => true));
        Assert.Single(problems);
    }

    [Fact]
    public void AMissingFolderLoadsNothingAndSaysSo()
    {
        var none = TravelTrips.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")), problems.Add);

        Assert.Null(none.Line(new TravelPlace(0, 0), _ => true));
        Assert.Single(problems);
    }

    [Theory]
    [InlineData(0u, 1, true)]
    [InlineData(4u, 49, true)]
    [InlineData(5u, 0, false)]
    [InlineData(0xffffu, 0, false)]
    [InlineData(0u, -1, false)]
    [InlineData(0u, 50, false)]
    public void ThePanelsKindAndIndexAreAPlaceOnlyInTheMapsRange(uint kind, int index, bool place) =>
        Assert.Equal(place ? new TravelPlace((int)kind, index) : null, TravelTrips.PanelPlace(kind, index));

    // The shipped file parses, and its town (point 0, which needs no flag) reads as data/travel/grand.json gives it.
    [Fact]
    public void TheShippedGrandFileParses()
    {
        var shipped = TravelTrips.Load(Path.Combine(RepositoryRoot(), "data", "travel"), problems.Add);

        Assert.Empty(problems);
        Assert.Equal("1 day, open", shipped.Line(new TravelPlace(0, 0), _ => null));
    }

    [Fact]
    public void ThePanelSaysTheTripLineAfterTheDetail()
    {
        var announcer = new RecordingAnnouncer();
        var files = new MessageFilesById();
        files.Observe(new MessageFileCompiled("EN/message/Test_Places.msg", 4, "@Test_Place_000\n{\nHarbour\n}"));
        var destination = new TravelMapDestination(files, announcer, new TextCleaner(TextCleanerRules.None), () => 0)
        {
            Trip = place => trips.Line(place, Flag),
        };

        destination.Shown(new TravelPlace(0, 0), new MessageReference(4, 0), null);

        Assert.Equal(["Harbour. 1 day, open"], announcer.Said.Select(said => said.Text));
        Assert.Equal("Harbour. 1 day, open", destination.Current);
    }

    [Fact]
    public void TheTripLineAloneIsNotSaid()
    {
        var announcer = new RecordingAnnouncer();
        var destination = new TravelMapDestination(
            new MessageFilesById(), announcer, new TextCleaner(TextCleanerRules.None), () => 0)
        {
            Trip = place => trips.Line(place, Flag),
        };

        Assert.Null(destination.Shown(new TravelPlace(0, 0), new MessageReference(4, 0), null));
        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void TheTripLineIsOnlyAskedForWhileItsSettingIsOn()
    {
        var on = false;
        var loads = 0;
        var line = TravelTrips.Gated(() => on, () => { loads++; return trips; }, _ => true);

        Assert.Null(line(new TravelPlace(0, 0)));
        Assert.Equal(0, loads);
        on = true;
        Assert.Equal("1 day, open", line(new TravelPlace(0, 0)));
    }

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("No Metaphor.slnx above the test folder");
        }
        return folder.FullName;
    }
}
