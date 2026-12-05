using System.Globalization;
using System.Text.Json;

namespace Metaphor.StoryFlags;

/// <summary>Writes a <see cref="StoryGraph"/>'s story triggers as <c>data/objectives/story-triggers.json</c>, the data the
/// objective key's guess reads (#652, #1593): each node on a field (a collision block, a door block or a field entry
/// block) that plays a scene or sets a step flag, in story order, with its flags and the step it leads to. Ids and flags
/// only; no game text.</summary>
public static class TriggerWriter
{
    // f_1101_003 is a test field (docs/findings/story-order-from-scripts-static.md: its script_skip_sample); that the
    // whole 1101 area is test fields, as fini_1101_004 repeating f_0150_004's c001 suggests, is [NEEDS VERIFICATION].
    private const string TestArea = "1101_";

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>The triggers of <paramref name="graph"/> as JSON. <c>steps</c> names the step flags
    /// <paramref name="from"/> to <paramref name="to"/>; a trigger's <c>step</c> is the lowest step flag it sets, else
    /// the one the next node in order that sets one sets, else null (past the range).</summary>
    public static string Json(StoryGraph graph, int from, int to)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var steps = Steps(graph.Nodes, from, to);
        var triggers = graph.Nodes.Select((node, i) => (Node: node, Step: steps[i], Field: StoryGraph.Field(node.Script),
                Kind: Kind(node.Script)))
            .Where(t => t.Field is not null && t.Kind is not null && !t.Field.StartsWith(TestArea, StringComparison.Ordinal) &&
                (t.Node.Scenes.Count > 0 || t.Node.Sets.Any(flag => flag >= from && flag <= to)))
            .Select(t => new
            {
                id = t.Node.Id,
                field = "f_" + t.Field,
                kind = t.Kind,
                function = t.Node.Function,
                needs = t.Node.Needs.Select(Hex),
                needsOff = t.Node.NeedsOff.Select(Hex),
                sets = t.Node.Sets.Select(Hex),
                step = t.Step is { } step ? Hex(step) : null,
            });
        var data = new
        {
            generatedBy = "tools/Metaphor.StoryFlags --objectives",
            steps = new { from = Hex(from), to = Hex(to) },
            triggers,
        };
        return JsonSerializer.Serialize(data, Options) + "\n";
    }

    /// <summary>Each node's step: the lowest flag in <paramref name="from"/> to <paramref name="to"/> it sets, else the next
    /// later node's that sets one, else null.</summary>
    public static IReadOnlyList<int?> Steps(IReadOnlyList<StoryNode> nodes, int from, int to)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        var steps = new int?[nodes.Count];
        int? next = null;
        for (var i = nodes.Count - 1; i >= 0; i--)
        {
            var own = nodes[i].Sets.Where(flag => flag >= from && flag <= to).Select(flag => (int?)flag).Min();
            next = own ?? next;
            steps[i] = next;
        }
        return steps;
    }

    // collision/f_*, door/door_* and init/fini_* scripts; the field's own name says which field.
    private static string? Kind(string script) => Path.GetFileName(Path.GetDirectoryName(script)) switch
    {
        "collision" => "collision",
        "door" => "door",
        "init" => "entry",
        _ => null,
    };

    private static string Hex(int flag) => string.Create(CultureInfo.InvariantCulture, $"0x{flag:x}");
}
