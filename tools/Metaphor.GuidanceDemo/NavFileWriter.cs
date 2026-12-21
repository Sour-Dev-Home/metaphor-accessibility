using System.Buffers.Binary;
using System.Numerics;

namespace Metaphor.GuidanceDemo;

/// <summary>Writes a made-up level's floors as a <c>.NAV</c> tile-cache file (#2408), so the mod's own reader
/// (<see cref="Metaphor.Core.Navigation.NavMeshFile.Parse"/>) and walk graph take it unchanged. One layer per floor, all in
/// tile (0, 0), each flat at its floor's height; the grids go in as FastLZ literal runs, which the reader's decompressor
/// takes as they are. The header and layer offsets are the ones the reader reads (the Atlus header of
/// docs/findings/field-navmesh-files-tile-cache-static.md, the layer and FastLZ formats of
/// docs/raw-sources/fastlz-and-recast-layer-cells-2026-11-21.md); our own writer, no game data.</summary>
internal static class NavFileWriter
{
    /// <summary>A cell's area byte when it can be walked on; 0 is no cell.</summary>
    public const byte Walkable = 63;

    private const int AtlusVersion = 3;
    private const int AtlusHeaderSize = 0xb0;
    private const int LayerHeaderSize = 0x38;
    private const int MaxLiteralRun = 32;
    private const int Walls = 4;

    // The four sides, as the walk graph numbers them: -x, +z, +x, -z.
    private static readonly int[] OffsetX = [-1, 0, 1, 0];
    private static readonly int[] OffsetZ = [0, 1, 0, -1];

    /// <summary>The file for <paramref name="floors"/> (each a grid of walkable cells, <c>[column, row]</c>, and its
    /// height), <paramref name="width"/> columns by <paramref name="depth"/> rows of <paramref name="cellSize"/> units
    /// from <paramref name="origin"/>. The agent's height, radius and climb are the header's last three numbers.</summary>
    public static byte[] Write(
        IReadOnlyList<(float Height, bool[,] Cells)> floors, int width, int depth, Vector3 origin, float cellSize,
        float cellHeight, float agentHeight, float agentRadius, float climb)
    {
        var header = new byte[AtlusHeaderSize];
        "TEST"u8.CopyTo(header);
        Int(header, 4, AtlusVersion);
        Int(header, 8, floors.Count);
        Vec(header, 0x28, origin);
        Float(header, 0x34, cellSize);
        Float(header, 0x38, cellHeight);
        Int(header, 0x3c, Math.Max(width, depth));
        Int(header, 0x40, Math.Max(width, depth));
        Float(header, 0x44, agentHeight);
        Float(header, 0x48, agentRadius);
        Float(header, 0x4c, climb);
        var bytes = new List<byte>(header);
        for (var i = 0; i < floors.Count; i++)
        {
            var layer = Layer(i, floors[i].Height, floors[i].Cells, width, depth, origin, cellSize);
            var entry = new byte[8];
            Int(entry, 0, 0x1000 + i);
            Int(entry, 4, layer.Length);
            bytes.AddRange(entry);
            bytes.AddRange(layer);
        }
        return [.. bytes];
    }

    // One floor's layer: the header, then its height, area and link grids as literal runs.
    private static byte[] Layer(int index, float height, bool[,] cells, int width, int depth, Vector3 origin, float cellSize)
    {
        var count = width * depth;
        var grids = new byte[count * 3];
        for (var z = 0; z < depth; z++)
        {
            for (var x = 0; x < width; x++)
            {
                if (!cells[x, z])
                {
                    continue;
                }
                var at = x + (z * width);
                grids[count + at] = Walkable;
                byte links = 0;
                for (var side = 0; side < Walls; side++)
                {
                    var (nx, nz) = (x + OffsetX[side], z + OffsetZ[side]);
                    if (nx >= 0 && nz >= 0 && nx < width && nz < depth && cells[nx, nz])
                    {
                        links |= (byte)(1 << side);
                    }
                }
                grids[(2 * count) + at] = links;
            }
        }
        var header = new byte[LayerHeaderSize];
        "RLTD"u8.CopyTo(header);
        Int(header, 4, 1);
        Int(header, 0x10, index);
        var min = origin with { Y = height };
        Vec(header, 0x14, min);
        Vec(header, 0x20, min + new Vector3(width * cellSize, 0, depth * cellSize));
        header[0x30] = (byte)width;
        header[0x31] = (byte)depth;
        return [.. header, .. Literals(grids)];
    }

    // FastLZ level 1 as literal runs alone: a byte of run length - 1 (0 to 31), then the run.
    private static List<byte> Literals(byte[] data)
    {
        var output = new List<byte>(data.Length + (data.Length / MaxLiteralRun) + 1);
        for (var at = 0; at < data.Length; at += MaxLiteralRun)
        {
            var run = Math.Min(MaxLiteralRun, data.Length - at);
            output.Add((byte)(run - 1));
            output.AddRange(data.AsSpan(at, run));
        }
        return output;
    }

    private static void Int(byte[] b, int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(at), v);

    private static void Float(byte[] b, int at, float v) => BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(at), v);

    private static void Vec(byte[] b, int at, Vector3 v)
    {
        Float(b, at, v.X);
        Float(b, at + 4, v.Y);
        Float(b, at + 8, v.Z);
    }
}
