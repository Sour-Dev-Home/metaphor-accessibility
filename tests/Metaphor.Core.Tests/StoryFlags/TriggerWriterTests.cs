using Metaphor.Features.Field;
using Metaphor.StoryFlags;

namespace Metaphor.Core.Tests.StoryFlags;

/// <summary>The story triggers the tool writes for the objective key's guess (#652): field blocks that play a scene or set
/// a step flag, each with the step it leads to, in the form the mod reads. Made-up scripts, functions and flags only.
/// </summary>
[Trait("Category", "Unit")]
public sealed class TriggerWriterTests
{
    private static StoryNode Node(string script, string function, int[]? needs = null, int[]? sets = null,
        string[]? scenes = null) =>
        new(script, function, needs ?? [], [], sets ?? [], [], scenes ?? [], null) { Id = script + ":" + function };

    [Fact]
    public void ANodeLeadsToItsOwnStepElseTheNextOnesElseNone()
    {
        var steps = TriggerWriter.Steps(
            [Node("a", "x", sets: [0x500, 0x102]), Node("b", "y"), Node("c", "z", sets: [0x101]), Node("d", "w")],
            0x100, 0x110);

        Assert.Equal([0x102, 0x101, 0x101, null], steps);
    }

    [Fact]
    public void OnlyFieldBlocksThatPlayASceneOrSetAStepAreWrittenAndTheModReadsThem()
    {
        var graph = StoryGraph.Build(
            [
                Node("field/source/script/collision/f_0001_002.cnut", "Col_a", sets: [0x101], needs: [0x100], scenes: ["e09_003_001"]),
                Node("field/source/script/door/door_0001_003.cnut", "door_0001", scenes: ["e09_001_001"]),
                Node("field/source/script/init/fini_0001_004.cnut", "init", sets: [0x102]),
                Node("field/source/script/collision/f_0001_002.cnut", "Col_pigeon", sets: [0x900]),
                Node("field/source/script/npc/npc_A.cnut", "talk", sets: [0x103]),
                Node("scheduler/script/schedule_09_01.cnut", "day_01_asa", sets: [0x100]),
                Node("field/source/script/collision/f_1101_003.cnut", "sample", scenes: ["e09_002_001"]),
            ], 0x100, 0x110);

        var read = StoryTriggers.Parse(TriggerWriter.Json(graph, 0x100, 0x110));

        Assert.Equal((0x100, 0x110), (read.FirstStep, read.LastStep));
        Assert.Equal(["f_0001_002:Col_a", "f_0001_003:door_0001", "f_0001_004:init"],
            read.All.Select(t => t.Field + ":" + t.Function).Order(StringComparer.Ordinal));
        var collision = read.All.Single(t => t.Function == "Col_a");
        Assert.Equal((StoryTriggerKind.Collision, 0x101, 0x100), (collision.Kind, collision.Step!.Value, collision.Needs.Single()));
        Assert.Equal(StoryTriggerKind.Door, read.All.Single(t => t.Function == "door_0001").Kind);
        Assert.Equal(StoryTriggerKind.Entry, read.All.Single(t => t.Function == "init").Kind);
    }

    [Fact]
    public void TheCommandWritesTheTriggersFile()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            var target = Path.Combine(folder.FullName, "story-triggers.json");
            var output = new StringWriter();

            Assert.Equal(0, StoryFlagsCommand.Run([folder.FullName, "--objectives", target], output, TextWriter.Null));

            Assert.Contains("wrote story-triggers.json", output.ToString(), StringComparison.Ordinal);
            Assert.Empty(StoryTriggers.Parse(File.ReadAllText(target)).All);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
