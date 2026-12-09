using Metaphor.Core.Messages;
using Metaphor.Core.Recording;
using Metaphor.Replay;

namespace Metaphor.Settings.Tests;

/// <summary>The cutter (#1872, ADR 0035): a raw recording cut to a committable fixture keeps numbers, ids and
/// positions, and no game text survives it. The fixtures in <c>tests/fixtures/recordings</c> are cuts; the first,
/// <c>gate-scene.jsonl</c>, is cut from <see cref="ReplayTests"/>' synthetic gate scene, not from the game.</summary>
[Trait("Category", "Unit")]
public sealed class RecordingCutterTests
{
    // Words that stand for game text: none may be in a cut fixture.
    private static readonly string[] GameText =
        ["Avelyn", "gate", "Gallica", "Grand Trad", "cathedral", "Mind the step", "Ada"];

    [Fact]
    public void NoGameTextSurvivesCutting()
    {
        RecordEntry[] raw =
        [
            new(0, RecordKind.Header, "mod", null, "\"0123456789abcdef\""),
            new(0, RecordKind.Header, "reads", null, "[\"UnitArchetypes\",\"Avelyn\"]"),
            new(0, RecordKind.Settings, "Load", null, "\"{\\\"note\\\":\\\"Avelyn\\\"}\""),
            new(1, RecordKind.File, RecordedEvents.Compiled, "[\"event/e100.msg\"]",
                RecordJson.Of(new MessageFileCompiled("event/e100.msg", 7, "@MES_a\n{\nThe gate is open, Gallica.\n}"))),
            new(2, RecordKind.Event, RecordedEvents.Requested, null, RecordJson.Of(new LineRequested(0, "MES_npc_000"))),
            new(3, RecordKind.Read, "MessageLogRows.RowAt", "[160,2]", "{\"Speaker\":\"Avelyn\",\"Text\":\"Mind the step\"}"),
            new(4, RecordKind.Read, "Field.Read", null, "{\"Place\":\"Grand Trad\",\"X\":1.5,\"Units\":[{\"Name\":\"cathedral\",\"Id\":12}]}"),
            new(5, RecordKind.Read, "CalendarEventLabels", "[4,12]", "[\"Gallica\",\"BTL_EVT_01\"]"),
            new(6, RecordKind.Read, "Names.Map", null, "{\"Avelyn\":3,\"Gallica\":4}"),
            new(7, RecordKind.Spoken, RecordedAnnouncer.Queued, null, "\"The gate is open, Gallica.\""),
        ];

        var cut = RecordingCutter.Cut(raw);

        Assert.All(GameText, text => Assert.DoesNotContain(text, cut, StringComparison.OrdinalIgnoreCase));
        Assert.Contains("UnitArchetypes", cut, StringComparison.Ordinal);
    }

    // A typed name can look like an id ("Will_1"), and a short byte array is base64; neither survives.
    [Fact]
    public void IdShapedTextUnderATextKeyAndBase64AreDropped()
    {
        RecordEntry[] raw =
        [
            new(1, RecordKind.Read, "MessageLogRows.RowAt", "[160,2]",
                "{\"Speaker\":\"Will_1\",\"Text\":\"MES_a\",\"Label\":\"MES_b\",\"Names\":[\"Leo_2\",{\"Id\":\"X_1\"}],\"Tail\":\"MES_c\"}"),
            new(2, RecordKind.Read, "Archetype", null, RecordJson.Of(new byte[] { 0x4c, 0x65, 0x6f, 0x32, 0x00, 0x01 })),
            new(3, RecordKind.Header, "mod", "[\"Will_1 typed\"]", "\"0123456789abcdef\""),
            new(4, RecordKind.Spoken, RecordedAnnouncer.Queued, "[\"Will_1 said\"]", "\"Hello.\""),
            new(5, RecordKind.Settings, "Load", "[\"Will_1 set\"]", "\"{}\""),
        ];

        var cut = RecordingCutter.Cut(raw);

        Assert.DoesNotContain("Will_1", cut, StringComparison.Ordinal);
        Assert.DoesNotContain("Leo_2", cut, StringComparison.Ordinal);
        Assert.DoesNotContain("X_1", cut, StringComparison.Ordinal);
        Assert.DoesNotContain("MES_a", cut, StringComparison.Ordinal);
        Assert.DoesNotContain(RecordJson.Of(new byte[] { 0x4c, 0x65, 0x6f, 0x32, 0x00, 0x01 })!.Trim('"'), cut, StringComparison.Ordinal);
        Assert.Contains("\"Label\":\"MES_b\"", cut, StringComparison.Ordinal);
        Assert.Contains("\"MES_c\"", cut, StringComparison.Ordinal);
    }

