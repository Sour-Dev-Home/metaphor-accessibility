using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

public class MenuSceneMapTests
{
    // A fake heap: the menus' handle, its scene vector, one map element and its buckets, laid out as
    // CampStatusIsOpenBody walks them (docs/findings/travel-map-camp-check-is-scene-6-static.md).
    private sealed class Heap
    {
        private readonly Dictionary<nint, long> words = [];

        public nint Handle { get; } = 0x1000;

        public Heap(params int[] keys)
        {
            const nint vector = 0x2000, element = 0x3000, map = 0x4000, buckets = 0x5000, end = 0x6000;
            words[Handle + 0x48] = vector;
            words[vector] = 0x2100;
            words[vector + 8] = 0x2108;
            words[0x2100] = element;
            words[element + 8] = map;
            words[map + 0x18] = end;
            words[map + 0x28] = buckets;
            words[map + 0x40] = 7;
            for (var bucket = 0; bucket < 8; bucket++)
            {
                words[buckets + (bucket * 0x10)] = end;
                words[buckets + (bucket * 0x10) + 8] = end;
            }
            // Each key's node in its bucket; a second key in a bucket chains back through +8 to the first.
            nint next = 0x7000;
            foreach (var key in keys)
            {
                var at = buckets + ((key & 7) * 0x10);
                var node = next;
                next += 0x100;
                words[node + 0x10] = key;
                if (words[at] == end)
                {
                    words[at] = node;
                    words[node + 8] = end;
                }
                else
                {
                    words[node + 8] = (nint)words[at + 8];
                }
                words[at + 8] = node;
            }
        }

        public nint? Pointer(nint address) => words.TryGetValue(address, out var value) ? (nint)value : null;

        public int? Int(nint address) => words.TryGetValue(address, out var value) ? (int)value : null;
    }

    [Fact]
    public void LateGameCampMenuWithoutSceneSixDoesNotCountAsOpen()
    {
        // By-ear run 4 (2026-12-06): the travel map opened from the Gauntlet Runner's camp menu, so the menus' handle
        // was set (camp=open), yet the travel map's own check asks only for scene 6. The scenes here are made up.
        var heap = new Heap(2, 0x11);

        Assert.False(MenuSceneMap.Contains(heap.Handle, 6, heap.Pointer, heap.Int));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(0x11)]
    public void FindsAKeyInTheMap(int key)
    {
        var heap = new Heap(2, 6, 0x11);

        Assert.True(MenuSceneMap.Contains(heap.Handle, key, heap.Pointer, heap.Int));
    }

    [Fact]
    public void FindsAKeyChainedBehindAnotherInItsBucket()
    {
        var heap = new Heap(6, 14);

        Assert.True(MenuSceneMap.Contains(heap.Handle, 6, heap.Pointer, heap.Int));
        Assert.True(MenuSceneMap.Contains(heap.Handle, 14, heap.Pointer, heap.Int));
        Assert.False(MenuSceneMap.Contains(heap.Handle, 22, heap.Pointer, heap.Int));
    }

    [Fact]
    public void NoHandleOrAnUnreadableMapIsNotOpen()
    {
        var heap = new Heap(6);

        Assert.False(MenuSceneMap.Contains(0, 6, heap.Pointer, heap.Int));
        Assert.False(MenuSceneMap.Contains(0x9999, 6, heap.Pointer, heap.Int));
    }

    [Fact]
    public void ACycleInABucketEnds()
    {
        var words = new Dictionary<nint, long>
        {
            [0x1048] = 0x2000,
            [0x2000] = 0x2100,
            [0x2008] = 0x2108,
            [0x2100] = 0x3000,
            [0x3008] = 0x4000,
            [0x4018] = 0x6000,
            [0x4028] = 0x5000,
            [0x4040] = 0,
            [0x5000] = 0x7100,
            [0x5008] = 0x7000,
            [0x7010] = 1,
            [0x7008] = 0x7000,
        };

        Assert.False(MenuSceneMap.Contains(0x1000, 6,
            address => words.TryGetValue(address, out var value) ? (nint)value : null,
            address => words.TryGetValue(address, out var value) ? (int)value : null));
    }
}
