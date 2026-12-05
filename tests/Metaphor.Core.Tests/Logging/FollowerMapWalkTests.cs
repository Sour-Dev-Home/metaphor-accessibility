using Metaphor.Core.Logging;

namespace Metaphor.Core.Tests.Logging;

/// <summary>The follower map walk behind the Debug follower probe (#196): the nodes from the head round to the head, at
/// the first offset that reads as a map. Made-up addresses and bytes only.</summary>
[Trait("Category", "Unit")]
public sealed class FollowerMapWalkTests
{
    private const long Manager = 0x10000;
    private readonly Dictionary<long, long> pointers = [];
    private readonly Dictionary<long, int> ints = [];
    private readonly Dictionary<long, byte[]> bytes = [];

    private FollowerMap? Read() => FollowerMapWalk.Read(
        Manager, at => pointers.TryGetValue(at, out var p) ? p : null, at => ints.TryGetValue(at, out var i) ? i : null,
        (at, length) => bytes.TryGetValue(at, out var b) && b.Length == length ? b : null);

    // A map at manager + offset whose head is at 0x20000 and whose nodes, one per ID, follow it in a ring.
    private void Map(int offset, params int[] ids)
    {
        var map = Manager + offset;
        const long head = 0x20000;
        ints[map + FollowerMapWalk.SizeOffset] = ids.Length;
        pointers[map + FollowerMapWalk.HeadOffset] = head;
        var previous = head;
        for (var i = 0; i < ids.Length; i++)
        {
            var node = 0x30000 + (i * 0x100);
            pointers[previous] = node;
            ints[node + FollowerMapWalk.KeyOffset] = ids[i];
            var value = new byte[FollowerMapWalk.ValueBytes];
            value[0] = (byte)ids[i];
            bytes[node + FollowerMapWalk.ValueOffset] = value;
            previous = node;
        }
        pointers[previous] = head;
    }

    [Fact]
    public void EachNodeIsReadWithItsKeyAndValue()
    {
        Map(0x60, 3, 1, 7);

        var map = Read();

        Assert.NotNull(map);
        Assert.Equal(0x60, map.MapOffset);
        Assert.Equal(3, map.Count);
        Assert.Equal([3, 1, 7], map.Nodes.Select(n => n.Id));
        Assert.Equal(7, map.Nodes[2].Value[0]);
        Assert.Equal(FollowerMapWalk.ValueBytes, map.Nodes[2].Value.Count);
    }

    [Fact]
    public void AMapThatIsNotAtTheFirstOffsetIsTriedFurtherIn()
    {
        Map(0x70, 2);

        Assert.Equal(0x70, Read()?.MapOffset);
    }

    [Fact]
    public void AKeyThatIsNoFollowerIdIsNoMap()
    {
        Map(0x60, 1, FollowerMapWalk.Followers + 1);

        Assert.Null(Read());
    }

    [Fact]
    public void AWalkThatDoesNotCloseWithinItsSizeIsNoMap()
    {
        Map(0x60, 1, 2);
        ints[Manager + 0x60 + FollowerMapWalk.SizeOffset] = 1;

        Assert.Null(Read());
    }

    [Fact]
    public void ASizeOutOfRangeOrAnUnreadValueIsNoMap()
    {
        Map(0x60, 1);
        ints[Manager + 0x60 + FollowerMapWalk.SizeOffset] = FollowerMapWalk.MostNodes + 1;
        Assert.Null(Read());

        Map(0x60, 1);
        bytes.Clear();
        Assert.Null(Read());
    }

    [Fact]
    public void NoManagerIsNoMap()
    {
        Assert.Null(FollowerMapWalk.Read(0, _ => 1, _ => 1, (_, n) => new byte[n]));
    }
}
