using Metaphor.TrailMap;

namespace Metaphor.Core.Tests.TrailMap;

/// <summary>The trail map tool's waypoint proposals and place links (#1593). The fort fixture
/// (<c>tests/fixtures/trail/fort-row5.txt</c>) is hand-made from the maintainer's 2026-12-04c session on game build
/// 548ddc95: its place picks, the fort's row and dungeon flags, its F8 marks and the two F9 spots, as numbers only; the
/// door's spot and the moves between are made up. Other fields and numbers are made up.</summary>
[Trait("Category", "Unit")]
public sealed class WaypointProposalTests
{
    private static IReadOnlyList<TrailLine> Fort() =>
        TrailLine.Parse(File.ReadLines(Path.Combine(RepositoryRoot(), "tests", "fixtures", "trail", "fort-row5.txt")));

    [Fact]
    public void TheFortsThreeTargetsAreProposedInOrderWithTheirGates()
    {
        var proposals = WaypointProposals.Propose(Fort());

        Assert.Equal(
            [
                new WaypointProposal(1400015, "f_0150_002", 5, 560, 3990, null, "0x3c0f", "scene", "0x3c0f"),
                new WaypointProposal(1478750, "f_0150_002", 5, 457.8, 5418, "0x3c0f", null, "f9", null),
                new WaypointProposal(2348920, "f_0150_002", 5, -4207.9, 9000.9, "0x3c0f", null, "f9", null),
            ],
            proposals);
    }

