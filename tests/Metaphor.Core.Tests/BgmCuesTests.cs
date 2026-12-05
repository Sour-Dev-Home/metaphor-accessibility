using Metaphor.BgmCues;

namespace Metaphor.Core.Tests;

/// <summary>The BGM cue table (#1619 item 4): a made-up ACB in the layout vgmstream reads
/// (docs/raw-sources/cri-acb-cue-tables-2026-12-05.md). No game data.</summary>
[Trait("Category", "Unit")]
public sealed class BgmCuesTests : IDisposable
{
    private const uint Endless = 0xFFFFFFFF;
    private readonly string temp = Path.Combine(Path.GetTempPath(), "bgm-cues-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(temp))
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static byte[] Bytes(params int[] values) => [.. values.Select(v => (byte)v)];

    private static byte[] Table(UtfColumn[] columns, params object[][] rows) => UtfTableBuilder.Table(columns, rows);

    /// <summary>Cue 1012 plays a sequence (track, note-on, synth, waveform 0 with loop points and a tempo); cue 2000 a
    /// waveform directly; cue 3000 a synth that names itself.</summary>
    private static byte[] Acb() => UtfTableBuilder.Header(
        ("CueTable", Table(
            [new("CueId", 4, true), new("ReferenceType", 0, true), new("ReferenceIndex", 2, true), new("Length", 4, true)],
            [1012u, 3, 0, Endless], [2000u, 1, 1, 60000u], [3000u, 2, 1, 5u])),
        ("CueNameTable", Table([new("CueName", 10, true), new("CueIndex", 2, true)], ["12_demo", 0], ["credits", 1])),
        ("SequenceTable", Table([new("TrackIndex", 11, true), new("CommandIndex", 2, true)], [Bytes(0, 0), 0])),
        ("TrackTable", Table([new("EventIndex", 2, true)], [0])),
        // noteOn (2000 = 0x07D0), 4 bytes: Synth 0; then an empty code-0 record.
        ("TrackEventTable", Table([new("Command", 11, true)], [Bytes(0x07, 0xD0, 4, 0, 2, 0, 0, 0, 0, 0)])),
        // code 79 with one byte, then code 113, 4 bytes: 00 01 and beat-sync row 0.
        ("SeqCommandTable", Table([new("Command", 11, true)], [Bytes(0, 79, 1, 9, 0, 113, 4, 0, 1, 0, 0)])),
        ("SynthTable", Table([new("ReferenceItems", 11, true)], [Bytes(0, 1, 0, 0)], [Bytes(0, 2, 0, 1)])),
        ("WaveformTable", Table(
            [new("StreamAwbId", 2, true), new("MemoryAwbId", 2, false, 0xFFFF), new("Streaming", 0, false, 1),
                new("NumChannels", 0, false, 2), new("SamplingRate", 2, true), new("NumSamples", 4, true),
                new("LoopFlag", 0, true), new("ExtensionData", 2, true)],
            [50, 48000, 480000u, 2, 0], [51, 48000, 96000u, 1, 0xFFFF])),
        ("WaveformExtensionDataTable", Table([new("LoopStart", 4, true), new("LoopEnd", 4, true)], [48000u, 480000u])),
        ("BeatSyncInfoTable", Table(
            [new("Bpm", 8, true), new("NumBeats", 5, true), new("BeatDenominator", 5, false, 4), new("StartSample", 4, false, 0u),
                new("EndSample", 4, true)],
            [118f, 4, 480000u])));

    [Fact]
    public void ASequenceCueReachesItsWaveformLoopPointsAndTempo()
    {
        var cue = AcbCueReader.Read(Acb())![0];

        Assert.Equal((1012L, "12_demo", (long?)null, 3), (cue.CueId, cue.Name, cue.LengthMs, cue.ReferenceType));
        Assert.Equal(new BgmWave(0, 50, null, 1, 2, 48000, 480000, 2, 48000, 480000), Assert.Single(cue.Waves));
        Assert.Equal(new BeatSync(118f, 4, 4, 0, 480000), cue.Beat);
    }

    [Fact]
    public void AWaveformCueReadsDirectlyWithItsLengthAndNoTempo()
    {
        var cue = AcbCueReader.Read(Acb())![1];

        Assert.Equal((2000L, "credits", (long?)60000, (BeatSync?)null), (cue.CueId, cue.Name, cue.LengthMs, cue.Beat));
        Assert.Equal(new BgmWave(1, 51, null, 1, 2, 48000, 96000, 1, null, null), Assert.Single(cue.Waves));
    }

    [Fact]
    public void ASynthThatNamesItselfEndsWithNoWavesAndAnUnnamedCueHasNoName()
    {
        var cue = AcbCueReader.Read(Acb())![2];

        Assert.Equal((3000L, (string?)null), (cue.CueId, cue.Name));
        Assert.Empty(cue.Waves);
    }

    [Fact]
    public void BytesThatArentAnAcbWithACueTableAreNull()
    {
        Assert.Null(AcbCueReader.Read(Bytes(1, 2, 3)));
        Assert.Null(AcbCueReader.Read(UtfTableBuilder.Header(("WaveformTable", Table([new("NumSamples", 4, true)], [1u])))));
    }

    [Fact]
    public void ACommandRecordRunningPastTheEndStopsTheList()
    {
        var commands = AcbCueReader.Commands(Bytes(0, 79, 1, 9, 0, 113, 4, 0, 1)).ToList();

        Assert.Equal(79, Assert.Single(commands).Code);
    }

    [Fact]
    public void TheCsvGivesTheFirstWaveformInSecondsAndLeavesTheSoundtrackColumnEmpty()
    {
        var csv = BgmCueWriter.Csv(AcbCueReader.Read(Acb())!).Split('\n');

        Assert.Equal(BgmCueWriter.CsvHeader, csv[0]);
        Assert.Equal("1012,12_demo,,1,50,48000,10.000,1.000,10.000,19.000,118,4,", csv[1]);
        Assert.Equal("2000,credits,60000,1,51,48000,2.000,,,,,,", csv[2]);
        Assert.Equal("3000,,5,0,,,,,,,,,", csv[3]);
    }

    [Fact]
    public void TheCommandReadsAnAcbFileAndWritesUnderOut()
    {
        var repo = Path.Combine(temp, "repo");
        Directory.CreateDirectory(Path.Combine(repo, ".git"));
        File.WriteAllText(Path.Combine(repo, "Metaphor.slnx"), "");
        Directory.CreateDirectory(Path.Combine(repo, "extracted"));
        File.WriteAllBytes(Path.Combine(repo, "extracted", "bgm.acb"), Acb());
        var output = new StringWriter();
        var error = new StringWriter();

        var code = BgmCuesCommand.Run(["--acb", "extracted/bgm.acb"], _ => null, repo, output, error);

        Assert.Equal((0, ""), (code, error.ToString()));
        var folder = Path.Combine(repo, "out", "bgm-cues");
        Assert.Equal(4, File.ReadAllLines(Path.Combine(folder, "bgm-cues.csv")).Length);
        Assert.Equal(3, File.ReadAllLines(Path.Combine(folder, "bgm-cues.jsonl")).Length);
        Assert.Contains("with a tempo: 1", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ASheetThatIsntOneExitsOne()
    {
        var repo = Path.Combine(temp, "repo");
        Directory.CreateDirectory(Path.Combine(repo, ".git"));
        File.WriteAllText(Path.Combine(repo, "Metaphor.slnx"), "");
        File.WriteAllBytes(Path.Combine(repo, "bad.acb"), Bytes(1, 2, 3));

        Assert.Equal(1, BgmCuesCommand.Run(["--acb", "bad.acb"], _ => null, repo, TextWriter.Null, TextWriter.Null));
        Assert.False(Directory.Exists(Path.Combine(repo, "out")));
    }

    [Theory]
    [InlineData("--acb")]
    [InlineData("--acb a --game b")]
    [InlineData("--what x")]
    [InlineData("--acb a --acb b")]
    public void AUsageErrorExitsTwo(string args)
    {
        var error = new StringWriter();

        Assert.Equal(2, BgmCuesCommand.Run(args.Split(' '), _ => null, temp, TextWriter.Null, error));
        Assert.NotEqual("", error.ToString());
    }
}
