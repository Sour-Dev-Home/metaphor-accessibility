using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>A trip's days (#2201): 1 plus the camps strictly between start and destination, on the fewest-camps route
/// (docs/findings/travel-network-static.md#days), and the dev-mode log that puts them beside the game's. Made-up data
/// only.</summary>
[Trait("Category", "Unit")]
public sealed class TravelDaysTests
{
    // 0 is the town; 1, 2 and 4 are camps. 3 is reached over camps 1 and 2, or over camp 4 once flag 20 is set; 5 lies
    // on no path.
    private const string Region = """
        {
          "destinations": [
            { "id": 0 }, { "id": 1, "camp": true }, { "id": 2, "camp": true }, { "id": 3 },
            { "id": 4, "camp": true }, { "id": 5 }
          ],
          "routes": [
            { "from": 0, "to": 1, "needs": [], "needsOff": [] },
            { "from": 2, "to": 1, "needs": [], "needsOff": [] },
            { "from": 2, "to": 3, "needs": [], "needsOff": [] },
            { "from": 0, "to": 4, "needs": [20], "needsOff": [] },
            { "from": 4, "to": 3, "needs": [20], "needsOff": [] },
            { "from": 0, "to": 5, "needs": [], "needsOff": [], "disabled": true }
          ]
        }
        """;

    private readonly List<string> problems = [];
    private readonly TravelTrips trips;

    public TravelDaysTests() =>
        trips = TravelTrips.Parse(new Dictionary<int, string> { [0] = Region }, problems.Add);

    private int? Days(int to, TravelPlace? position, bool shortcut = false) =>
        trips.Days(new TravelPlace(0, to), position, _ => shortcut);

    [Theory]
    [InlineData(1, 0, false, 1)] // a camp travelled to adds nothing
    [InlineData(2, 0, false, 2)]
    [InlineData(3, 0, false, 3)]
    [InlineData(3, 1, false, 2)] // a camp started at adds nothing
    [InlineData(3, 0, true, 2)] // the route with the fewest camps
    [InlineData(0, 3, false, 3)] // a path is taken either way
    public void ATripIsOneDayPlusTheCampsStrictlyBetween(int to, int from, bool shortcut, int days) =>
        Assert.Equal(days, Days(to, new TravelPlace(0, from), shortcut));

    // The game takes the region's town, point 0, when the player stands in another region.
    [Fact]
    public void FromAnotherRegionTheTripStartsAtTheTown() => Assert.Equal(3, Days(3, new TravelPlace(2, 1)));

    [Fact]
    public void NoStartNoPathOrNoFlagReadGivesNoDays()
    {
        Assert.Null(Days(3, null));
        Assert.Null(Days(3, new TravelPlace(0, 3)));
        Assert.Null(Days(5, new TravelPlace(0, 0)));
        Assert.Null(trips.Days(new TravelPlace(0, 3), new TravelPlace(0, 0), _ => null));
        Assert.Empty(problems);
    }

    // 0xf354b0: a path shows only between two shown points, whatever its own flags say.
    [Fact]
    public void APathToAHiddenPointIsNotTaken()
    {
        var hidden = TravelTrips.Parse(
            new Dictionary<int, string>
            {
                [0] = """
                    {
                      "destinations": [ { "id": 0 }, { "id": 1, "needs": [30] }, { "id": 2 } ],
                      "routes": [ { "from": 0, "to": 1 }, { "from": 1, "to": 2 } ]
                    }
                    """,
            },
            problems.Add);

        Assert.Null(hidden.Days(new TravelPlace(0, 2), new TravelPlace(0, 0), _ => false));
        Assert.Null(hidden.Days(new TravelPlace(0, 2), new TravelPlace(0, 0), _ => null));
        Assert.Equal(1, hidden.Days(new TravelPlace(0, 2), new TravelPlace(0, 0), _ => true));
    }

    [Fact]
    public void ThePanelsLineCountsFromWhereThePlayerIs()
    {
        var at = new TravelPlace(0, 0);
        var line = TravelTrips.Gated(() => true, () => trips, () => at, _ => false);

        Assert.Equal("3 days, open", line(new TravelPlace(0, 3)));
        at = new TravelPlace(0, 1);
        Assert.Equal("2 days, open", line(new TravelPlace(0, 3)));
    }

    // A trip with no route never counts, so a later count from another caller must not pick it up.
    [Fact]
    public void ACountAfterTheTripsCallReturnedHasNoDestination()
    {
        var log = new List<string>();
        var check = new TravelDaysCheck(() => trips, _ => false, () => new TravelPlace(0, 0), log.Add);

        check.Pointed(0, 3);
        check.Done();
        check.Counted(0, 2);

        Assert.Equal("count region=0 game=2 (no pointed destination)", log[^1]);
    }

    [Theory]
    [InlineData(1, "1 day, open")]
    [InlineData(3, "3 days, open")]
    public void TheLineSaysTheDaysThenOpen(int to, string line) =>
        Assert.Equal(line, trips.Line(new TravelPlace(0, to), new TravelPlace(0, 0), _ => false));

    [Fact]
    public void TheDevLogPutsTheGamesCountBesideTheDatas()
    {
        var log = new List<string>();
        var check = new TravelDaysCheck(() => trips, _ => false, () => new TravelPlace(0, 0), log.Add);

        check.Pointed(0, 3);
        check.Counted(0, 4);
        check.Counted(0, 2);

        Assert.Equal(
            [
                "pointed region=0 file=grand.json dest=3 counter30=0 counter31=0 data=3",
                "count region=0 file=grand.json dest=3 counter30=0 counter31=0 data=3 game=4",
                "count region=0 game=2 (no pointed destination)",
            ],
            log);
    }

    [Fact]
    public void TheDevLogSaysWhatItCantRead()
    {
        var log = new List<string>();
        var check = new TravelDaysCheck(() => trips, _ => false, () => null, log.Add);

        check.Pointed(null, 3);
        check.Pointed(1, 3);

        Assert.Equal(
            [
                "pointed region=? file=? dest=3 counter30=? counter31=? data=?",
                "pointed region=1 file=martyra.json dest=3 counter30=? counter31=? data=?",
            ],
            log);
    }

    [Fact]
    public void TheDevCheckReadsEveryRegionsShippedFile()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("No Metaphor.slnx above the test folder");
        }

        TravelTrips.Load(Path.Combine(folder.FullName, "data", "travel"), problems.Add, TravelDaysCheck.Files);

        Assert.Equal(6, TravelDaysCheck.Files.Count);
        Assert.Empty(problems);
    }
}
