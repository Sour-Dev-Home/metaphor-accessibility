using Metaphor.StoryFlags;

namespace Metaphor.Core.Tests.StoryFlags;

/// <summary>Objective rows' setters (#1870): a row ends when the next row's flag is set, every event setting that flag
/// is a setter, a row none ends is an explicit unknown. Made-up rows, flags and events only.</summary>
[Trait("Category", "Unit")]
public sealed class RowSettersTests
{
    private static StoryEvent Event(string id, int[]? sets = null, int[]? needs = null, int[]? needsOff = null) =>
        new(new StoryNode("s.cnut", id, needs ?? [], needsOff ?? [], sets ?? [], [], [], null), "walk-in",
            new EventPlace("f_0001_001", "volume", id, ["collision_001"]));

    private static readonly int[] Flags = [0x100, 0x101, 0x102, 0x103];

    [Fact]
    public void ARowEndsWhenTheNextRowsFlagIsSet()
    {
        var events = new[] { Event("a", sets: [0x102]), Event("b", sets: [0x102, 0x50]), Event("c", sets: [0x101]) };

        var rows = RowSetters.For(Flags, events, 1, 3);

        Assert.Equal([1, 2, 3], rows.Select(r => r.Row));
        Assert.Equal(["a", "b"], rows[0].Setters.Select(e => e.Node.Function));
        Assert.Empty(rows[1].Setters);
        Assert.Null(rows[1].Later);
        Assert.Null(rows[2].EndedBy);
    }

    [Fact]
    public void ARowWhoseNextFlagNoEventSetsEndsWithALaterOne()
    {
        var events = new[] { Event("a", sets: [0x103, 0x103]) };

        var row = RowSetters.For(Flags, events, 1, 1)[0];

        Assert.Equal(0x102, row.EndedBy);
        Assert.Equal(0x103, row.Later);
        Assert.Equal(["a"], row.Setters.Select(e => e.Node.Function));
    }

    [Fact]
    public void RowsPastTheTableAreLeftOut() =>
        Assert.Equal([2, 3], RowSetters.For(Flags, [], 2, 40).Select(r => r.Row));

    [Fact]
    public void TheFlagsSettersNeedAreSetOrUnset()
    {
        var events = new[] { Event("a", sets: [0x102], needs: [0x60], needsOff: [0x61]), Event("b", sets: [0x60]) };
        var rows = RowSetters.For(Flags, events, 1, 1);

        var needed = RowSetters.Needed(rows, events);

        Assert.Equal(new Dictionary<int, int> { [0x60] = 1 }, needed.Set);
        Assert.Equal([0x61], needed.Unset);
        Assert.Equal([0x61], RowSetters.TestedUnset(events));
    }

    [Fact]
    public void AlsoSetIsEveryFlagAnEventSetsBesideAChapterFlag()
    {
        var events = new[] { Event("a", sets: [0x102, 0x300]), Event("b", sets: [0x301]), Event("c", sets: [0x50, 0x300]) };

        Assert.Equal([0x102, 0x300], RowSetters.AlsoSet(events, 0x100, 0x110));
    }

    [Fact]
    public void TheJsonListsOneSetterPerCandidateField()
    {
        var place = new EventPlace("f_0002_001", "npc", "npc_BARRACK", ["clerk_a"])
        {
            Also = [new EventPlace("f_0011_007", "npc", "npc_BARRACK", ["clerk_b"])],
        };
        var events = new[] { new StoryEvent(new StoryNode("s.cnut", "talk01", [], [], [0x101], [], [], null), "talk", place) };
        var rows = RowSetters.For(Flags, events, 0, 0);

        var json = RowWriter.Json(rows, RowSetters.Needed(rows, events), [], []);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var setters = doc.RootElement.GetProperty("rows")[0].GetProperty("setters").EnumerateArray().ToList();

        Assert.Equal(["f_0002_001", "f_0011_007"], setters.Select(s => s.GetProperty("field").GetString()));
        Assert.Equal(["clerk_a", "clerk_b"], setters.Select(s => s.GetProperty("names")[0].GetString()));
    }

