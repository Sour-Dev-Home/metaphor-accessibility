namespace Metaphor.StoryFlags;

/// <summary>An edge: <see cref="From"/> sets <see cref="Flag"/>, which <see cref="To"/> needs on; or, with a null flag,
/// <see cref="From"/>'s calendar slot comes before <see cref="To"/>'s.</summary>
public readonly record struct StoryEdge(string From, string To, int? Flag);

/// <summary>The story's flag dependency graph over a range of story flags: the nodes in story order and the edges
/// between them.</summary>
public sealed class StoryGraph
{
    /// <summary>Where the story's step flags end by default, an assumption marked [NEEDS VERIFICATION] in
    /// docs/findings/story-order-from-scripts-static.md: a block touching a flag past the range up to here is later
    /// story.</summary>
    public const int DefaultStoryEnd = 0x12ff;

    private static readonly string[] Slots = ["yoake", "asa", "gozen", "hiru", "yugata", "yoru", "shinya"];

    private StoryGraph(IReadOnlyList<StoryNode> nodes, IReadOnlyList<StoryEdge> edges)
    {
        Nodes = nodes;
        Edges = edges;
        next = edges.ToLookup(e => e.From, e => e.To);
    }

    private readonly ILookup<string, string> next;

    /// <summary>The nodes in story order: setters before the nodes that need their flags, calendar slots in order.
    /// </summary>
    public IReadOnlyList<StoryNode> Nodes { get; }

    /// <summary>Every edge between two kept nodes.</summary>
    public IReadOnlyList<StoryEdge> Edges { get; }

    /// <summary>Keeps the nodes that set, need on or need off a flag in <paramref name="from"/> to
    /// <paramref name="to"/> and neither need nor set a story flag past <paramref name="to"/> (up to
    /// <paramref name="storyEnd"/>); then, under the same bound, the nodes playing a scene of a chapter those play, up
    /// to the last scene they play, and the nodes that set a flag a kept node needs; links them and orders them.
    /// </summary>
    public static StoryGraph Build(IEnumerable<StoryNode> all, int from, int to, int storyEnd = DefaultStoryEnd)
    {
        bool Later(int f) => f > to && f <= storyEnd;
        var candidates = all.Where(n => !n.Needs.Any(Later) && !n.Sets.Any(Later)).ToList();
        bool InRange(int f) => f >= from && f <= to;
        var kept = candidates.Where(n => n.Sets.Any(InRange) || n.Needs.Any(InRange) || n.NeedsOff.Any(InRange)).ToList();
        // The scene chapters (the "e01" of e01_004_001) those nodes play: other nodes playing a scene of them, up to
        // the last scene played, join, as a dungeon's scenes hang off its own flags rather than the story's.
        var scenes = kept.SelectMany(n => n.Scenes).Where(s => s[0] == 'e').ToList();
        var chapters = scenes.Select(s => s[..3]).ToHashSet();
        var lastScene = scenes.Order(StringComparer.Ordinal).LastOrDefault() ?? "";
        kept.AddRange(candidates.Where(n => !kept.Contains(n) && n.Scenes.Any(s =>
            chapters.Contains(s[..3]) && string.CompareOrdinal(s, lastScene) <= 0)));
        // The fields those nodes are on (0150_001 of fini_0150_001 or door_0150_001): their scripts' other blocks
        // that set a flag and need none join, such as a dungeon's entry setting its progress flags.
        var fields = kept.Select(n => Field(n.Script)).OfType<string>().ToHashSet();
        kept.AddRange(candidates.Where(n => !kept.Contains(n) && n.Needs.Count == 0 && n.Sets.Count > 0 &&
            Field(n.Script) is { } field && fields.Contains(field)));
        var keptIds = kept.Select(n => n.Id).ToHashSet();
        for (var added = true; added;)
        {
            var needed = kept.SelectMany(n => n.Needs).ToHashSet();
            var more = candidates.Where(n => !keptIds.Contains(n.Id) && n.Sets.Any(needed.Contains)).ToList();
            kept.AddRange(more);
            keptIds.UnionWith(more.Select(n => n.Id));
            added = more.Count > 0;
        }

        var edges = new List<StoryEdge>();
        var setters = kept.SelectMany(n => n.Sets.Select(f => (Flag: f, Node: n))).ToLookup(p => p.Flag, p => p.Node);
        foreach (var node in kept)
        {
            foreach (var flag in node.Needs)
            {
                edges.AddRange(setters[flag].Where(s => s.Id != node.Id).Select(s => new StoryEdge(s.Id, node.Id, flag)));
            }
        }
        var dated = kept.Where(n => n.When is not null).OrderBy(n => SlotKey(n.When!), StringComparer.Ordinal).ToList();
        for (var i = 1; i < dated.Count; i++)
        {
            edges.Add(new(dated[i - 1].Id, dated[i].Id, null));
        }
        return new(Order(kept, edges), edges);
    }

    /// <summary>The calendar slot of a scheduler function, such as <c>06-02 asa</c> for <c>day_02_asa</c> in
    /// <c>schedule_01_06</c>, or null for any other function.</summary>
    public static string? When(string script, string function)
    {
        var file = Path.GetFileNameWithoutExtension(script);
        var parts = function.Split('_');
        if (!file.StartsWith("schedule_", StringComparison.Ordinal) || parts.Length != 3 || parts[0] != "day" ||
            !Slots.Contains(parts[2]) || file.Split('_') is not [_, _, var month])
        {
            return null;
        }
        return $"{month}-{parts[1]} {parts[2]}";
    }

