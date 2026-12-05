using Metaphor.Core.Logging;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Field.Tests;

/// <summary>The Debug follower probes (#196): every node's candidate bytes when the Followers list opens, and each node
/// whose bytes change, for matching the absence byte by ear. Made-up followers and bytes only.</summary>
[Trait("Category", "Unit")]
public sealed class FollowerProbesTests
{
    private readonly StandInReads reads = new();
    private readonly PlaythroughEvents events = new();
    private readonly List<PlaythroughEvent> heard = [];
    private readonly FollowerProbes probes;
    private long now = 1000;

    public FollowerProbesTests()
    {
        events.Raised += heard.Add;
        probes = new FollowerProbes(reads, events, () => now);
    }

    private sealed class StandInReads : IPlaythroughProbeReads
    {
        public SortedDictionary<int, byte[]> Nodes { get; } = [];

        public bool Unread { get; set; }

        public bool Throws { get; set; }

        public byte[]? StoryFlags() => null;

        public byte[]? QuestRecords() => null;

        public BgmState? Bgm() => null;

        public FollowerMap? Followers() => Throws
            ? throw new InvalidOperationException("unreadable")
            : Unread
                ? null
                : new FollowerMap(0x60, Nodes.Count, [.. Nodes.Select(p => new FollowerNode(p.Key, (byte[])p.Value.Clone()))]);

        public void Set(int id, int at, byte value)
        {
            if (!Nodes.TryGetValue(id, out var bytes))
            {
                Nodes[id] = bytes = new byte[FollowerMapWalk.ValueBytes];
            }
            bytes[at] = value;
        }
    }

    private static ScreenEvent Entered(string screenClass) => new(ScreenChange.Entered, null, screenClass, 0);

    private static string Value(int at, byte value)
    {
        var bytes = new byte[FollowerMapWalk.ValueBytes];
        bytes[at] = value;
        return Convert.ToHexStringLower(bytes);
    }

    [Fact]
    public void OpeningTheFollowersListRaisesEveryNode()
    {
        reads.Set(3, 0, 1);
        reads.Set(1, 4, 2);

        probes.Observe(Entered(FollowerProbes.ListClass));

        var raised = Assert.Single(heard);
        Assert.Equal("followers", raised.Why);
        Assert.Equal("list", raised.What);
        Assert.Equal(
            [new("mapOffset", "0x60"), new("count", "2"), new("f1", Value(4, 2)), new("f3", Value(0, 1))],
            raised.Data!);
    }

    [Fact]
    public void AnotherScreenOrAMoveRaisesNothing()
    {
        reads.Set(1, 0, 1);

        probes.Observe(Entered("ItemShopChoice@ope@ui@app"));
        probes.Observe(new ScreenEvent(ScreenChange.FocusMoved, null, FollowerProbes.ListClass, 1));

        Assert.Empty(heard);
    }

    [Fact]
    public void ANodeWhoseBytesChangeIsRaisedWithTheOffsetsThatDiffer()
    {
        reads.Set(5, 0, 0);
        probes.Poll();
        Assert.Empty(heard);

        reads.Set(5, 8, 1);
        now += FollowerProbes.PollMilliseconds;
        probes.Poll();

        var raised = Assert.Single(heard);
        Assert.Equal("follower", raised.Why);
        Assert.Equal("5", raised.What);
        Assert.Equal(
            [new("from", Value(0, 0)), new("to", Value(8, 1)), new("changed", "0x1c")], raised.Data!);
    }

    [Fact]
    public void ANodeNewToTheMapHasNoFrom()
    {
        reads.Set(1, 0, 0);
        probes.Poll();

        reads.Set(9, 2, 1);
        now += FollowerProbes.PollMilliseconds;
        probes.Poll();

        var raised = Assert.Single(heard);
        Assert.Equal("9", raised.What);
        Assert.Equal("", raised.Data![0].Value);
        Assert.Equal("", raised.Data[2].Value);
    }

    [Fact]
    public void ReadsWaitForTheirIntervalAndAnUnreadMapKeepsTheLast()
    {
        reads.Set(2, 0, 0);
        probes.Poll();
        reads.Set(2, 0, 1);
        probes.Poll();
        Assert.Empty(heard);

        reads.Unread = true;
        now += FollowerProbes.PollMilliseconds;
        probes.Poll();
        Assert.Empty(heard);

        reads.Unread = false;
        now += FollowerProbes.PollMilliseconds;
        probes.Poll();
        Assert.Equal("2", Assert.Single(heard).What);
    }

    [Fact]
    public void AThrowingReadRaisesNothing()
    {
        reads.Throws = true;

        probes.Poll();
        probes.Observe(Entered(FollowerProbes.ListClass));

        Assert.Empty(heard);
    }
}
