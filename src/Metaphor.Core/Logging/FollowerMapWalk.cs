namespace Metaphor.Core.Logging;

/// <summary>One follower's node in the follower manager's map: its key (<see cref="Id"/>, a follower ID 1 to 22) and
/// the <see cref="FollowerMapWalk.ValueBytes"/> bytes <c>FldFollowerUpdateLayoutInfo</c> stores at node
/// <c>+0x14</c>, one of which is the absence byte <c>[NEEDS VERIFICATION]</c> (#196).</summary>
public sealed record FollowerNode(int Id, IReadOnlyList<byte> Value);

/// <summary>The follower map as read: where it sat in the manager (<see cref="MapOffset"/>), the size it holds
/// (<see cref="Count"/>) and the nodes walked.</summary>
public sealed record FollowerMap(int MapOffset, int Count, IReadOnlyList<FollowerNode> Nodes);

/// <summary>Walks the follower manager's per-follower map (#196) for the Debug playthrough probes, through reads it is
/// given, so a plain library uses no raw-memory API (architecture rule 2). On game build 548ddc95… (Steam build
/// 18330018), static, unrun (docs/findings/follower-availability-and-shop-stock-static.md, section 1): the manager is
/// <c>[0x2ee73f0]</c>; the map sits at <c>+0x60</c> with its head node pointer at map <c>+0x8</c> and its size at map
/// <c>+0x10</c>, a node holding next at <c>+0x0</c>, the key at <c>+0x10</c> and the value from <c>+0x14</c>. That the
/// map is at <c>+0x60</c> and not <c>0x10</c> further in is <c>[NEEDS VERIFICATION]</c>, so a map that doesn't read
/// as one at the first offset is tried at the second.</summary>
public static class FollowerMapWalk
{
    /// <summary>Where the map may sit in the manager, most likely first.</summary>
    public static IReadOnlyList<int> MapOffsets { get; } = [0x60, 0x70];

    /// <summary>The map's head node pointer, from the map.</summary>
    public const int HeadOffset = 0x8;

    /// <summary>The map's size, from the map.</summary>
    public const int SizeOffset = 0x10;

    /// <summary>A node's key, the follower ID.</summary>
    public const int KeyOffset = 0x10;

    /// <summary>A node's value, the 32 bytes the layout update stores.</summary>
    public const int ValueOffset = 0x14;

    /// <summary>The value's length: node <c>+0x14</c> to <c>+0x33</c>.</summary>
    public const int ValueBytes = 0x20;

    /// <summary>The followers the layout update loops over: IDs 1 to this.</summary>
    public const int Followers = 22;

    /// <summary>More nodes than this is a map read wrong, not a map to walk.</summary>
    public const int MostNodes = 64;

    /// <summary>The map under <paramref name="manager"/>, at the first of <see cref="MapOffsets"/> whose size is 1 to
    /// <see cref="MostNodes"/>, whose walk gets back to the head within its size and whose every key is a follower ID;
    /// null when none does or <paramref name="manager"/> is 0.</summary>
    /// <param name="manager">The manager's address.</param>
    /// <param name="readPointer">Reads a pointer at an address, null when unreadable.</param>
    /// <param name="readInt32">Reads an <c>int</c> at an address, null when unreadable.</param>
    /// <param name="readBytes">Reads a number of bytes at an address, null unless every byte arrived.</param>
    public static FollowerMap? Read(
        long manager, Func<long, long?> readPointer, Func<long, int?> readInt32, Func<long, int, byte[]?> readBytes)
    {
        ArgumentNullException.ThrowIfNull(readPointer);
        ArgumentNullException.ThrowIfNull(readInt32);
        ArgumentNullException.ThrowIfNull(readBytes);
        if (manager == 0)
        {
            return null;
        }
        foreach (var offset in MapOffsets)
        {
            if (Walk(manager + offset, readPointer, readInt32, readBytes) is { } nodes)
            {
                return new FollowerMap(offset, nodes.Count, nodes);
            }
        }
        return null;
    }

    private static List<FollowerNode>? Walk(
        long map, Func<long, long?> readPointer, Func<long, int?> readInt32, Func<long, int, byte[]?> readBytes)
    {
        if (readInt32(map + SizeOffset) is not { } size || size is < 1 or > MostNodes ||
            readPointer(map + HeadOffset) is not { } head || head == 0 || readPointer(head) is not { } node)
        {
            return null;
        }
        List<FollowerNode> nodes = [];
        while (node != head)
        {
            if (node == 0 || nodes.Count == size || readInt32(node + KeyOffset) is not { } id ||
                id is < 1 or > Followers || readBytes(node + ValueOffset, ValueBytes) is not { Length: ValueBytes } value ||
                readPointer(node) is not { } next)
            {
                return null;
            }
            nodes.Add(new FollowerNode(id, value));
            node = next;
        }
        return nodes.Count == size ? nodes : null;
    }
}