    // A map keyed by a typed name, under a text key: the key is dropped, id-shaped or not, and the keys after it are
    // judged as before.
    [Fact]
    public void AnObjectKeyUnderATextKeyIsDropped()
    {
        RecordEntry[] raw =
        [
            new(1, RecordKind.Read, "Names.Map", null, "{\"Names\":{\"Will_1\":3,\"Hp\":4},\"MES_d\":{\"Hp\":5}}"),
        ];

        var cut = RecordingCutter.Cut(raw);

        Assert.DoesNotContain("Will_1", cut, StringComparison.Ordinal);
        Assert.DoesNotContain("\"Hp\":4", cut, StringComparison.Ordinal);
        Assert.Contains("\"MES_d\":{\"Hp\":5}", cut, StringComparison.Ordinal);
    }

    // A map keyed by typed names under a key that is not a text key: a key that is not a label, hash or path is dropped.
    [Fact]
    public void ANameKeyUnderAnOrdinaryKeyIsDropped()
    {
        RecordEntry[] raw =
        [
            new(1, RecordKind.Read, "Units.Map", null,
                "{\"Units\":{\"Will_1\":3,\"Cafe2024\":4,\"MES_d\":5,\"0x1f\":6,\"event/e1.msg\":7}}"),
        ];

        var cut = RecordingCutter.Cut(raw);

        Assert.DoesNotContain("Will_1", cut, StringComparison.Ordinal);
        Assert.DoesNotContain("Cafe2024", cut, StringComparison.Ordinal);
        Assert.Contains("\"MES_d\":5", cut, StringComparison.Ordinal);
        Assert.Contains("\"0x1f\":6", cut, StringComparison.Ordinal);
        Assert.Contains("\"event/e1.msg\":7", cut, StringComparison.Ordinal);
    }

    [Fact]
    public void NoGameTextSurvivesCuttingARecordingOfTheComposedMod()
    {
        var recording = ReplayTests.Record(composed =>
        {
            composed.Events.Requested(new LineRequested(0, "MES_a"));
            composed.Events.Requested(new LineRequested(0, "MES_b"));
        });
        Assert.Contains(recording, entry => entry.Value?.Contains("Mind the step", StringComparison.Ordinal) == true);

        var cut = RecordingCutter.Cut(recording);

        Assert.All(GameText, text => Assert.DoesNotContain(text, cut, StringComparison.OrdinalIgnoreCase));
        Assert.Contains("MES_b", cut, StringComparison.Ordinal);
    }

