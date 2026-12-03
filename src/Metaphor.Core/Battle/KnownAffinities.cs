namespace Metaphor.Core.Battle;

/// <summary>The game's record of which affinities the player knows for each enemy (#255), as kept here so it is tested
/// without the game. On build 548ddc95… it is a bit array at the game data block's <see cref="Offset"/>, bit
/// <c>id*9+element</c> for an <c>Enemy.TBL</c> row id and an element Slash (0) to Dark (8), Almighty having none; the
/// <c>AnalyzeOpenAttribute</c> script call <c>0x37fd80</c> sets one, <c>0x37fdc0</c> all nine of an enemy, and the next
/// array starts <see cref="Length"/> bytes on (docs/findings/analyse-known-affinities-static.md).</summary>
public static class KnownAffinities
{
    /// <summary>The bit array, from the game data block.</summary>
    public const int Offset = 0x237f4;

    /// <summary>The array's bytes, up to the next one at <c>+900</c>.</summary>
    public const int Length = 900;

    private const int PerEnemy = 9;
    private const int ReadBytes = 2;

    /// <summary>The highest row id whose bits lie in the array.</summary>
    public const int LastId = Length * 8 / PerEnemy - 1;

    /// <summary>Where in the array <paramref name="id"/>'s bits lie: the two bytes to read, from <see cref="Offset"/>;
    /// null for an id outside it.</summary>
    public static (int Offset, int Length)? Bytes(int id) =>
        id is >= 0 and <= LastId ? (id * PerEnemy >> 3, ReadBytes) : null;

    /// <summary><paramref name="id"/>'s known elements, bit n for <see cref="AffinityElement"/> n, from the bytes
    /// <see cref="Bytes"/> names.</summary>
    public static int Mask(int id, ReadOnlySpan<byte> bytes)
    {
        if (Bytes(id) is not { } at || bytes.Length != ReadBytes)
        {
            return 0;
        }
        var word = bytes[0] | (bytes[1] << 8);
        return (word >> (id * PerEnemy - at.Offset * 8)) & ((1 << PerEnemy) - 1);
    }
}