    [Fact]
    public void TheJsonListsTheAlsoSetFlags()
    {
        var json = RowWriter.Json([], new NeededFlags(new Dictionary<int, int>(), []), [], [], [0x2b2a]);

        Assert.Contains("\"alsoSet\": [\n    \"0x2b2a\"", json.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public void TheJsonMarksARowNoEventEndsAsUnknown()
    {
        var events = new[] { Event("a", sets: [0x102]) };
        var rows = RowSetters.For(Flags, events, 1, 3);

        var json = RowWriter.Json(rows, RowSetters.Needed(rows, events),
            [new UnknownSetter("s.cnut", "f", new UnknownFlag("BitOn", 3))], [0x61]).Replace("\r\n", "\n", StringComparison.Ordinal);

        Assert.Contains("\"endedBy\": \"0x103\",", json, StringComparison.Ordinal);
        Assert.Contains("\"reason\": \"no event sets it or any later row flag\",\n        \"allUnknownBitOnCallSites\": 1", json,
            StringComparison.Ordinal);
        Assert.Contains("\"key\": \"a\"", json, StringComparison.Ordinal);
        Assert.Contains("\"testedUnset\": [\n    \"0x61\"", json, StringComparison.Ordinal);
    }
    [Fact]
    public void ARowAPlacedEventEndsIsProven()
    {
        var rows = RowSetters.For(Flags, [Event("a", sets: [0x102])], 1, 1);

        Assert.Equal("proven", RowSetters.Proof(rows[0]));
    }

    [Fact]
    public void ARowEndedByACalendarSlotIsProven()
    {
        var slot = new StoryEvent(new StoryNode("schedule.cnut", "day_03_asa", [], [], [0x102], [], [], "06-03 asa"), "calendar", null);

        Assert.Equal("proven", RowSetters.Proof(RowSetters.For(Flags, [slot], 1, 1)[0]));
    }

    [Fact]
    public void ARowEndedOnlyThroughALaterFlagAnUnplacedCallOrNothingIsGuessed()
    {
        var call = new StoryEvent(new StoryNode("*", "common", [], [], [0x103], [], [], null), "call", null);

        Assert.Equal("guessed", RowSetters.Proof(RowSetters.For(Flags, [Event("a", sets: [0x103])], 1, 1)[0]));
        Assert.Equal("guessed", RowSetters.Proof(RowSetters.For(Flags, [call], 2, 2)[0]));
        Assert.Equal("guessed", RowSetters.Proof(RowSetters.For(Flags, [], 1, 1)[0]));
        Assert.Equal("guessed", RowSetters.Proof(RowSetters.For(Flags, [], 3, 3)[0]));
    }

    [Fact]
    public void TheJsonMarksEachRowProvenOrGuessed()
    {
        var events = new[] { Event("a", sets: [0x102]) };
        var rows = RowSetters.For(Flags, events, 1, 2);

        using var doc = System.Text.Json.JsonDocument.Parse(RowWriter.Json(rows, RowSetters.Needed(rows, events), [], []));

        Assert.Equal(["proven", "guessed"], doc.RootElement.GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("proof").GetString()));
    }
    [Fact]
    public void TheJsonMarksTheTablesLastRowAsAnExplicitUnknown()
    {
        var rows = RowSetters.For(Flags, [], 3, 3);

        using var doc = System.Text.Json.JsonDocument.Parse(RowWriter.Json(rows, RowSetters.Needed(rows, []), [], []));

        Assert.Equal("the table's last row: no later row ends it",
            doc.RootElement.GetProperty("rows")[0].GetProperty("unknown").GetProperty("reason").GetString());
    }
    [Fact]
    public void ToEndWritesEveryRowFromTheFirstToTheTablesLast() =>
        Assert.Equal([1, 2, 3], RowSetters.ToEnd(Flags, [], 1).Select(r => r.Row));

    [Fact]
    public void AlsoSetOverRowsSpansTheFirstRowsFlagToTheLastRowsFlag()
    {
        var events = new[] { Event("a", sets: [0x100, 0x300]), Event("b", sets: [0x103, 0x301]), Event("c", sets: [0x104, 0x302]) };

        Assert.Equal([0x100, 0x103, 0x300, 0x301], RowSetters.AlsoSet(events, RowSetters.ToEnd(Flags, events, 0)));
        Assert.Empty(RowSetters.AlsoSet(events, []));
    }
}