    [Fact]
    public void NumbersIdsAndPositionsAreKept()
    {
        RecordEntry[] raw =
        [
            new(2, RecordKind.Event, RecordedEvents.Requested, null, RecordJson.Of(new LineRequested(0, "MES_npc_000"))),
            new(4, RecordKind.Read, "Field.ReadPose", null, "{\"X\":1.5,\"Y\":-2,\"Angle\":90}"),
            new(5, RecordKind.Read, "Shown", null, RecordJson.Of(new LineShown(0, "9F3A7C219F3A7C21"))),
            new(6, RecordKind.Input, "Pad", "[0,4096,true]", null),
            new(7, RecordKind.Spoken, RecordedAnnouncer.Queued, null, "\"The gate is open.\""),
        ];

        var entries = RecordingCutter.Read(new StringReader(RecordingCutter.Cut(raw)));

        Assert.Contains("MES_npc_000", entries[0].Value, StringComparison.Ordinal);
        Assert.Equal("{\"X\":1.5,\"Y\":-2,\"Angle\":90}", entries[1].Value);
        Assert.Contains("9F3A7C219F3A7C21", entries[2].Value, StringComparison.Ordinal);
        Assert.Equal("[0,4096,true]", entries[3].Args);
        Assert.Equal("{\"words\":4}", entries[4].Value);
    }

    // A committed fixture is a cut: cutting it again changes nothing, so a raw recording renamed into the folder fails.
    [Fact]
    public void EveryCommittedFixtureIsAlreadyCut()
    {
        var fixtures = Directory.GetFiles(Path.Combine(RepositoryRoot(), "tests", "fixtures", "recordings"), "*.jsonl");
        Assert.NotEmpty(fixtures);
        foreach (var fixture in fixtures)
        {
            var text = File.ReadAllText(fixture).ReplaceLineEndings("\n");
            Assert.Equal(text, RecordingCutter.Cut(RecordingCutter.Read(new StringReader(text))));
        }
    }

    [Theory]
    [InlineData("MES_npc_NEWS_000", true)]
    [InlineData("event/e100.msg", true)]
    [InlineData("0x1a2b3c", true)]
    [InlineData("9F3A7C219F3A7C21", true)]
    [InlineData("d41d8cd98f00b204e9800998ecf8427e", true)]
    [InlineData("da39a3ee5e6b4b0d3255bfef95601890afd80709", true)]
    [InlineData("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", true)]
    [InlineData("9F3A7C21", false)]
    [InlineData("Cafe2024", false)]
    [InlineData("Cafe20240", false)]
    [InlineData("Ace1", false)]
    [InlineData("Bead2Face", false)]
    [InlineData("Avelyn", false)]
    [InlineData("Leo2", false)]
    [InlineData("TGVvMgAB", false)]
    [InlineData("GALLICA", false)]
    [InlineData("The gate", false)]
    [InlineData("gate.", false)]
    public void AnIdIsKeptAndAWordIsNot(string text, bool kept) => Assert.Equal(kept, RecordingCutter.IsId(text));

    // Text is letters, spaces and punctuation: none of it passes as an id, whatever its case, "faded" and "DECADE"
    // (hex letters only) included.
    [Fact]
    public void NoWordsOfLettersPassAsIds()
    {
        var random = new Random(1872);
        const string Letters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
        for (var i = 0; i < 5000; i++)
        {
            var word = new string([.. Enumerable.Range(0, random.Next(1, 12)).Select(_ => Letters[random.Next(Letters.Length)])]);
            var text = random.Next(3) switch { 0 => word, 1 => word + " " + word, _ => word + "." };
            Assert.False(RecordingCutter.IsId(text), text);
        }
        Assert.False(RecordingCutter.IsId("faded"));
        Assert.False(RecordingCutter.IsId("DECADE"));
    }

    [Fact]
    public void TheBenchmarkMeasuresAFrameAndTheBuffer()
    {
        var cost = RecordingBenchmark.Run(new RecordingLoad(), seconds: 3);

        Assert.True(cost.MicrosecondsPerFrame > 0);
        Assert.True(cost.WindowEntries > 0);
        Assert.True(cost.SavedBytes > 0);
        Assert.StartsWith("recording cost: ", cost.ToString(), StringComparison.Ordinal);
    }

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
            {
                return folder.FullName;
            }
        }
        throw new DirectoryNotFoundException("no Metaphor.slnx above the test folder");
    }
}
