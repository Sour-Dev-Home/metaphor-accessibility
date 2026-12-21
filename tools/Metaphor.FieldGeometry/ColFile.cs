using System.Buffers.Binary;
using System.Numerics;

namespace Metaphor.FieldGeometry;

/// <summary>One cooked triangle mesh of a <c>.COL</c> file, in its model's own space: the record's two tags, the
/// vertices, and three vertex indices a triangle. What the tags mean is [NEEDS VERIFICATION].</summary>
public sealed record ColMesh(int Group, int Tag, IReadOnlyList<Vector3> Vertices, IReadOnlyList<int> Indices);

/// <summary>A placed model's <c>.COL</c> collision file (docs/findings/field-col-meshes-static.md): a version byte,
/// for version 1 a <c>u16</c> mesh count, for the others two zero bytes and then the count, then for each mesh two <c>u16</c> tags, its size and a PhysX 4.1 cooked triangle mesh
/// (<c>NXS</c> <c>MESH</c> version 15). Only the vertices and triangles are read; the mesh's layout is the one PhysX's
/// own loader reads (BSD-3, NVIDIAGameWorks/PhysX, <c>GuMeshFactory.cpp</c>, docs/raw-sources/
/// physx-4.1-cooked-triangle-mesh-2026-12-21.md and CREDITS.md). Bytes after the last listed mesh are ignored. On game
/// build 548ddc95… (Steam build 18330018).</summary>
public static class ColFile
{
    private const int ShortHeaderSize = 3;
    private const int HeaderSize = 5;
    private const int RecordHeaderSize = 8;
    private const int MeshVersion = 15;

    // PhysX's serial flags (GuMeshData.h): the index width.
    private const uint Indices8 = 1 << 2;
    private const uint Indices16 = 1 << 3;

    // Magic "NXS\x01" (little-endian stream), "MESH", version, midphase, flags, vertex and triangle counts.
    private const int MeshHeaderSize = 28;

    /// <summary>The meshes of <paramref name="bytes"/>, or null when they aren't a <c>.COL</c> file: a count or size
    /// running past the end, another mesh version or byte order, or a triangle naming a vertex that isn't there.
    /// </summary>
    public static IReadOnlyList<ColMesh>? Parse(ReadOnlySpan<byte> bytes)
    {
        var at = bytes.Length > 0 && bytes[0] == 1 ? ShortHeaderSize : HeaderSize;
        if (bytes.Length < at)
        {
            return null;
        }
        // The count is the header's last two bytes in both.
        int count = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(at - 2)..]);
        var meshes = new List<ColMesh>();
        for (var i = 0; i < count; i++)
        {
            if (bytes.Length - at < RecordHeaderSize)
            {
                return null;
            }
            int group = BinaryPrimitives.ReadUInt16LittleEndian(bytes[at..]);
            int tag = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(at + 2)..]);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(bytes[(at + 4)..]);
            at += RecordHeaderSize;
            if (size > (uint)(bytes.Length - at) || Mesh(bytes.Slice(at, (int)size), group, tag) is not { } mesh)
            {
                return null;
            }
            meshes.Add(mesh);
            at += (int)size;
        }
        return meshes;
    }

    private static ColMesh? Mesh(ReadOnlySpan<byte> bytes, int group, int tag)
    {
        if (bytes.Length < MeshHeaderSize || !bytes[..8].SequenceEqual("NXS\u0001MESH"u8) ||
            BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..]) != MeshVersion)
        {
            return null;
        }
        var flags = BinaryPrimitives.ReadUInt32LittleEndian(bytes[16..]);
        var vertexCount = BinaryPrimitives.ReadUInt32LittleEndian(bytes[20..]);
        var triangleCount = BinaryPrimitives.ReadUInt32LittleEndian(bytes[24..]);
        var width = (flags & Indices8) != 0 ? 1 : (flags & Indices16) != 0 ? 2 : 4;
        var data = bytes[MeshHeaderSize..];
        if (vertexCount > (uint)data.Length / 12 ||
            triangleCount > (uint)(data.Length - (int)(vertexCount * 12)) / (uint)(3 * width))
        {
            return null;
        }
        var vertices = new Vector3[vertexCount];
        for (var v = 0; v < vertices.Length; v++)
        {
            var vertex = data[(v * 12)..];
            vertices[v] = new(BinaryPrimitives.ReadSingleLittleEndian(vertex),
                BinaryPrimitives.ReadSingleLittleEndian(vertex[4..]), BinaryPrimitives.ReadSingleLittleEndian(vertex[8..]));
        }
        var indices = new int[triangleCount * 3];
        var list = data[((int)vertexCount * 12)..];
        for (var n = 0; n < indices.Length; n++)
        {
            var index = width switch
            {
                1 => list[n],
                2 => BinaryPrimitives.ReadUInt16LittleEndian(list[(n * 2)..]),
                _ => BinaryPrimitives.ReadUInt32LittleEndian(list[(n * 4)..]),
            };
            if (index >= vertexCount)
            {
                return null;
            }
            indices[n] = (int)index;
        }
        return new(group, tag, vertices, indices);
    }
}
