using Metaphor.Core.Recording;
using Metaphor.Features.Menus;

namespace Metaphor.Composition;

/// <summary>The views of game memory a port call hands a module for one frame (#1872, ADR 0035): the travel map's and
/// the Archetype Tree's. Each member the module reads goes through the read boundary, as a game read does: recording,
/// it reads the live view and writes the value down; replaying, it answers from the recording. A call that acts on the
/// game (the tree's move, the map's jump) is the mod's output: the tree's move answers whether it went, so its answer
/// is a read, and a replay, which has no live view, does nothing for either.</summary>
public static class RecordedViews
{
    /// <summary>The tree's view <paramref name="live"/>, or none in a replay, read through <paramref name="boundary"/>.
    /// </summary>
    public static IArchetypeTreeView Tree(IArchetypeTreeView? live, IReadBoundary boundary)
    {
        ArgumentNullException.ThrowIfNull(boundary);
        return new TreeView(live, boundary);
    }

    /// <summary>The travel map's view <paramref name="live"/>, or none in a replay, read through
    /// <paramref name="boundary"/>.</summary>
    public static ITravelMapView Map(ITravelMapView? live, IReadBoundary boundary)
    {
        ArgumentNullException.ThrowIfNull(boundary);
        return new MapView(live, boundary);
    }

    // A replay's boundary never asks the live view; a recording always has one.
    private static T Live<T>(T? live)
        where T : class => live ?? throw new InvalidOperationException("a replay reads no game");

    private sealed class TreeView(IArchetypeTreeView? live, IReadBoundary b) : IArchetypeTreeView
    {
        public bool TakesInput => b.Read("ArchetypeTreeView.TakesInput", null, () => Live(live).TakesInput);

        public string InputNote => b.Read("ArchetypeTreeView.InputNote", null, () => Live(live).InputNote);

        public int? Focused => b.Read("ArchetypeTreeView.Focused", null, () => Live(live).Focused);

        public int? Character => b.Read("ArchetypeTreeView.Character", null, () => Live(live).Character);

        public IReadOnlyList<ArchetypeTreeNode> Nodes =>
            b.Read("ArchetypeTreeView.Nodes", null, () => Live(live).Nodes);

        public bool MoveTo(int id) => b.Read("ArchetypeTreeView.MoveTo", RecordJson.Args(id), () => Live(live).MoveTo(id));

        public (float X, float Y)? Position(int id) =>
            b.Read("ArchetypeTreeView.Position", RecordJson.Args(id), () => Live(live).Position(id));

        public int? StudyCost(int id) =>
            b.Read("ArchetypeTreeView.StudyCost", RecordJson.Args(id), () => Live(live).StudyCost(id));

        public IReadOnlyList<int>? Unnamed => b.Read("ArchetypeTreeView.Unnamed", null, () => Live(live).Unnamed);

        public ArchetypeUnlock? Unlock => b.Read("ArchetypeTreeView.Unlock", null, () => Live(live).Unlock);
    }

    private sealed class MapView(ITravelMapView? live, IReadBoundary b) : ITravelMapView
    {
        public (int Kind, int Id)? Pin => b.Read("TravelMapView.Pin", null, () => Live(live).Pin);

        public bool TakesInput => b.Read("TravelMapView.TakesInput", null, () => Live(live).TakesInput);

        public string InputNote => b.Read("TravelMapView.InputNote", null, () => Live(live).InputNote);

        public IReadOnlyList<TravelMapPlace> Places(int kind) =>
            b.Read("TravelMapView.Places", RecordJson.Args(kind), () => Live(live).Places(kind));

        public void Jump(TravelMapPlace place) => live?.Jump(place);
    }
}
