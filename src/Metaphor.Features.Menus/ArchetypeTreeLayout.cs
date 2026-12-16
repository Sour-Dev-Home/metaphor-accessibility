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

    /// <summary>The character whose tree is shown, an <c>int</c>: the first field of the data each opening, pick row and
    /// LB or RB switch copies to <c>+0x379b8</c>, from the character whose node states it holds
    /// (docs/findings/archetype-tree-character-and-buttons-static.md).</summary>
    public const int Character = 0x379b8;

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

    /// <summary>The text pane with the follower's name under the panel's "Unlock Condition" (#2016,
    /// docs/findings/archetype-tree-unknown-static.md): the panel at <c>+0x1c9c0</c>, its pane array at <c>+0x7b50</c>,
    /// whose first item is inline at <c>+0x10</c>.</summary>
    public const int UnlockFollower = 0x1c9c0 + 0x7b50 + 0x10;

    /// <summary>The sprite of the rank needed with that follower, an <c>int</c>: the panel's rank badge at
    /// <c>+0x7c40</c>, its sprite at <c>+0xb40</c>, whose id is at <c>+0xd0</c>.</summary>
    public const int UnlockRankSprite = 0x1c9c0 + 0x7c40 + 0xb40 + 0xd0;

    /// <summary>The rank a needed rank's sprite shows: <c>0xbfcc40</c> gives rank 1 to 8 the sprite <c>0x3fa</c> plus the
    /// rank, and any other -1; null for that or an unread one.</summary>
    public static int? UnlockRank(int? sprite) => sprite is >= 0x3fa + 1 and <= 0x3fa + 8 ? sprite - 0x3fa : null;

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

    /// <summary>The class ids the tree doesn't name (docs/findings/archetype-tree-unknown-static.md), from
    /// <paramref name="count"/> items as <see cref="Read"/> takes them: those it shows as "Unknown", which
    /// <paramref name="secret"/> tells, and those in state <see cref="Skipped"/>, which a requirement names "???". Null
    /// when the items can't be used, so nothing is taken as known or Unknown.</summary>
    public static IReadOnlyList<int>? Unnamed(int count, ReadOnlySpan<byte> items, Func<int, bool> secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        if (count is <= 0 or > MaxNodes || items.Length < count * NodeSize)
        {
            return null;
        }
        var unnamed = new List<int>();
        for (var i = 0; i < count; i++)
        {
            var item = items.Slice(i * NodeSize, NodeSize);
            if (BinaryPrimitives.ReadInt32LittleEndian(item) is >= 1 and <= MaxNodes
                && (BinaryPrimitives.ReadInt32LittleEndian(item[4..]) == Skipped || secret(i + 1)))
            {
                unnamed.Add(i + 1);
            }
        }
        return unnamed;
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

    /// <summary>The character whose tree is shown (<see cref="ArchetypeTreeLayout.Character"/>), or null when unread.
    /// </summary>
    int? Character { get; }

    /// <summary>The nodes the cursor can land on.</summary>
    IReadOnlyList<ArchetypeTreeNode> Nodes { get; }

    /// <summary>Moves the cursor onto node <paramref name="id"/> through the game's own cursor move; false when its
    /// position or the cursor couldn't be read, or the move can't be called.</summary>
    bool MoveTo(int id);

    /// <summary>Node <paramref name="id"/>'s spot on the tree, from the game's own position getter (the one the hit test
    /// uses), without the view's scroll; null when it can't be read.</summary>
    (float X, float Y)? Position(int id);

    /// <summary>The MAG studying node <paramref name="id"/> costs as the tree's requirement panel shows it, discounts
    /// included, from the game's own cost function (#933); 0 for one studied, null when it can't be called.</summary>
    int? StudyCost(int id);

    /// <summary>The class ids the tree doesn't name for its character, from the game's own test
    /// (<see cref="ArchetypeTreeLayout.Unnamed"/>, #2011); null when it can't be asked.</summary>
    IReadOnlyList<int>? Unnamed { get; }

    /// <summary>The unlock condition the tree's panel was last filled with (#2016), shown only for an archetype the tree
    /// shows as "Unknown"; null when its follower's name or its rank can't be read.</summary>
    ArchetypeUnlock? Unlock { get; }
}

/// <summary>An archetype's name and its place, line and rank in it (the <c>ClassName_&lt;line&gt;_&lt;rank&gt;</c> label's
/// numbers), which order the list (#1728) and are never said: "rank" is the one a character has earned (#1995).
/// </summary>
public sealed record ArchetypeNodeName(string Name, int Line, int Rank);

/// <summary>The list's order (#1728, the maintainer's decision of 2026-12-07): line by line in the order the lines sit on
/// the tree, and within a line from its base outwards. Each archetype's line is its ClassName label's
/// (docs/findings/class-name-and-battle-item-tab-serials.md); where it sits is the game's own node position
/// (docs/findings/archetype-tree-cursor-jump-static.md). A line's base is taken as its lowest rank; lines go in reading
/// order of their bases (top to bottom, then left to right), and a line's archetypes by their distance from its base,
/// then rank. All three are [NEEDS VERIFICATION] against the tree as shown: the labels' ranks
/// give no tier (a line's third is an elite in some lines and a royal archetype in others), and the list logs each
/// line's base spot on its first step so a session can pin the layout. Without every position, lines go by number and
/// archetypes by rank.</summary>
public static class ArchetypeTreeOrder
{
    // Spots this close count as one row or one distance: the positions are floats from a layout.
    private const float Tolerance = 1f;

    /// <summary>The class ids of <paramref name="nodes"/> in the list's order.</summary>
    public static IReadOnlyList<int> Of(IEnumerable<(int Id, ArchetypeNodeName Name, (float X, float Y)? At)> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        var all = nodes.ToList();
        if (all.Any(node => node.At is null))
        {
            return [.. all.OrderBy(node => node.Name.Line).ThenBy(node => node.Name.Rank).ThenBy(node => node.Id)
                .Select(node => node.Id)];
        }
        var lines = all.GroupBy(node => node.Name.Line).Select(line =>
        {
            var members = line.ToList();
            var at = members.OrderBy(node => node.Name.Rank).ThenBy(node => node.Id).First().At!.Value;
            var away = Groups(members.Select(node => Distance(at, node.At!.Value)));
            var ordered = members
                .OrderBy(node => away(Distance(at, node.At!.Value)))
                .ThenBy(node => node.Name.Rank)
                .ThenBy(node => node.Id)
                .Select(node => node.Id);
            return (Base: at, Line: line.Key, Ids: ordered.ToList());
        }).ToList();
        var row = Groups(lines.Select(line => line.Base.Y));
        return [.. lines.OrderBy(line => row(line.Base.Y)).ThenBy(line => line.Base.X).ThenBy(line => line.Line)
            .SelectMany(line => line.Ids)];
    }

    private static float Distance((float X, float Y) from, (float X, float Y) to) =>
        MathF.Sqrt(((to.X - from.X) * (to.X - from.X)) + ((to.Y - from.Y) * (to.Y - from.Y)));

    // Each value's group, counted up from the smallest: sorted values within Tolerance of the one before share a group.
    private static Func<float, int> Groups(IEnumerable<float> values)
    {
        var group = new Dictionary<float, int>();
        float? last = null;
        var at = 0;
        foreach (var value in values.Distinct().Order())
        {
            if (last is { } before && value - before > Tolerance)
            {
                at++;
            }
            group[value] = at;
            last = value;
        }
        return value => group[value];
    }
}