    /// <summary>Whether <paramref name="later"/> can be reached from <paramref name="earlier"/> by the edges.</summary>
    public bool Reaches(string earlier, string later)
    {
        var seen = new HashSet<string> { earlier };
        var queue = new Queue<string>([earlier]);
        while (queue.TryDequeue(out var at))
        {
            foreach (var to in next[at])
            {
                if (to == later)
                {
                    return true;
                }
                if (seen.Add(to))
                {
                    queue.Enqueue(to);
                }
            }
        }
        return false;
    }

    /// <summary>The field a script belongs to: <c>0150_001</c> for <c>.../init/fini_0150_001.cnut</c>,
    /// <c>.../door/door_0150_001.cnut</c> or <c>.../collision/f_0150_001.cnut</c>; null for any other script.</summary>
    public static string? Field(string script)
    {
        var name = Path.GetFileNameWithoutExtension(script);
        var parts = name.Split('_');
        return parts is [("f" or "fini" or "door"), { Length: 4 } a, { Length: 3 } b] && a.All(char.IsAsciiDigit) &&
            b.All(char.IsAsciiDigit) ? $"{a}_{b}" : null;
    }

    private static string SlotKey(string when)
    {
        var space = when.IndexOf(' ', StringComparison.Ordinal);
        return $"{when[..space]}-{Array.IndexOf(Slots, when[(space + 1)..])}";
    }

    // Kahn's order. Among ready nodes the one with the lowest story key goes first: its first scene id (scene ids
    // mostly rise with the story, e01_005_001 before e02_001_001), else for a calendar slot the next slot's scene,
    // else its field's first scene, else the highest key of the nodes it waits on, else last; then the lowest flag it
    // needs or sets, then its id. Nodes in a cycle come last, by id. All comparisons are ordinal.
    private static List<StoryNode> Order(List<StoryNode> nodes, List<StoryEdge> edges)
    {
        const string Last = "￿";
        var links = edges.DistinctBy(e => (e.From, e.To)).ToList();
        var incoming = nodes.ToDictionary(n => n.Id, _ => 0);
        foreach (var edge in links)
        {
            incoming[edge.To]++;
        }
        var next = links.ToLookup(e => e.From, e => e.To);
        var previous = links.ToLookup(e => e.To, e => e.From);
        var byId = nodes.ToDictionary(n => n.Id);
        var keys = new Dictionary<string, string>();
        static string? FirstScene(StoryNode n) => n.Scenes.Where(s => s[0] == 'e').Order(StringComparer.Ordinal).FirstOrDefault();
        // A calendar slot that plays no scene takes the first scene of the slots after it.
        var ahead = new Dictionary<string, string>();
        string? carried = null;
        foreach (var n in nodes.Where(n => n.When is not null).OrderByDescending(n => SlotKey(n.When!), StringComparer.Ordinal))
        {
            carried = FirstScene(n) ?? carried;
            if (carried is not null)
            {
                ahead[n.Id] = carried;
            }
        }
        // A field's first scene, for its blocks that play none and wait on nothing (a dungeon entry setting a flag).
        var fieldScene = nodes.Select(n => (Field: Field(n.Script), Scene: FirstScene(n)))
            .Where(p => p.Field is not null && p.Scene is not null)
            .GroupBy(p => p.Field!)
            .ToDictionary(g => g.Key, g => g.Select(p => p.Scene!).Order(StringComparer.Ordinal).First());
        string StoryKey(StoryNode n) => FirstScene(n) ?? ahead.GetValueOrDefault(n.Id)
            ?? (Field(n.Script) is { } field ? fieldScene.GetValueOrDefault(field) : null)
            ?? previous[n.Id].Select(p => keys.GetValueOrDefault(p, Last)).Where(k => k != Last)
                .Order(StringComparer.Ordinal).LastOrDefault()
            ?? Last;
        (string, int, string) Key(StoryNode n)
        {
            keys[n.Id] = StoryKey(n);
            return (keys[n.Id], n.Needs.Concat(n.Sets).DefaultIfEmpty(int.MaxValue).Min(), n.Id);
        }
        var comparer = Comparer<(string Story, int Flag, string Id)>.Create((a, b) =>
            string.CompareOrdinal(a.Story, b.Story) is var story and not 0 ? story
            : a.Flag.CompareTo(b.Flag) is var flag and not 0 ? flag
            : string.CompareOrdinal(a.Id, b.Id));
        var ready = new SortedSet<(string, int, string)>(nodes.Where(n => incoming[n.Id] == 0).Select(Key), comparer);
        var order = new List<StoryNode>();
        while (ready.Count > 0)
        {
            var first = ready.Min;
            ready.Remove(first);
            var node = byId[first.Item3];
            order.Add(node);
            foreach (var to in next[node.Id])
            {
                if (--incoming[to] == 0)
                {
                    ready.Add(Key(byId[to]));
                }
            }
        }
        var placed = order.Select(n => n.Id).ToHashSet();
        order.AddRange(nodes.Where(n => !placed.Contains(n.Id)).OrderBy(n => n.Id, StringComparer.Ordinal));
        return order;
    }
}
