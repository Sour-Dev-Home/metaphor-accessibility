using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace Metaphor.FieldGeometry;

/// <summary>A placed thing in a scene layout: its kind, model id, the instance number at <c>+0x4c</c> (0 for most; a
/// door's equals its <c>.doortbl</c> id), its position, the scale at <c>+0x80</c> and the quaternion at <c>+0x70</c> (identity when a caller
/// leaves it out; that field is a rotation is [NEEDS VERIFICATION], docs/findings/field-ambient-sounds-static.md).</summary>
public readonly record struct SceneEntry(int Kind, int Model, int Instance, Vector3 At, Quaternion Turn = default,
    Vector3 Scale = default)
{
    /// <summary>The entry's rotation, the identity when none was given.</summary>
    public Quaternion Rotation => Turn == default ? Quaternion.Identity : Turn;
}

/// <summary>A prefab a scene layout places, by file name, and the offset it is placed at; null when it is turned or
/// scaled, which isn't applied [NEEDS VERIFICATION].</summary>
public readonly record struct ScenePrefab(string Name, Vector3? Offset);

/// <summary>A scene layout (<c>layout/f_&lt;a&gt;_&lt;b&gt;.layout</c> and <c>layout/prefabs/*_pf.layout</c>):
/// <c>HnXx</c> or <c>00 15 86 78</c>, at <c>+0x14</c> the root's offset, at <c>+0x18</c> and <c>+0x1c</c> the prefab
/// count and offset. A prefab is 0x70 bytes: its file name (0x40), position, a quaternion at <c>+0x50</c>, scale at <c>+0x60</c>. The root holds
/// the same transform, then its entry count and offset at <c>+0x48</c> and <c>+0x4c</c>; an entry is 0xc0 bytes with kind,
/// object id and instance number at <c>+0x40</c>, <c>+0x44</c>, <c>+0x4c</c> and its position at <c>+0x60</c>. On game
/// build 548ddc95… (Steam build 18330018; docs/findings/field-door-positions-static.md).</summary>
public sealed class LayoutScene
{
    /// <summary>An entry's size.</summary>
    public const int EntrySize = 0xc0;

    /// <summary>A prefab reference's size.</summary>
    public const int PrefabSize = 0x70;

    private const int RootAt = 0x14;
    private const int PrefabCountAt = 0x18;
    private const int PrefabsAt = 0x1c;
    private const int NameSize = 0x40;
    private const int RootEntryCount = 0x48;
    private const int RootEntries = 0x4c;
    private const int KindAt = 0x40;
    private const int ObjectAt = 0x44;
    private const int InstanceAt = 0x4c;
    private const int EntryPositionAt = 0x60;
    private const int EntryRotationAt = 0x70;
    private const int EntryScaleAt = 0x80;

    private static ReadOnlySpan<byte> Magic => "HnXx"u8;

    // The other first four bytes the game's layouts start with (#1862): 360 of its 1,660 layouts, the shops' among
    // them, have them and the rest of HnXx's layout (docs/findings/field-geometry-script-exits-static.md).
    private static ReadOnlySpan<byte> OtherMagic => [0x00, 0x15, 0x86, 0x78];

    private LayoutScene(IReadOnlyList<ScenePrefab> prefabs, IReadOnlyList<SceneEntry> entries, bool placed)
    {
        Prefabs = prefabs;
        Entries = entries;
        Placed = placed;
    }

    /// <summary>The prefabs placed, in file order.</summary>
    public IReadOnlyList<ScenePrefab> Prefabs { get; }

    /// <summary>The root's entries, in file order, with the root's offset added when <see cref="Placed"/>.</summary>
    public IReadOnlyList<SceneEntry> Entries { get; }

    /// <summary>Whether the root is neither turned nor scaled, so its entries' positions hold.</summary>
    public bool Placed { get; }

    /// <summary>The scene in <paramref name="bytes"/>, or null when they aren't one or a count runs past the end.</summary>
    public static LayoutScene? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 0x20 ||
            !(bytes[..Magic.Length].SequenceEqual(Magic) || bytes[..Magic.Length].SequenceEqual(OtherMagic)))
        {
            return null;
        }
        var root = BinaryPrimitives.ReadUInt32LittleEndian(bytes[RootAt..]);
        var prefabCount = BinaryPrimitives.ReadUInt32LittleEndian(bytes[PrefabCountAt..]);
        var prefabsAt = BinaryPrimitives.ReadUInt32LittleEndian(bytes[PrefabsAt..]);
        if (!Fits(bytes, prefabsAt, prefabCount, PrefabSize) || !Fits(bytes, root, 1, RootEntries + 4))
        {
            return null;
        }
        var prefabs = new ScenePrefab[prefabCount];
        for (var i = 0; i < prefabs.Length; i++)
        {
            var at = (int)prefabsAt + (i * PrefabSize);
            var name = bytes.Slice(at, NameSize);
            var end = name.IndexOf((byte)0);
            prefabs[i] = new(Encoding.ASCII.GetString(end < 0 ? name : name[..end]), Offset(bytes[(at + NameSize)..]));
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[((int)root + RootEntryCount)..]);
        var entriesAt = BinaryPrimitives.ReadUInt32LittleEndian(bytes[((int)root + RootEntries)..]);
        if (!Fits(bytes, entriesAt, count, EntrySize))
        {
            return null;
        }
        var offset = Offset(bytes[(int)root..]);
        var entries = new List<SceneEntry>();
        for (var i = 0; i < (int)count; i++)
        {
            var entry = bytes.Slice((int)entriesAt + (i * EntrySize), EntrySize);
            entries.Add(new(BinaryPrimitives.ReadInt32LittleEndian(entry[KindAt..]),
                BinaryPrimitives.ReadInt32LittleEndian(entry[ObjectAt..]),
                BinaryPrimitives.ReadInt32LittleEndian(entry[InstanceAt..]),
                Vector(entry[EntryPositionAt..]) + (offset ?? Vector3.Zero),
                new Quaternion(Vector(entry[EntryRotationAt..]), BinaryPrimitives.ReadSingleLittleEndian(entry[(EntryRotationAt + 12)..])), Vector(entry[EntryScaleAt..])));
        }
        return new(prefabs, entries, offset is not null);
    }

    private static bool Fits(ReadOnlySpan<byte> bytes, uint at, uint count, int size) =>
        at <= (uint)bytes.Length && count <= ((uint)bytes.Length - at) / (uint)size;

    // A transform's position when its quaternion is (0, 0, 0, 1) and its scale (1, 1, 1); null otherwise.
    private static Vector3? Offset(ReadOnlySpan<byte> transform)
    {
        var turn = new Quaternion(Vector(transform[0x10..]), BinaryPrimitives.ReadSingleLittleEndian(transform[0x1c..]));
        return turn == Quaternion.Identity && Vector(transform[0x20..]) == Vector3.One ? Vector(transform) : null;
    }

    private static Vector3 Vector(ReadOnlySpan<byte> bytes) => new(BinaryPrimitives.ReadSingleLittleEndian(bytes),
        BinaryPrimitives.ReadSingleLittleEndian(bytes[4..]), BinaryPrimitives.ReadSingleLittleEndian(bytes[8..]));
}