    [Fact]
    public void TheProposalListsTheMarksBesideAndTheEntriesAsJson()
    {
        var text = WaypointProposals.Write(Fort());

        Assert.Contains("| 1332.8 | F8 3 | f_0150_002, 5 |", text, StringComparison.Ordinal);
        Assert.Contains(
            """{ "field": "f_0150_002", "row": 5, "x": 457.8, "z": 5418, "after": "0x3c0f" },""", text, StringComparison.Ordinal);
        Assert.Contains("""{ "field": "f_0150_002", "row": 5, "x": 560, "z": 3990, "before": "0x3c0f" },""", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AStopBeforeAFlagChangeIsProposedGatedAfterTheFlagBeforeIt()
    {
        string[] lines =
        [
            Line(1_000, "move", 0, 0, "0x3c0c"),
            Line(2_000, "flags", 0, 0, "0x3c0d,0x3c0c", From("2", "0x3c0c")),
            Line(3_000, "move", 10, 20, "0x3c0d,0x3c0c"),
            Line(30_000, "move", 90, 90, "0x3c0d,0x3c0c"),
            Line(31_000, "flags", 90, 90, "0x3c0e,0x3c0d,0x3c0c", From("2", "0x3c0d,0x3c0c")),
        ];

        Assert.Equal(
            [new WaypointProposal(3_000, "f_0001_001", 2, 10, 20, "0x3c0d", "0x3c0e", "stop", "0x3c0e")],
            WaypointProposals.Propose(TrailLine.Parse(lines)));
    }

    [Fact]
    public void ARowChangeLeadsWithoutABeforeGateAndClearsTheAfterGate()
    {
        string[] lines =
        [
            Line(1_000, "flags", 0, 0, "0x3c0d", From("2", "")),
            Line(2_000, "reach", 5, 5, "0x3c0d"),
            Line(3_000, "flags", 5, 5, "0x3c0d", From("2", "0x3c0d"), row: 3),
            Line(4_000, "talk", 7, 7, "0x3c0d", row: 3),
            Line(5_000, "flags", 7, 7, "0x3c0d", From("3", "0x3c0d"), row: 4),
        ];

        Assert.Equal(
            [
                new WaypointProposal(2_000, "f_0001_001", 2, 5, 5, "0x3c0d", null, "reach", "row 2 to 3"),
                new WaypointProposal(4_000, "f_0001_001", 3, 7, 7, null, null, "talk", "row 3 to 4"),
            ],
            WaypointProposals.Propose(TrailLine.Parse(lines)));
    }

    [Fact]
    public void AFlagGainedWithARowChangeGatesNothingOnTheNewRow()
    {
        string[] lines =
        [
            Line(1_000, "flags", 0, 0, "0x3c0d", From("2", ""), row: 3),
            Line(2_000, "reach", 5, 5, "0x3c0d", row: 3),
            Line(3_000, "flags", 5, 5, "0x3c0e,0x3c0d", From("3", "0x3c0d"), row: 3),
        ];

        Assert.Equal(
            [new WaypointProposal(2_000, "f_0001_001", 3, 5, 5, null, "0x3c0e", "reach", "0x3c0e")],
            WaypointProposals.Propose(TrailLine.Parse(lines)));
    }

    [Fact]
    public void AnInteractionLongBeforeTheFlagChangeIsNotItsStep()
    {
        string[] lines =
        [
            Line(1_000, "talk", 5, 5, "0x3c0c"),
            Line(1_000 + WaypointProposals.CandidateMilliseconds + 1, "flags", 5, 5, "0x3c0d,0x3c0c", From("2", "0x3c0c")),
        ];

        Assert.Empty(WaypointProposals.Propose(TrailLine.Parse(lines)));
    }

    [Fact]
    public void NothingBeforeAFlagChangeProposesNothing()
    {
        string[] lines = [Line(1_000, "battle", 0, 0, "0x3c0c"), Line(2_000, "flags", 0, 0, "0x3c0d,0x3c0c", From("2", "0x3c0c"))];

        Assert.Empty(WaypointProposals.Propose(TrailLine.Parse(lines)));
    }

    [Fact]
    public void ATravelLinksTheFieldItArrivedOnToThePlacePicked() =>
        Assert.Equal([new PlaceLink("f_0150_002", 0, 1, 1)], PlaceLinks.Learn(Fort()));

    [Fact]
    public void AMapClosedThenWalkedOutOfLinksNothing()
    {
        string[] lines =
        [
            """{"ms":1,"why":"place","data":{"region":"0","place":"2"},"map":1,"field":"f_0001_001"}""",
            Line(2, "move", 1, 1, ""),
            """{"ms":3,"why":"map","map":2,"field":"f_0001_002","x":0,"y":0,"z":0}""",
        ];

        Assert.Empty(PlaceLinks.Learn(TrailLine.Parse(lines)));
    }

    [Fact]
    public void TheCommandsWriteTheProposalsAndTheLinks()
    {
        var trail = Path.Combine(RepositoryRoot(), "tests", "fixtures", "trail", "fort-row5.txt");
        var proposed = new StringWriter();
        var places = new StringWriter();

        Assert.Equal(0, TrailCommand.Run(["propose", trail], proposed, new StringWriter()));
        Assert.Equal(0, TrailCommand.Run(["places", trail], places, new StringWriter()));
        var music = new StringWriter();
        Assert.Equal(0, TrailCommand.Run(["music", trail], music, new StringWriter()));
        Assert.StartsWith("# Music cues", music.ToString(), StringComparison.Ordinal);

        Assert.StartsWith("# Waypoint proposals", proposed.ToString(), StringComparison.Ordinal);
        Assert.Contains("""{ "field": "f_0150_002", "region": 0, "place": 1 }""", places.ToString(), StringComparison.Ordinal);
    }

    private static string Line(long ms, string why, double x, double z, string dungeonFlags, string data = "", int row = 2) =>
        $$"""{"ms":{{ms}},"why":"{{why}}",{{data}}"map":1,"field":"f_0001_001","row":{{row}},"flag":"0x1168","dungeonFlags":"{{dungeonFlags}}","x":{{x}},"y":0,"z":{{z}}}""";

    private static string From(string row, string dungeonFlags) =>
        "\"data\":{\"fromRow\":\"" + row + "\",\"fromDungeonFlags\":\"" + dungeonFlags + "\"},";

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
            {
                return folder.FullName;
            }
        }
        throw new DirectoryNotFoundException("no Metaphor.slnx above the test folder");
    }
}
