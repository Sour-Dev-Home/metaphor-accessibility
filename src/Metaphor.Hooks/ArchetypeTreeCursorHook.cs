using Metaphor.Core;
using Metaphor.Features.Menus;

namespace Metaphor.Hooks;

/// <summary>The Archetype Tree's per-frame step (#1728), <c>academia::tree::Main::vf1</c> (<c>0xacd050</c>) in
/// <c>.ecode</c>: <c>void (Main* layout, float seconds)</c>, a whole function body, which in mode 1 moves the tree's
/// free cursor toward the nearest node, hit-tests it, and on a new node focuses it (which fetches the archetype's name
/// and study state). Observed before the original runs, on the game's own thread, each frame hands
/// <see cref="ArchetypeTreeList"/> a view of the layout read through <see cref="ModuleMemoryReader"/>: whether it takes
/// input, the character whose tree it is (#1995), the node under the cursor, the nodes, and the move (docs/findings/archetype-tree-cursor-jump-static.md, game
/// build 548ddc95…, Steam 18330018).
/// <para>The move calls two of the game's own functions, both whole <c>.ecode</c> bodies and not jump stubs into
/// <c>.text1</c> (ADR 0010): the node position getter <c>0xaa64b0(part, float2* out, int id)</c> on the layout's
/// <c>+0x4880</c> part, which the hit test itself calls for each node (an id outside 1 to 58 gives a fixed spot), and
/// the cursor move <c>0xab4000(Main* layout, const float2* delta)</c>, which the scene's input step calls with the
/// stick's move: it shows the cursor, moves it by the delta within the tree's bounds (scrolling the view), and holds
/// off the snap to the nearest node for a moment. Only an id read from the layout's own node list is passed, the move
/// only in mode 1 with the ready byte set (<see cref="ArchetypeTreeLayout.TakesInput"/>); the position getter alone
/// also gives the list each node's spot for its order (#1728), on a step's key press. A third, the study cost
/// <c>0xf2d4a0(int* classId)</c>, the whole <c>.ecode</c> body the tree's requirement panel (<c>0xabb350</c>) calls for
/// the "MAG needed" figure, gives the focused node's cost with its discounts, once per focus while the details want it
/// (#933, docs/findings/archetype-study-cost-and-discounts-static.md). A fourth, <c>0xa6b9f0(int classId, int character)</c>,
/// the whole <c>.ecode</c> body the same panel asks whether to show "Unknown" for the name, is asked of each node the
/// layout lists, with the layout's own character when it is one of the party's units, once per focus (#2011,
/// docs/findings/archetype-tree-unknown-static.md); what unlocks one shown so is only read, off that panel (#2016). All four come through
/// <see cref="Calls"/>, so the loader hands them over only on a game build this hook names and only where every
/// signature matched exactly once (ground rule 2); on any other build nothing is installed or called. The frame's
/// float travels in <c>xmm1</c>, which the shape passes on untouched.</para></summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed unsafe class ArchetypeTreeCursorHook : IGameHook, IObserves2WithDouble
{
    private const string NodePosition = "ArchetypeTreeNodePosition";
    private const string MoveCursor = "ArchetypeTreeMoveCursor";
    private const string StudyCostCall = "ArchetypeStudyCost";
    private const string NodeSecret = "ArchetypeTreeNodeSecret";

    private readonly IArchetypeTreeList? list;

    // Looked up once: the lookup is slow, and the unlock condition is asked for each frame until it can be read (#2016).
    private readonly nint moduleBase = ModuleMemoryReader.MainModuleBase();

    // (part in rcx, out in rdx, id in r8d): pointer-sized, as rule 9 asks. It returns out.
    private delegate* unmanaged<nint, nint, nint, nint> nodePosition;

    // (layout in rcx, delta in rdx). It returns nothing.
    private delegate* unmanaged<nint, nint, void> moveCursor;

    // (int* class id in rcx): the MAG studying it costs, in eax (#933); pointer-sized, as rule 9 asks.
    private delegate* unmanaged<nint, nint> studyCost;

    // (class id in ecx, character in edx): whether the tree shows it as Unknown, in al (#2011); pointer-sized, as rule 9
    // asks.
    private delegate* unmanaged<nint, nint, nint> nodeSecret;

    public ArchetypeTreeCursorHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        list = services.ArchetypeTreeList;
    }

    public string SignatureName => "ArchetypeTreeMainStep";

    public IReadOnlyList<string> Calls => [NodePosition, MoveCursor, StudyCostCall, NodeSecret];

    public void UseCalls(IReadOnlyDictionary<string, nint> calls)
    {
        ArgumentNullException.ThrowIfNull(calls);
        nodePosition = (delegate* unmanaged<nint, nint, nint, nint>)calls[NodePosition];
        moveCursor = (delegate* unmanaged<nint, nint, void>)calls[MoveCursor];
        studyCost = (delegate* unmanaged<nint, nint>)calls[StudyCostCall];
        nodeSecret = (delegate* unmanaged<nint, nint, nint>)calls[NodeSecret];
    }

    // Node id's cost from the game's own function, which the tree's requirement panel calls with the same class id;
    // null outside 1 to 58 or when it isn't there.
    private int? Cost(int id)
    {
        if (studyCost == null || id is < 1 or > ArchetypeTreeLayout.MaxNodes)
        {
            return null;
        }
        // It reads the int at rcx and writes nothing through it; the array is 64 bytes (ArchetypeTreeCallBuffers), the
        // mod's own, pinned for the call (rule 10).
        var classId = new int[ArchetypeTreeCallBuffers.Ints];
        classId[0] = id;
        fixed (int* at = classId)
        {
            // The int is in eax: the low half of rax; the high half is not the function's.
            return unchecked((int)studyCost((nint)at));
        }
    }

    // Whether the tree shows node id as Unknown for the character; the bool is in al, the rest of rax isn't the
    // function's.
    private bool Secret(int id, int character) => unchecked((byte)nodeSecret(id, character)) != 0;

    public void Observe(nint first, double second)
    {
        if (list is null || first == 0)
        {
            return;
        }
        list.Frame(new View(first, this));
    }

    // Puts the cursor on node id's spot: its position from the game, plus the view's offset, less the cursor, as one move.
    private bool Move(nint layout, int id)
    {
        if (moveCursor == null || Position(layout, id) is not { } position
            || Pair(layout + ArchetypeTreeLayout.View) is not { } view || Pair(layout + ArchetypeTreeLayout.Cursor) is not { } cursor)
        {
            return false;
        }
        var (x, y) = ArchetypeTreeLayout.Delta(view, position, cursor);
        // The move reads 8 bytes from the delta; the array is 64 (ArchetypeTreeCallBuffers).
        var delta = new float[ArchetypeTreeCallBuffers.Floats];
        delta[0] = x;
        delta[1] = y;
        fixed (float* by = delta)
        {
            moveCursor(layout, (nint)by);
        }
        return true;
    }

    // Node id's spot from the game's getter, which the hit test calls the same way; null outside 1 to 58 or when the
    // getter isn't there or gives no finite spot.
    private (float X, float Y)? Position(nint layout, int id)
    {
        if (nodePosition == null || id is < 1 or > ArchetypeTreeLayout.MaxNodes)
        {
            return null;
        }
        // The getter stores 8 bytes, x and y; the array is 64 (ArchetypeTreeCallBuffers) and only those two floats are
        // read. The mod's own arrays, pinned for the call, so nothing is read through a raw pointer here (rule 10).
        var position = new float[ArchetypeTreeCallBuffers.Floats];
        fixed (float* at = position)
        {
            nodePosition(layout + ArchetypeTreeLayout.Positions, (nint)at, id);
        }
        return float.IsFinite(position[0]) && float.IsFinite(position[1]) ? (position[0], position[1]) : null;
    }

    private static (float X, float Y)? Pair(nint address)
    {
        var bytes = new byte[8];
        return ModuleMemoryReader.ReadBytes(address, bytes)
            ? (BitConverter.ToSingle(bytes, 0), BitConverter.ToSingle(bytes, 4))
            : null;
    }

    /// <summary>One frame's view of the layout at <paramref name="layout"/>; every read is guarded and a failed one
    /// reads as nothing there.</summary>
    private sealed class View(nint layout, ArchetypeTreeCursorHook hook) : IArchetypeTreeView
    {
        public bool TakesInput => ArchetypeTreeLayout.TakesInput(Mode, Ready);

        public string InputNote => ArchetypeTreeLayout.InputNote(Mode, Ready);

        public int? Focused =>
            ModuleMemoryReader.ReadInt32(layout + ArchetypeTreeLayout.Focused) is { } id
            && id is >= 1 and <= ArchetypeTreeLayout.MaxNodes
                ? id
                : null;

        // The number is checked against the party's units before it is used (ArchetypeTreeFocus).
        public int? Character => ModuleMemoryReader.ReadInt32(layout + ArchetypeTreeLayout.Character);

        public IReadOnlyList<ArchetypeTreeNode> Nodes => Items() is var (count, items) ? ArchetypeTreeLayout.Read(count, items) : [];

        // Asked only for a node the layout lists and a character the party has.
        public IReadOnlyList<int>? Unnamed =>
            hook.nodeSecret != null && Character is { } unit && unit >= 1 && unit <= GameDataRead.LastUnitNumber
            && Items() is var (count, items)
                ? ArchetypeTreeLayout.Unnamed(count, items, id => hook.Secret(id, unit))
                : null;

        // Plain reads of what the panel was last filled with (#2016): the name through its pane's text element, whose class
        // PaneText checks, and the rank through its sprite.
        public ArchetypeUnlock? Unlock =>
            ArchetypeTreeLayout.UnlockRank(ModuleMemoryReader.ReadInt32(layout + ArchetypeTreeLayout.UnlockRankSprite)) is { } rank
            && ModuleMemoryReader.ReadPointer(layout + ArchetypeTreeLayout.UnlockFollower + PaneDrawn.ElementOffset) is { } element
            && PaneText.Read(element, hook.moduleBase, Bytes) is { } follower
                ? new ArchetypeUnlock(follower, rank)
                : null;

        // Guard pages avoided, as for the drawn panes: the element may have been freed.
        private static byte[]? Bytes(long address, int length)
        {
            var bytes = new byte[length];
            return ModuleMemoryReader.ReadBytesAvoidingGuardPages((nint)address, bytes) ? bytes : null;
        }

        private (int Count, byte[] Items)? Items()
        {
            if (ModuleMemoryReader.ReadInt32(layout + ArchetypeTreeLayout.NodeCount) is not { } count
                || count is <= 0 or > ArchetypeTreeLayout.MaxNodes)
            {
                return null;
            }
            var items = new byte[count * ArchetypeTreeLayout.NodeSize];
            return ModuleMemoryReader.ReadBytes(layout + ArchetypeTreeLayout.Nodes, items) ? (count, items) : null;
        }

        public bool MoveTo(int id) => TakesInput && Nodes.Any(node => node.Id == id) && hook.Move(layout, id);

        // Only for an id from the layout's own node list, as the move.
        public (float X, float Y)? Position(int id) =>
            Nodes.Any(node => node.Id == id) ? hook.Position(layout, id) : null;

        // Only for an id from the layout's own node list, as the move.
        public int? StudyCost(int id) => Nodes.Any(node => node.Id == id) ? hook.Cost(id) : null;

        private int? Mode => ModuleMemoryReader.ReadInt32(layout + ArchetypeTreeLayout.Mode);

        private byte? Ready
        {
            get
            {
                var one = new byte[1];
                return ModuleMemoryReader.ReadBytes(layout + ArchetypeTreeLayout.Ready, one) ? one[0] : null;
            }
        }
    }
}
