namespace Metaphor.Core.Menus;

/// <summary>Whether the menus' scene map holds a scene, as the game's <c>CampStatusIsOpenBody</c> (<c>0x51fad0</c>)
/// asks for any key but -1: for each element of the vector at the menus' handle <c>+0x48</c>, its map at <c>+8</c>, the
/// bucket at <c>[map+0x28] + (key &amp; [map+0x40]) × 0x10</c>, walked back from its last node through each node's
/// <c>+8</c> to its first, a node whose <c>+0x10</c> is the key. A bucket whose last node is the map's end
/// (<c>[map+0x18]</c>) is empty. Our reading of game build 548ddc95… (Steam 18330018):
/// docs/findings/travel-map-camp-check-is-scene-6-static.md and docs/findings/menus-scene-map-path.md.</summary>
public static class MenuSceneMap
{
    // Bounds on a walk, so a torn or freed map can't loop: the vector's elements and one bucket's nodes.
    private const int MaxElements = 16;
    private const int MaxNodes = 64;

    /// <summary>Whether scene <paramref name="key"/> is in the map behind <paramref name="handle"/>; false when the
    /// handle is null or any read fails.</summary>
    public static bool Contains(nint handle, int key, Func<nint, nint?> readPointer, Func<nint, int?> readInt32)
    {
        ArgumentNullException.ThrowIfNull(readPointer);
        ArgumentNullException.ThrowIfNull(readInt32);
        if (handle == 0 || readPointer(handle + 0x48) is not { } vector || vector == 0
            || readPointer(vector) is not { } begin || readPointer(vector + 8) is not { } end)
        {
            return false;
        }
        for (var (at, count) = (begin, 0); at != end && count < MaxElements; at += 8, count++)
        {
            if (readPointer(at) is { } element && readPointer(element + 8) is { } map && InMap(map, key, readPointer, readInt32))
            {
                return true;
            }
        }
        return false;
    }

    private static bool InMap(nint map, int key, Func<nint, nint?> readPointer, Func<nint, int?> readInt32)
    {
        if (readPointer(map + 0x40) is not { } mask || readPointer(map + 0x28) is not { } buckets
            || readPointer(map + 0x18) is not { } end)
        {
            return false;
        }
        var bucket = buckets + ((key & mask) * 0x10);
        if (readPointer(bucket + 8) is not { } node || node == end || readPointer(bucket) is not { } first)
        {
            return false;
        }
        for (var count = 0; count < MaxNodes; count++)
        {
            if (readInt32(node + 0x10) == key)
            {
                return true;
            }
            if (node == first || readPointer(node + 8) is not { } previous)
            {
                return false;
            }
            node = previous;
        }
        return false;
    }
}
