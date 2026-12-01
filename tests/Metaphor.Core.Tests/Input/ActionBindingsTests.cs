using Metaphor.Core.Input;

namespace Metaphor.Core.Tests.Input;

/// <summary>The game's live action-binding map (#1229): walked from its list head, decoded per action, and written as a
/// probe line.</summary>
[Trait("Category", "Unit")]
public sealed class ActionBindingsTests
{
    private const long Map = 0x1000;

    [Fact]
    public void WalkReadsEachNodesActionAndBindings()
    {
        var memory = new FakeMap()
            .Node(0x2000, action: 82, pad: 0x0008, mouse: 0, key: 0x49)
            .Node(0x3000, action: 81, pad: 0x0800, mouse: 2, key: 0x50);

        var bindings = ActionBindings.Walk(Map, memory.Pointer, memory.Int32);

        Assert.NotNull(bindings);
        Assert.Equal(new ActionBinding(0x0008, 0, 0x49), bindings[82]);
        Assert.Equal(new ActionBinding(0x0800, 2, 0x50), bindings[81]);
    }

    [Fact]
    public void AnEmptyMapIsEmpty()
    {
        var bindings = ActionBindings.Walk(Map, new FakeMap().Pointer, new FakeMap().Int32);

        Assert.NotNull(bindings);
        Assert.Empty(bindings);
    }

    [Fact]
    public void AFailedReadIsNull()
    {
        var memory = new FakeMap().Node(0x2000, action: 82, pad: 0x0008, mouse: 0, key: 0x49);
        memory.Forget(0x2000 + 0x14);

        Assert.Null(ActionBindings.Walk(Map, memory.Pointer, memory.Int32));
    }

    [Fact]
    public void AListThatDoesNotCloseIsNull()
    {
        var memory = new FakeMap().Node(0x2000, action: 82, pad: 0x0008, mouse: 0, key: 0x49);
        memory.Loop(0x2000);

        Assert.Null(ActionBindings.Walk(Map, memory.Pointer, memory.Int32));
    }

    [Fact]
    public void ASizePastTheCapIsNull()
    {
        var memory = new FakeMap();
        memory.Size(ActionBindings.MostActions + 1);

        Assert.Null(ActionBindings.Walk(Map, memory.Pointer, memory.Int32));
    }

    [Fact]
    public void ProbeLineListsActionsInOrderWithTheirButtons()
    {
        var bindings = new Dictionary<int, ActionBinding>
        {
            [82] = new(0x0008, 0, 0x49),
            [78] = new(0x8000 | 0x0400, 1, 10000),
            [5] = new(-3, 0, 0x4B),
        };

        Assert.Equal(
            "5=pad:-3 mouse:0 key:0x4b; 78=pad:0x8400(LB and X) mouse:1 key:10000; 82=pad:0x0008(Menu) mouse:0 key:0x49",
            ActionBindings.ProbeLine(bindings));
    }

    // The map as the game lays it out: a list head pointer at map+0x8 and a size at map+0x10; each node's next at
    // +0x0, action at +0x10, pad +0x14, mouse +0x18, key +0x1c.
    private sealed class FakeMap
    {
        private const long Head = 0x9000;
        private readonly Dictionary<long, long> pointers = new() { [Map + 0x8] = Head, [Head] = Head };
        private readonly Dictionary<long, int> ints = new() { [Map + 0x10] = 0 };
        private long last = Head;

        public FakeMap Node(long at, int action, int pad, int mouse, int key)
        {
            pointers[last] = at;
            pointers[at] = Head;
            ints[at + 0x10] = action;
            ints[at + 0x14] = pad;
            ints[at + 0x18] = mouse;
            ints[at + 0x1c] = key;
            ints[Map + 0x10]++;
            last = at;
            return this;
        }

        public void Forget(long at) => ints.Remove(at);

        public void Loop(long at) => pointers[at] = at;

        public void Size(int size) => ints[Map + 0x10] = size;

        public long? Pointer(long at) => pointers.TryGetValue(at, out var value) ? value : null;

        public int? Int32(long at) => ints.TryGetValue(at, out var value) ? value : null;
    }
}
