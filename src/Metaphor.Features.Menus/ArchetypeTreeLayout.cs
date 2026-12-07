using System.Buffers.Binary;
using System.Globalization;

namespace Metaphor.Features.Menus;

/// <summary>One archetype on the tree: its class id (its ClassName position from 1) and the node's state word.</summary>
public sealed record ArchetypeTreeNode(int Id, int State);

/// <summary>Where the Archetype Tree's layout (<c>academia::tree::Main</c>) keeps its cursor and nodes (#1728), and how
/// its node items become <see cref="ArchetypeTreeNode"/>s. Offsets are our reading of game build 548ddc95… (Steam build
/// 18330018): docs/findings/archetype-tree-cursor-jump-static.md.</summary>
public static class ArchetypeTreeLayout
{
    /// <summary><c>Main::vf1</c>'s mode, an <c>int</c>: 1 is the branch that moves and hit-tests the cursor.</summary>
    public const int Mode = 0x38548;

    /// <summary>A byte the scene's input step asks for before it reads the pad (<c>0xab2020</c>); 0 takes no input.
    /// </summary>
    public const int Ready = 0x3855e;

    /// <summary>The node under the cursor, an <c>int</c> class id; <c>0xffff</c> for none.</summary>
    public const int Focused = 0x384e4;

    /// <summary>The view's offset, two floats, added to a node's position for the hit test.</summary>
    public const int View = 0x384f0;

    /// <summary>The cursor, two floats.</summary>
    public const int Cursor = 0x384f8;

    /// <summary>The part whose <c>0xaa64b0</c> gives a node's position by class id.</summary>
    public const int Positions = 0x4880;

    /// <summary>The node items' count, a <c>u32</c> (<c>fw::StaticArray&lt;NodeInfoItem, 58&gt;</c>).</summary>
    public const int NodeCount = 0x379c8;

    /// <summary>The first node item, inline.</summary>
    public const int Nodes = 0x379d0;

    /// <summary>A node item's size.</summary>
    public const int NodeSize = 0x30;

    /// <summary>The most nodes, and the highest class id.</summary>
    public const int MaxNodes = 58;

    /// <summary>The state the hit test skips.</summary>
    public const int Skipped = 2;

    /// <summary>Whether the tree takes the cursor's input: mode 1 and the ready byte set. An unread value takes none.
    /// </summary>
    public static bool TakesInput(int? mode, byte? ready) => mode == 1 && ready is > 0;

    /// <summary>For the report log: whether the tree takes input, and why.</summary>
    public static string InputNote(int? mode, byte? ready) => string.Create(CultureInfo.InvariantCulture,
        $"{(TakesInput(mode, ready) ? "takes input" : "takes no input")}: mode={mode?.ToString(CultureInfo.InvariantCulture) ?? "unread"} ready={ready?.ToString(CultureInfo.InvariantCulture) ?? "unread"}");

    /// <summary>The nodes the cursor can land on, from <paramref name="count"/> items of <see cref="NodeSize"/> bytes,
    /// as the hit test (<c>0xaa4680</c>) takes them: item <c>i</c> is class id <c>i + 1</c> (the id the hit test passes
    /// to the position getter and stores as focused), taken when its first <c>int</c> is from 1 to
    /// <see cref="MaxNodes"/> and its state isn't <see cref="Skipped"/>. A count out of range or short bytes read as
    /// none.</summary>
    public static IReadOnlyList<ArchetypeTreeNode> Read(int count, ReadOnlySpan<byte> items)
    {
        if (count is <= 0 or > MaxNodes || items.Length < count * NodeSize)
        {
            return [];
        }
        var nodes = new List<ArchetypeTreeNode>(count);
        for (var i = 0; i < count; i++)
        {
            var item = items.Slice(i * NodeSize, NodeSize);
            var shown = BinaryPrimitives.ReadInt32LittleEndian(item);
            var state = BinaryPrimitives.ReadInt32LittleEndian(item[4..]);
            if (shown is >= 1 and <= MaxNodes && state != Skipped)
            {
                nodes.Add(new ArchetypeTreeNode(i + 1, state));
            }
        }
        return nodes;
    }

    /// <summary>The move that puts the cursor on a node's spot: the view's offset plus the node's position, less the
    /// cursor. The hit test also scales the node's box (<c>+0x384e8</c>); whether that moves its centre is
    /// [NEEDS VERIFICATION], so the list checks the node under the cursor after each move.</summary>
    public static (float X, float Y) Delta((float X, float Y) view, (float X, float Y) position, (float X, float Y) cursor) =>
        (view.X + position.X - cursor.X, view.Y + position.Y - cursor.Y);
}

/// <summary>One frame's view of the Archetype Tree's layout, which the hook layer hands <see cref="ArchetypeTreeList"/>
/// on the game's thread.</summary>
public interface IArchetypeTreeView
{
    /// <summary>Whether the tree takes the cursor's input now.</summary>
    bool TakesInput { get; }

    /// <summary>Why it does or doesn't, for the report log.</summary>
    string InputNote { get; }

    /// <summary>The class id of the node under the cursor, or null for none or unread.</summary>
    int? Focused { get; }

    /// <summary>The nodes the cursor can land on.</summary>
    IReadOnlyList<ArchetypeTreeNode> Nodes { get; }

    /// <summary>Moves the cursor onto node <paramref name="id"/> through the game's own cursor move; false when its
    /// position or the cursor couldn't be read, or the move can't be called.</summary>
    bool MoveTo(int id);
}
