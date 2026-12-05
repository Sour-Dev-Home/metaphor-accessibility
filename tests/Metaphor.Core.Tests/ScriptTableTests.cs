using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Metaphor.Core.Messages;
using Metaphor.ScriptTable;

namespace Metaphor.Core.Tests;

/// <summary>The dev-only cutscene script table (#1015): rows in timeline order with frames from a scene's EVT, msg-only
/// and movie scenes in file order, speakers named through the character table, and the scene filter. Every file is
/// made up here in the layouts of docs/findings/event-and-scene-data-static.md and
/// docs/raw-sources/game-names-static-2026-11-20.md; no game data.</summary>
[Trait("Category", "Unit")]
public sealed class ScriptTableTests : IDisposable
{
    private readonly string temp = Path.Combine(Path.GetTempPath(), "script-table-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(temp, recursive: true);
        }
        catch (DirectoryNotFoundException)
        {
        }
    }

    // A made-up EVT: the header fields the reader uses, then 0x70-byte commands, each pointing at its own data.
    internal static byte[] Evt(params (string Code, int Frame, int LineIndex)[] commands)
    {
        const int CommandsAt = 0x100;
        const int CommandSize = 0x70;
        const int DataSize = 0x30;
        var dataAt = CommandsAt + commands.Length * CommandSize;
        var bytes = new byte[dataAt + commands.Length * DataSize];
        "EVT\0"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x10), bytes.Length);
        bytes[0x20] = 30;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x40), commands.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x44), CommandsAt);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x48), CommandSize);
        for (var i = 0; i < commands.Length; i++)
        {
            var at = CommandsAt + i * CommandSize;
            var data = dataAt + i * DataSize;
            Encoding.ASCII.GetBytes(commands[i].Code).CopyTo(bytes, at);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at + 0x10), commands[i].Frame);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at + 0x18), data);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at + 0x1c), DataSize);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(data + 0x04), (ushort)commands[i].LineIndex);
        }
        return bytes;
    }

    // A made-up CharaID.bin: a 16-byte header naming 101 entries, then 0x6c-byte entries whose default key is the MD5 of
    // a label, every slot's flag none. An entry with no label keeps the MD5 of the empty string, as unused ones do.
    internal static byte[] CharaId(params (int Character, string Label)[] names)
    {
        const int Entries = 101;
        const int EntrySize = 0x6c;
        var bytes = new byte[0x10 + Entries * EntrySize];
        "CHARA"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), Entries);
        for (var n = 0; n < Entries; n++)
        {
            var at = 0x10 + n * EntrySize;
            Convert.FromHexString(MessageLibrary.LabelHash("")).CopyTo(bytes, at);
            for (var slot = 0; slot < 5; slot++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at + 0x10 + slot * 0x12 + 0x10), 0xffff);
            }
        }
        foreach (var (character, label) in names)
        {
            Convert.FromHexString(MessageLibrary.LabelHash(label)).CopyTo(bytes, 0x10 + character * EntrySize);
        }
        return bytes;
    }

    private static byte[] Text(string text) => Encoding.UTF8.GetBytes(text);

    private const string NameFile = """
        @NAME_007
        {
        Ada
        }
        """;

    private const string TimedScene = """
        #SPEAKER_ID "7"
        @MES_e99_001_001_001
        {
        <NS>Stranger<NE>
        <VOICE "v_e99_001_001_001_c007">
        I am <CHAR_NAME 7>.
        <WAIT>
        }
        #SPEAKER_ID "M0001_001"
        @MES_e99_001_001_002
        {
        <NS>Guard<NE>
        Who sent <CHAR_NAME 42> for <ITEM 7>?
        }
        @MES_e99_001_001_003
        {
        The gate opens.
        }
        @MES_e99_001_001_004
        {
        Never shown.
        }
        """;

    private const string OpeningScene = """
        @MES_e98_001_001_001
        {
        First.
        }
        @MES_e98_001_001_002
        {
        Second.
        }
        """;

    private const string MovieScene = """
        #SPEAKER_ID "7"
        @MES_e97_001_001_001
        {
        <NS>Stranger<NE>
        On screen.
        }
        """;

    private static Dictionary<string, byte[]> Game() => new()
    {
        ["COMMON/init/data/CharaID.bin"] = CharaId((7, "NAME_007")),
        ["EN/message/CharaName.msg"] = Text(NameFile),
        // Out of frame order on purpose, with another command between, and a line said twice.
        ["COMMON/event/chapter99/e99_001_001.EVT"] =
            Evt(("Msg_", 200, 3), ("Fd__", 0, 0), ("Msg_", 50, 1), ("Msg_", 120, 2), ("Msg_", 260, 1)),
        ["COMMON/event/chapter99/e99_001_001.ECS"] = [1, 2, 3],
        ["EN/message/event/e99_001_001.msg"] = Text(TimedScene),
        // A folder down, as the daily, follower and quest scenes' lines are.
        ["EN/message/event/daily/e98_001_001.msg"] = Text(OpeningScene),
        ["COMMON/movie/event/e97_001_001.usm"] = [0],
        ["EN/message/event/e97_001_001.msg"] = Text(MovieScene),
        ["FR/message/event/e98_001_001.msg"] = Text("@MES_e98_001_001_001\n{\nPremier.\n}\n"),
    };

    private static ScriptTableResult Build(string language = "EN", string? scenes = null) =>
        ScriptTableBuilder.Build(new MemoryGameFiles(Game()), language, SceneFilter.Parse(scenes));

    [Fact]
    public void AnEvtScenesRowsFollowItsTimelineWithFrames()
    {
        var rows = Build().Rows.Where(r => r.Scene == "e99_001_001").ToList();

        Assert.All(rows, r => Assert.Equal("evt", r.Source));
        Assert.Equal(
            ["MES_e99_001_001_001", "MES_e99_001_001_002", "MES_e99_001_001_003", "MES_e99_001_001_001", "MES_e99_001_001_004"],
            rows.Select(r => r.Label));
        Assert.Equal([1, 2, 3, 4, 5], rows.Select(r => r.Order));
        Assert.Equal([50, 120, 200, 260, null], rows.Select(r => r.StartFrame));
    }

    [Fact]
    public void ARowCarriesItsSpeakerCleanTextAndVoice()
    {
        var rows = Build().Rows.Where(r => r.Scene == "e99_001_001").ToList();

        Assert.Equal(new ScriptRow("e99_001_001", "evt", 1, "MES_e99_001_001_001", "7", "Ada", "I am Ada.", 50,
            "v_e99_001_001_001_c007"), rows[0]);
        // A speaker id that isn't a character number keeps the name the file stores; a name the table can't give keeps
        // its tag.
        Assert.Equal(("M0001_001", "Guard", "Who sent <CHAR_NAME 42> for <ITEM 7>?", (string?)null),
            (rows[1].SpeakerId, rows[1].SpeakerName, rows[1].Text, rows[1].Voice));
        Assert.Equal((null, null), (rows[2].SpeakerId, rows[2].SpeakerName));
    }

    [Fact]
    public void ASceneWithNoEvtIsMsgOnlyInFileOrderWithNoTiming()
    {
        var rows = Build().Rows.Where(r => r.Scene == "e98_001_001").ToList();

        Assert.Equal(["msg-only", "msg-only"], rows.Select(r => r.Source));
        Assert.Equal([1, 2], rows.Select(r => r.Order));
        Assert.Equal(["First.", "Second."], rows.Select(r => r.Text));
        Assert.All(rows, r => Assert.Null(r.StartFrame));
    }

    [Fact]
    public void ASceneWithAMovieIsMovie()
    {
        var row = Assert.Single(Build().Rows, r => r.Scene == "e97_001_001");

        Assert.Equal(("movie", "Ada", (int?)null), (row.Source, row.SpeakerName, row.StartFrame));
    }

    [Fact]
    public void TheSceneFilterKeepsOnlyMatchingScenes()
    {
        Assert.Equal(["e98_001_001"], Build(scenes: "e98_*").Rows.Select(r => r.Scene).Distinct());
        Assert.Equal(["e97_001_001", "e99_001_001"],
            Build(scenes: "e99_*,e97_00?_001").Rows.Select(r => r.Scene).Distinct().Order());
        Assert.Empty(Build(scenes: "e01_*").Rows);
    }

    [Fact]
    public void TheLanguageChoosesTheMessageFiles()
    {
        var row = Assert.Single(Build(language: "FR").Rows, r => r.Text is not null);

        Assert.Equal(("e98_001_001", "Premier."), (row.Scene, row.Text));
    }

    [Fact]
    public void TheSummaryCountsScenesBySourceAndLinesWithTimingSpeakerAndVoice()
    {
        var summary = Build().Summary;

        Assert.Equal(new Dictionary<string, int> { ["evt"] = 1, ["movie"] = 1, ["msg-only"] = 1 }, summary.ScenesBySource);
        Assert.Equal((8, 4, 4, 2), (summary.Lines, summary.WithTiming, summary.WithSpeaker, summary.WithVoice));
        Assert.Equal(1, summary.MessagesNotInTimeline);
        Assert.Equal(0, summary.TimelineLinesWithNoMessage);
        Assert.Equal(0, summary.UnreadableFiles);
    }

    [Fact]
    public void AnEvtThatWontParseLeavesItsSceneUntimedAndIsCounted()
    {
        var game = Game();
        game["COMMON/event/chapter99/e99_001_001.EVT"] = [1, 2, 3];

        var table = ScriptTableBuilder.Build(new MemoryGameFiles(game), "EN", SceneFilter.Parse("e99_*"));

        Assert.All(table.Rows, r => Assert.Equal(("msg-only", (int?)null), (r.Source, r.StartFrame)));
        Assert.Equal(1, table.Summary.UnreadableFiles);
    }

    [Fact]
    public void ACommandTablePastTheFileEndsTheTimeline()
    {
        var bytes = Evt(("Msg_", 10, 1));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x40), int.MaxValue);

        Assert.Null(EvtTimeline.MessageLines(bytes));
    }

    [Fact]
    public void ATimelineLineMissingFromTheMessageFileKeepsItsLabelAndFrame()
    {
        var game = Game();
        game["COMMON/event/chapter99/e99_001_001.EVT"] = Evt(("Msg_", 10, 9));

        var table = ScriptTableBuilder.Build(new MemoryGameFiles(game), "EN", SceneFilter.Parse("e99_*"));

        Assert.Equal(("MES_e99_001_001_009", 10, (string?)null), (table.Rows[0].Label, table.Rows[0].StartFrame, table.Rows[0].Text));
        Assert.Equal(1, table.Summary.TimelineLinesWithNoMessage);
    }

    [Fact]
    public void EveryCommandIsReadWithItsObjectFrameAndDurationInFrameOrder()
    {
        var bytes = Evt(("CSD_", 30, 0), ("Msg_", 10, 4), ("Fd__", 10, 0));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x100 + 0x08), 3);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x100 + 0x14), 1);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x170 + 0x14), 5);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x1e0 + 0x14), 59);

        Assert.Equal(
            [new EvtCommand(1, "Msg_", 0, 10, 5, 4), new EvtCommand(2, "Fd__", 0, 10, 59, null), new EvtCommand(0, "CSD_", 3, 30, 1, null)],
            EvtTimeline.Commands(bytes));
    }

    [Fact]
    public void TheTimelineListsEveryCommandOfAnEvtSceneOnly()
    {
        var timeline = Build().Timeline;

        Assert.All(timeline, c => Assert.Equal("e99_001_001", c.Scene));
        Assert.Equal(["Fd__", "Msg_", "Msg_", "Msg_", "Msg_"], timeline.Select(c => c.Code));
        Assert.Equal([1, 2, 3, 4, 5], timeline.Select(c => c.Order));
        Assert.Equal([null, 1, 2, 3, 1], timeline.Select(c => c.Line));
        Assert.Equal(5, Build().Summary.TimelineCommands);
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { (byte)'E', (byte)'V', (byte)'X', 0 })]
    public void AnEvtThatIsNotOneHasNoTimeline(byte[] bytes)
    {
        Assert.Null(EvtTimeline.MessageLines(bytes));
        Assert.Null(EvtTimeline.Commands(bytes));
    }

    [Fact]
    public void ACommandPointingOutsideTheFileEndsTheTimeline()
    {
        var bytes = Evt(("Msg_", 10, 1));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x100 + 0x18), bytes.Length);

        Assert.Null(EvtTimeline.MessageLines(bytes));
    }

    [Fact]
    public void TheCommandReadsAnExtractedFolderAndWritesTheTableUnderOut()
    {
        var repo = Path.Combine(temp, "repo");
        var extracted = Path.Combine(repo, "extracted", "game");
        Directory.CreateDirectory(Path.Combine(repo, ".git"));
        File.WriteAllText(Path.Combine(repo, "Metaphor.slnx"), "");
        foreach (var (path, bytes) in Game())
        {
            var file = Path.Combine(extracted, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, bytes);
        }
        var output = new StringWriter();
        var error = new StringWriter();

        var code = ScriptTableCommand.Run(
            ["--extracted", "extracted/game", "--scenes", "e99_*"], _ => null, repo, output, error);

        Assert.Equal((0, ""), (code, error.ToString()));
        var folder = Path.Combine(repo, "out", "script-table");
        var lines = File.ReadAllLines(Path.Combine(folder, "script-table.jsonl"));
        Assert.Equal(5, lines.Length);
        using (var first = JsonDocument.Parse(lines[0]))
        {
            Assert.Equal("MES_e99_001_001_001", first.RootElement.GetProperty("label").GetString());
            Assert.Equal(50, first.RootElement.GetProperty("startFrame").GetInt32());
        }
        using (var last = JsonDocument.Parse(lines[4]))
        {
            Assert.Equal(JsonValueKind.Null, last.RootElement.GetProperty("startFrame").ValueKind);
        }
        var csv = File.ReadAllLines(Path.Combine(folder, "script-table.csv"));
        Assert.Equal("scene,source,order,label,speakerId,speakerName,text,startFrame,voice", csv[0]);
        Assert.Equal("e99_001_001,evt,2,MES_e99_001_001_002,M0001_001,Guard,Who sent <CHAR_NAME 42> for <ITEM 7>?,120,", csv[2]);
        Assert.Equal(6, csv.Length);
        var timeline = File.ReadAllLines(Path.Combine(folder, "evt-timeline.jsonl"));
        Assert.Equal(5, timeline.Length);
        Assert.Equal(
            """{"scene":"e99_001_001","order":1,"index":1,"code":"Fd__","object":0,"startFrame":0,"duration":0,"line":null}""",
            timeline[0]);
        Assert.Contains("lines: 5", File.ReadAllText(Path.Combine(folder, "summary.txt")), StringComparison.Ordinal);
        Assert.Contains("lines: 5", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ACsvFieldWithACommaOrQuoteIsQuoted()
    {
        Assert.Equal("\"a, \"\"b\"\"\"", ScriptTableWriter.CsvField("a, \"b\""));
        Assert.Equal("plain", ScriptTableWriter.CsvField("plain"));
        Assert.Equal("", ScriptTableWriter.CsvField(null));
    }

    [Theory]
    [InlineData("--lang")]
    [InlineData("--extracted a --game b")]
    [InlineData("--what x")]
    [InlineData("--lang ../EN")]
    [InlineData("--scenes a --scenes b")]
    public void AUsageErrorExitsTwo(string args)
    {
        var error = new StringWriter();

        Assert.Equal(2, ScriptTableCommand.Run(args.Split(' '), _ => null, temp, TextWriter.Null, error));
        Assert.NotEqual("", error.ToString());
    }
}

/// <summary>Game files held in memory, by archive path.</summary>
internal sealed class MemoryGameFiles(IReadOnlyDictionary<string, byte[]> files) : IGameFiles
{
    public IReadOnlyCollection<string> Paths => [.. files.Keys];

    public IReadOnlyDictionary<string, byte[]> Read(IReadOnlyCollection<string> paths) =>
        paths.Where(files.ContainsKey).ToDictionary(p => p, p => files[p]);
}
