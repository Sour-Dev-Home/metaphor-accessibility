using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The travel map's trip line (#2201): a trip's days and whether a destination is open, from the travel data's
/// shape (docs/findings/travel-network-static.md). Made-up data and file text only.</summary>
[Trait("Category", "Unit")]
public sealed class TravelTripsTests
{
    // Point 0 needs nothing; 1 needs flag 10 and flag 11 clear; 2 needs flag 10; 3 is never shown. 1 has the road value
    // the tool once wrote as its days, and 0 the old key itself: neither is a trip's days (#2201).
    private const string Region = """
        {
          "format": 2,
          "region": "Test",
          "destinations": [
            { "id": 0, "days": 1, "needs": [], "needsOff": [] },
            { "id": 1, "roadValue": 2, "camp": false, "needs": [10], "needsOff": [11] },
            { "id": 2, "needs": [10], "needsOff": [] },
            { "id": 3, "roadValue": 3, "needs": [], "needsOff": [], "disabled": true }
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

    // #2201: a trip's days depend on the route from where the player is (0xf2e670), so with the start unknown a
    // destination has none; the line said "1 day" or "2 days" from the road value before.
    [Fact]
    public void AnOpenDestinationWithNoKnownStartSaysOpenAndNoDays()
    {
        flags[10] = true;
        flags[11] = false;

        Assert.Equal("open", trips.Line(new TravelPlace(0, 0), null, Flag));
        Assert.Equal("open", trips.Line(new TravelPlace(0, 1), null, Flag));
        Assert.Empty(problems);
    }

    [Fact]
    public void ADestinationWhoseFlagsDontHoldIsClosed()
    {
        flags[10] = true;
        flags[11] = true;

        Assert.Equal("closed", trips.Line(new TravelPlace(0, 1), null, Flag));
        Assert.Equal("closed", trips.Line(new TravelPlace(0, 3), null, Flag));
    }

    [Fact]
    public void AnUnreadFlagOrAnUnknownPlaceSaysNothing()
    {
        Assert.Null(trips.Line(new TravelPlace(0, 1), null, Flag));
        Assert.Null(trips.Line(new TravelPlace(0, 2), null, Flag));
        Assert.Null(trips.Line(new TravelPlace(0, 9), null, Flag));
        Assert.Null(trips.Line(new TravelPlace(1, 0), null, _ => true));
    }

    [Fact]
    public void ARegionThatBreaksTheSchemaIsLeftOutAndSaid()
    {
        var broken = TravelTrips.Parse(new Dictionary<int, string> { [0] = "{ \"destinations\": 3 }", [1] = Region },
            problems.Add);

        Assert.Null(broken.Line(new TravelPlace(0, 0), null, _ => true));
        Assert.Equal("open", broken.Line(new TravelPlace(1, 0), null, _ => true));
        Assert.Single(problems);
    }

    [Fact]
    public void AMissingFolderLoadsNothingAndSaysSo()
    {
        var none = TravelTrips.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")), problems.Add);

        Assert.Null(none.Line(new TravelPlace(0, 0), null, _ => true));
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
        Assert.Equal("open", shipped.Line(new TravelPlace(0, 0), null, _ => null));
    }

    [Fact]
    public void ThePanelSaysTheTripLineAfterTheDetail()
    {
        var announcer = new RecordingAnnouncer();
        var files = new MessageFilesById();
        files.Observe(new MessageFileCompiled("EN/message/Test_Places.msg", 4, "@Test_Place_000\n{\nHarbour\n}"));
        var destination = new TravelMapDestination(files, announcer, new TextCleaner(TextCleanerRules.None), () => 0)
        {
            Trip = place => trips.Line(place, null, Flag),
        };

        destination.Shown(new TravelPlace(0, 0), new MessageReference(4, 0), null);

        Assert.Equal(["Harbour. open"], announcer.Said.Select(said => said.Text));
        Assert.Equal("Harbour. open", destination.Current);
    }

    [Fact]
    public void TheTripLineAloneIsNotSaid()
    {
        var announcer = new RecordingAnnouncer();
        var destination = new TravelMapDestination(
            new MessageFilesById(), announcer, new TextCleaner(TextCleanerRules.None), () => 0)
        {
            Trip = place => trips.Line(place, null, Flag),
        };

        Assert.Null(destination.Shown(new TravelPlace(0, 0), new MessageReference(4, 0), null));
        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void TheTripLineIsOnlyAskedForWhileItsSettingIsOn()
    {
        var on = false;
        var loads = 0;
        var line = TravelTrips.Gated(() => on, () => { loads++; return trips; }, () => null, _ => true);

        Assert.Null(line(new TravelPlace(0, 0)));
        Assert.Equal(0, loads);
        on = true;
        Assert.Equal("open", line(new TravelPlace(0, 0)));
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
