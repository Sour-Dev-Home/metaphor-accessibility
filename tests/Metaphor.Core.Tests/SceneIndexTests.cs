using System.Buffers.Binary;
using System.Text;
using Metaphor.ScriptTable;

namespace Metaphor.Core.Tests;

/// <summary>The scene index (#1619 item 5) and the EVT header, object and <c>CSD_</c> readers it uses. Every file is
/// made up here in the layouts of docs/findings/event-and-scene-data-static.md and
/// docs/findings/csd-camera-set-static.md; no game data.</summary>
[Trait("Category", "Unit")]
public sealed class SceneIndexTests
{
    private sealed record Obj(int Id, int Type, int Resource, short Sub, short Minor);

    private sealed record Cmd(string Code, int Frame, int Object = 0, byte[]? Data = null);

    // A made-up EVT: length at +0x1C, frame rate in the low half of +0x20 (a value in the high half too), 0x510-byte
    // objects and 0x70-byte commands, each command pointing at its own data.
    private static byte[] Evt(int frames, Obj[] objects, params Cmd[] commands)
    {
        const int ObjectsAt = 0x100, ObjectSize = 0x510, CommandSize = 0x70;
        var commandsAt = ObjectsAt + objects.Length * ObjectSize;
        var dataAt = commandsAt + commands.Length * CommandSize;
        var bytes = new byte[dataAt + commands.Sum(c => (c.Data ?? new byte[0x30]).Length)];
        "EVT\0"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x1c), frames);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x20), 0x000c001e);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x30), objects.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x34), ObjectsAt);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x38), ObjectSize);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x40), commands.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x44), commandsAt);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x48), CommandSize);
        for (var i = 0; i < objects.Length; i++)
        {
            var at = ObjectsAt + i * ObjectSize;
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at), objects[i].Id);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at + 0x04), objects[i].Type);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at + 0x10), objects[i].Resource);
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(at + 0x14), objects[i].Sub);
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(at + 0x16), objects[i].Minor);
        }
        for (var i = 0; i < commands.Length; i++)
        {
            var at = commandsAt + i * CommandSize;
            var data = commands[i].Data ?? new byte[0x30];
            Encoding.ASCII.GetBytes(commands[i].Code).CopyTo(bytes, at);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at + 0x08), commands[i].Object);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at + 0x10), commands[i].Frame);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at + 0x18), dataAt);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at + 0x1c), data.Length);
            data.CopyTo(bytes, dataAt);
            dataAt += data.Length;
        }
        return bytes;
    }

    // A 96-byte CSD_ data block: the flag word, then floats from +0x04.
    private static byte[] Camera(int flags, params float[] floats)
    {
        var data = new byte[0x60];
        BinaryPrimitives.WriteInt32LittleEndian(data, flags);
        for (var i = 0; i < floats.Length; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(4 + i * 4), floats[i]);
        }
        return data;
    }

    private static readonly Obj[] Cast =
    [
        new(1, SceneIndexBuilder.CharacterType, 11, 0, 1),
        new(2, 0x00000003, 17, 0, 0),
        new(3, SceneIndexBuilder.ModelType, 115, 0, 2),
        new(4, SceneIndexBuilder.CharacterType, 2136, 0, 2),
    ];

    private static byte[] SceneEvt() => Evt(
        900, Cast,
        new Cmd("CSD_", 300, 0, Camera(273, 10f, 150f, -20f, 170f, -5f, 0f, 37f, 35.86f, 24f)),
        new Cmd("Msg_", 120, 1),
        new Cmd("CSD_", 0, 0, Camera(16, 1f, 2f, 3f, -90f, 10f, 0f, 20f, 67.7f, 24f)),
        new Cmd("MLa_", 40, 4),
        new Cmd("Msg_", 500, 4));

    private const string Graph = """
        {
          "nodes": [
            { "order": 1, "id": "schedule:day_01", "when": "06-01", "needs": [], "needsOff": [], "sets": ["0x1166"],
              "clears": [], "scenes": ["e99_002_001"] },
            { "order": 2, "id": "collision/f_0001:c001", "when": null, "needs": ["0x1168", "0x2a"], "needsOff": ["0x1929"],
              "sets": ["0x1169"], "clears": [], "scenes": ["e99_001_001", "e99_003_001m"] },
            { "order": 3, "id": "door/d:door_0001", "when": null, "needs": ["0x1168"], "needsOff": [], "sets": ["0x116a"],
              "clears": ["0x1929"], "scenes": ["e99_001_001"] }
          ],
          "edges": []
        }
        """;

    private static Dictionary<string, byte[]> Game() => new()
    {
        ["COMMON/event/chapter99/e99_001_001.EVT"] = SceneEvt(),
        ["COMMON/event/chapter99/e99_002_001.EVT"] = Evt(60, [], new Cmd("Fd__", 0)),
        ["COMMON/event/chapter99/e99_009_001.EVT"] = Evt(30, []),
        ["COMMON/event/chapter98/e98_001_001.EVT"] = Evt(30, []),
        ["EN/message/event/e99_001_001.msg"] = Encoding.UTF8.GetBytes(
            "#SPEAKER_ID \"11\"\n@MES_e99_001_001_001\n{\nSecret words.\n}\n" +
            "#SPEAKER_ID \"M2136_002\"\n@MES_e99_001_001_004\n{\nMore.\n}\n" +
            "#SPEAKER_ID \"11\"\n@MES_e99_001_001_005\n{\nAgain.\n}\n"),
    };

    private static IReadOnlyList<SceneEntry> Build(string? scenes = "e99_*") =>
        SceneIndexBuilder.Build(
            new MemoryGameFiles(Game()), "EN", scenes is null ? null : SceneFilter.Parse(scenes),
            SceneIndexBuilder.ParseGraph(Graph)!);

    [Fact]
    public void TheHeaderGivesTheLengthAndTheLowHalfOfTheRateWord()
    {
        Assert.Equal(new EvtHeader(900, 30), EvtTimeline.Header(SceneEvt()));
        Assert.Null(EvtTimeline.Header(new byte[0x40]));
    }

    [Fact]
    public void ObjectsKeepTheirIdTypeAndResourceIds()
    {
        var objects = EvtTimeline.Objects(SceneEvt())!;

        Assert.Equal(new EvtObject(3, 0x00040101, 115, 0, 2), objects[2]);
        Assert.Equal([1, 2, 3, 4], objects.Select(o => o.Id));
    }

    [Fact]
    public void CameraSetsDecodeInFrameOrder()
    {
        var cameras = EvtTimeline.Cameras(SceneEvt())!;

        Assert.Equal([0, 300], cameras.Select(c => c.StartFrame));
        Assert.Equal(new EvtCamera(300, 273, 10f, 150f, -20f, 170f, -5f, 0f, 37f, 35.86f, 24f), cameras[1]);
    }

    [Fact]
    public void ACameraSetTooShortForItsFieldsMakesTheFileUnread()
    {
        var evt = Evt(10, [], new Cmd("CSD_", 0, 0, new byte[0x20]));

        Assert.Null(EvtTimeline.Cameras(evt));
    }

    [Fact]
    public void AnEvtSceneHasItsCountsCastSpeakersAndCuts()
    {
        var scene = Build().Single(e => e.Scene == "e99_001_001");

        Assert.True(scene.Evt);
        Assert.Equal((900, 30), (scene.Frames, scene.FrameRate));
        Assert.Equal(["11", "M2136_002"], scene.Speakers);
        Assert.Equal([new SceneActor(1, 11, 0, 1), new SceneActor(4, 2136, 0, 2)], scene.Characters);
        Assert.Equal([new SceneActor(3, 115, 0, 2)], scene.Models);
        Assert.Equal((2, 2), (scene.Messages, scene.CameraCuts));
        Assert.Equal([0, 300], scene.CameraFrames);
        Assert.Equal(new Dictionary<string, int> { ["CSD_"] = 2, ["MLa_"] = 1, ["Msg_"] = 2 }, scene.Commands);
    }

    [Fact]
    public void AScenesFlagsMergeEveryNodeThatPlaysItInNumberOrder()
    {
        var scene = Build().Single(e => e.Scene == "e99_001_001");

        Assert.Equal(2, scene.Order);
        Assert.Equal(["collision/f_0001:c001", "door/d:door_0001"], scene.Nodes);
        Assert.Equal(["0x2a", "0x1168"], scene.Needs);
        Assert.Equal(["0x1929"], scene.NeedsOff);
        Assert.Equal(["0x1169", "0x116a"], scene.Sets);
        Assert.Equal(["0x1929"], scene.Clears);
    }

    [Fact]
    public void ScenesComeInStoryOrderThenTheFilteredEvtsByIdAndAGraphSceneWithNoEvtStays()
    {
        var index = Build();

        Assert.Equal(["e99_002_001", "e99_001_001", "e99_003_001m", "e99_009_001"], index.Select(e => e.Scene));
        var noEvt = index.Single(e => e.Scene == "e99_003_001m");
        Assert.False(noEvt.Evt);
        Assert.Null(noEvt.Frames);
        Assert.Null(noEvt.CameraCuts);
        Assert.Empty(noEvt.Commands);
        Assert.Null(index.Single(e => e.Scene == "e99_009_001").Order);
    }

    [Fact]
    public void WithNoFilterOnlyTheGraphsScenesAreIndexed()
    {
        Assert.Equal(["e99_002_001", "e99_001_001", "e99_003_001m"], Build(scenes: null).Select(e => e.Scene));
    }

    [Fact]
    public void TheJsonHoldsIdsAndCountsButNoLineText()
    {
        var json = SceneIndexBuilder.ToJson(Build());

        Assert.Contains("\"cameraCuts\": 2", json, StringComparison.Ordinal);
        Assert.Contains("\"object\": 3", json, StringComparison.Ordinal);
        Assert.DoesNotContain("Secret", json, StringComparison.Ordinal);
        Assert.DoesNotContain("MES_", json, StringComparison.Ordinal);
    }

    // A temporary repository (a .git folder beside Metaphor.slnx) holding the made-up game under extracted/ and the graph.
    private static string Repo(string temp)
    {
        Directory.CreateDirectory(Path.Combine(temp, ".git"));
        File.WriteAllText(Path.Combine(temp, "Metaphor.slnx"), "");
        foreach (var (path, bytes) in Game())
        {
            var file = Path.Combine(temp, "extracted", "game", path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, bytes);
        }
        File.WriteAllText(Path.Combine(temp, "graph.json"), Graph);
        return temp;
    }

    [Fact]
    public void TheCommandWritesTheIndexInsideTheRepository()
    {
        var repo = Repo(Path.Combine(Path.GetTempPath(), "scene-index-" + Guid.NewGuid().ToString("N")));
        try
        {
            var output = new StringWriter();
            var error = new StringWriter();

            var code = SceneIndexCommand.Run(
                ["--story-graph", "graph.json", "--extracted", "extracted/game", "--out", "data/scenes/x.json"],
                _ => null, repo, output, error);

            Assert.Equal((0, ""), (code, error.ToString()));
            Assert.Contains("\"scene\": \"e99_001_001\"", File.ReadAllText(Path.Combine(repo, "data", "scenes", "x.json")), StringComparison.Ordinal);
            Assert.Contains("scenes 3, with an EVT 2, camera sets 2", output.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(repo, recursive: true);
        }
    }

    [Fact]
    public void ObjectsTooSmallOrPastTheFileReadAsNull()
    {
        var small = SceneEvt();
        BinaryPrimitives.WriteInt32LittleEndian(small.AsSpan(0x38), 0x10);
        var past = SceneEvt();
        BinaryPrimitives.WriteInt32LittleEndian(past.AsSpan(0x30), 100_000);

        Assert.Null(EvtTimeline.Objects(small));
        Assert.Null(EvtTimeline.Objects(past));
    }

    [Fact]
    public void ACameraSetWhoseDataLiesPastTheFileMakesTheFileUnread()
    {
        var evt = Evt(10, [], new Cmd("CSD_", 0, 0, Camera(0)));
        BinaryPrimitives.WriteInt32LittleEndian(evt.AsSpan(0x100 + 0x18), evt.Length - 0x20);

        Assert.Null(EvtTimeline.Cameras(evt));
    }

    [Fact]
    public void AnEvtWhoseCamerasCantBeReadIndexesAsNoEvt()
    {
        var game = Game();
        game["COMMON/event/chapter99/e99_001_001.EVT"] = Evt(900, Cast, new Cmd("CSD_", 0, 0, new byte[0x20]));

        var scene = SceneIndexBuilder.Build(new MemoryGameFiles(game), "EN", null, SceneIndexBuilder.ParseGraph(Graph)!)
            .Single(e => e.Scene == "e99_001_001");

        Assert.False(scene.Evt);
        Assert.Null(scene.Frames);
        Assert.Empty(scene.Characters);
    }

    [Fact]
    public void NodesOutOfOrderInTheFileStillGiveTheFirstNodeInStoryOrder()
    {
        var reversed = """
            { "nodes": [
              { "order": 9, "id": "late", "needs": ["0x2"], "needsOff": [], "sets": [], "clears": [], "scenes": ["e99_001_001"] },
              { "order": 4, "id": "early", "needs": ["0x1"], "needsOff": [], "sets": [], "clears": [], "scenes": ["e99_001_001"] }
            ] }
            """;

        var scene = SceneIndexBuilder.Build(new MemoryGameFiles(Game()), "EN", null, SceneIndexBuilder.ParseGraph(reversed)!).Single();

        Assert.Equal(4, scene.Order);
        Assert.Equal(["early", "late"], scene.Nodes);
        Assert.Equal(["0x1", "0x2"], scene.Needs);
    }

    [Theory]
    [InlineData("--story-graph graph.json --extracted extracted/game --out ../outside.json")]
    [InlineData("--story-graph graph.json --extracted extracted/game --out Metaphor.slnx")]
    [InlineData("--story-graph graph.json --extracted extracted/game --out .git/x.json")]
    [InlineData("--story-graph graph.json --out")]
    [InlineData("--story-graph missing.json --extracted extracted/game --out data/x.json")]
    [InlineData("--extracted extracted/game --out data/x.json")]
    [InlineData("--story-graph graph.json --out data/x.json --game a --extracted b")]
    [InlineData("--story-graph graph.json --out data/x.json --what x")]
    public void TheCommandRefusesABadPathOrUsageWithTwo(string args)
    {
        var repo = Repo(Path.Combine(Path.GetTempPath(), "scene-index-" + Guid.NewGuid().ToString("N")));
        try
        {
            var error = new StringWriter();

            Assert.Equal(2, SceneIndexCommand.Run(args.Split(' '), _ => null, repo, TextWriter.Null, error));
            Assert.NotEqual("", error.ToString());
            Assert.False(File.Exists(Path.Combine(repo, "data", "x.json")));
            Assert.Equal("", File.ReadAllText(Path.Combine(repo, "Metaphor.slnx")));
        }
        finally
        {
            Directory.Delete(repo, recursive: true);
        }
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"edges\": []}")]
    [InlineData("{\"nodes\": [{\"order\": \"one\", \"id\": \"x\"}]}")]
    public void AFileThatIsntAGraphReadsAsNull(string json)
    {
        Assert.Null(SceneIndexBuilder.ParseGraph(json));
    }
}
