using System.Buffers.Binary;
using System.Numerics;

namespace Metaphor.FieldGeometry;

/// <summary>A ladder model's two ends: the <c>ladder_bottom</c> and <c>ladder_top</c> nodes <c>fldGmcLadder::vf7</c>
/// builds its volumes at (docs/findings/ladders-join-the-warship-decks-static.md). In the model file a node is its
/// name's length (<c>u16</c>), the name, a 4-byte hash, then its position (three <c>float</c>s), a quaternion and a
/// scale; both nodes of map 187's two ladder models are unturned and unscaled, so their positions are their offsets from
/// the ladder (docs/findings/dungeon-markers-short-of-triggers-static.md). A node's own turn, scale and parent aren't
/// applied, so another model's ends are [NEEDS VERIFICATION]. On game build 548ddc95… (Steam build
/// 18330018).</summary>
public static class LadderModel
{
    private const int HashSize = 4;

    private static ReadOnlySpan<byte> Bottom => "ladder_bottom"u8;

    private static ReadOnlySpan<byte> Top => "ladder_top"u8;

    /// <summary>The model file of a scene entry's <paramref name="kind"/> and <paramref name="model"/>, as the warship's
    /// kind 9 model 210 is <c>o_0009_210_00.GMD</c>.</summary>
    public static string Path(int kind, int model) => string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"COMMON/model/field/object/o_{kind:D4}_{model:D3}_00.GMD");

    /// <summary>The two nodes' offsets from the ladder, or null when the model lacks either: not a ladder.</summary>
    public static (Vector3 Bottom, Vector3 Top)? Ends(ReadOnlySpan<byte> model) =>
        Node(model, Bottom) is { } bottom && Node(model, Top) is { } top ? (bottom, top) : null;

    // The first copy of the name with its own length before it and room for a position after.
    private static Vector3? Node(ReadOnlySpan<byte> model, ReadOnlySpan<byte> name)
    {
        for (var from = 0; from < model.Length;)
        {
            var found = model[from..].IndexOf(name);
            if (found < 0)
            {
                return null;
            }
            var at = from + found;
            var position = at + name.Length + HashSize;
            if (at >= 2 && BinaryPrimitives.ReadUInt16LittleEndian(model[(at - 2)..]) == name.Length &&
                position + 12 <= model.Length)
            {
                return new(BinaryPrimitives.ReadSingleLittleEndian(model[position..]),
                    BinaryPrimitives.ReadSingleLittleEndian(model[(position + 4)..]),
                    BinaryPrimitives.ReadSingleLittleEndian(model[(position + 8)..]));
            }
            from = at + 1;
        }
        return null;
    }
}
