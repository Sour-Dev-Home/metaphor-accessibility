using System.Text;
using Metaphor.BgmCues;
using Metaphor.Core.Music;

namespace Metaphor.Core.Tests;

/// <summary>The soundtrack command (#1615): a soundtrack analysis' tempo and keys put on the matched BGM cues. Made-up
/// tracks, cues and numbers only, but for the check of the shipped table against its map.</summary>
[Trait("Category", "Unit")]
public sealed class BgmSoundtrackTests
{
    // A, minor; a strong E minor from 10 s, a weak C major from 20 s, a strong E minor again from 30 s.
    private static readonly SoundtrackTrack Track = new(
        1, 60, 117.5, [117.5, 117.5, 152.0], 9, true,
        [new(0, 10, 9, true, 0.2), new(10, 20, 4, true, 0.1), new(20, 30, 0, false, 0.01), new(30, 60, 4, true, 0.3)]);

    [Theory]
    [InlineData(120, true)] // within 117.5's step
    [InlineData(58, true)] // twice it is
    [InlineData(153, true)] // a window's 152.0
    [InlineData(112, false)] // the next step down
    [InlineData(100, false)] // two thirds of 152 doesn't count
    public void ATempoFitsAFigureWithinLibrosasStepOrAnOctaveOfIt(double bpm, bool fits) =>
        Assert.Equal(fits, SoundtrackKeys.TempoFits(bpm, [117.5, 152.0]));

    [Fact]
    public void WholeBarTemposAreTheIntegersThatCutTheLoopOnABarLine() =>
        // 48 s: 60 BPM is 12 bars of 4, 65 is 13, and so on every 5 BPM.
        Assert.Equal(Enumerable.Range(0, 29).Select(i => 60 + (i * 5)), SoundtrackKeys.WholeBarTempos(48, 4));

    [Fact]
    public void ALoopsTempoIsTheOneWholeBarTempoTheTrackAgreesWith()
    {
        // 90.967 s is whole bars of 4 at 95, 124 and 153; the track's figures (117.5, 152.0) fit 153 only.
        Assert.Equal(153, SoundtrackKeys.LoopTempo(Track, 90.967));
        // 48 s fits every fifth BPM, so 115 and 120 both sit at 117.5: no tempo.
        Assert.Null(SoundtrackKeys.LoopTempo(Track, 48));
    }

    [Fact]
    public void TheTracksOwnTempoFigurePicksBetweenAWholeBarTempoAndItsDouble()
    {
        // 76.8 s is whole bars at 75, 100, 125, 150, 175 and 200; a 99.4 track with a 198.8 window fits 100 and 200.
        var track = Track with { Bpm = 99.4, WindowBpms = [99.4, 198.8] };

        Assert.Equal(100, SoundtrackKeys.LoopTempo(track, 76.8));
    }

    [Fact]
    public void KeysTakeStrongSegmentsAndTheTracksKeyForWeakOnesWithinTheFirstPass()
    {
        var keys = SoundtrackKeys.Keys(Track, 25);

        // 0 s A minor, 10 s E minor, 20 s weak C major becomes A minor; the segment from 30 s is past the loop's end.
        Assert.Equal([new MusicKey(0, 9, true), new MusicKey(10, 4, true), new MusicKey(20, 9, true)], keys);
    }

    [Fact]
    public void RunsOfOneKeyMergeAndTheFirstKeyStartsAtZero()
    {
        var track = Track with { Segments = [new(1, 10, 9, true, 0.01), new(10, 20, 9, true, 0.2), new(20, 30, 2, false, 0.2)] };

        Assert.Equal([new MusicKey(0, 9, true), new MusicKey(20, 2, false)], SoundtrackKeys.Keys(track, 100));
    }

    [Fact]
    public void ATrackThatRepeatsTheLoopRepeatsItsTonics()
    {
        // Loop 10 to 30 s: the track plays to 30, then again from 10. Its tonics 0-10 C, 10-20 D, 20-30 E, then 30-40 D,
        // 40-50 E: what played a loop earlier.
        var track = Track with
        {
            DurationS = 56,
            Segments = [new(0, 10, 0, false, 1), new(10, 20, 2, false, 1), new(20, 30, 4, false, 1), new(30, 40, 2, false, 1), new(40, 56, 4, false, 1)],
        };

        Assert.Equal(1.0, SoundtrackKeys.LoopRepeat(track, 10, 30));
        // The only other length, a 30-s loop from 0, never repeats: D against C, then E against D.
        Assert.Equal(1.0, SoundtrackKeys.LoopRepeatRank(track, 10, 30));
        Assert.Null(SoundtrackKeys.LoopRepeat(track, 10, 50)); // under 10 s after the loop's end
    }

    [Fact]
    public void ApplyKeysTheMatchedRowsLoosensSyncWhenTheTrackAgreesAndAddsARowForAMatchedCueWithNoTempo()
    {
        TempoRow[] table =
        [
            new(1, 58, 4, 0, 8.4, 82.8, 17.980, false, null, "acb"), // 0.02 bar off, track agrees (116 in 117.5's step)
            new(2, 112, 4, 0, 24, 75, 23.800, false, null, "acb"), // matched, but no agreement and far from whole bars
            new(3, 120, 8, 0, 16, 64, 12.000, true, [new(0, 1, false)], "acb"), // unmatched: its keys go
            new(4, 99, 4, 0, 0, 10, 4.000, true, [new(0, 5, false)], "soundtrack"), // an old soundtrack row: made again
        ];
        SoundtrackMatch[] matches = [new(1, 1, "likely"), new(2, 1, "likely"), new(4, 1, "likely"), new(5, 9, "likely")];
        var loops = new Dictionary<int, (double, double)> { [4] = (0, 90.967), [5] = (0, 90.967) };

        var rows = SoundtrackKeys.Apply(table, matches, new Dictionary<int, SoundtrackTrack> { [1] = Track }, loops);

        Assert.Equal([1, 2, 3, 4], rows.Select(r => r.Cue));
        Assert.True(rows[0].Sync);
        Assert.Equal(9, rows[0].Keys![0].Tonic);
        Assert.False(rows[1].Sync);
        Assert.NotNull(rows[1].Keys);
        Assert.Null(rows[2].Keys);
        Assert.True(rows[2].Sync);
        var made = rows[3];
        Assert.Equal(new TempoRow(4, 153, 4, 0, 0, 90.967, 57.991, true, made.Keys, "soundtrack"), made);
        Assert.Equal(4, made.Keys!.Count);
        // Track 9 isn't in the analysis: no row for cue 5.
    }

    [Fact]
    public void AnAppliedTableReadsBackAsTheModReadsItAndAgainGivesTheSameText()
    {
        TempoRow[] table = [new(7, 58, 4, 0, 8.4, 82.8, 17.98, false, null, "acb")];
        var rows = SoundtrackKeys.Apply(table, [new(7, 1, "likely")], new Dictionary<int, SoundtrackTrack> { [1] = Track },
            new Dictionary<int, (double, double)>());
        var text = SoundtrackKeys.Write([("checkedOn", "\"x\"")], rows);

        var shipped = MusicTracks.Parse(new MemoryStream(Encoding.UTF8.GetBytes(text)));
        Assert.Equal([new MusicKey(0, 9, true), new MusicKey(10, 4, true), new MusicKey(20, 9, true), new MusicKey(30, 4, true)],
            shipped[7].Keys);
        Assert.True(shipped[7].Sync);

        var (header, again) = SoundtrackKeys.ParseTable(new MemoryStream(Encoding.UTF8.GetBytes(text)));
        Assert.Equal(text, SoundtrackKeys.Write(header, SoundtrackKeys.Apply(again, [new(7, 1, "likely")],
            new Dictionary<int, SoundtrackTrack> { [1] = Track }, new Dictionary<int, (double, double)>())));
    }

    [Fact]
    public void TheAnalysisExportAndTheMapParse()
    {
        const string analysis = """
            {"meta":{},"tracks":[
              {"track":3,"duration_s":171,"bpm":143.6,"tempo_windows_10s":[{"start_s":0,"bpm":136.0}],"key":"G","mode":"major",
               "key_segments":[{"start_s":0,"end_s":10,"key":"A","mode":"minor","margin_min":0.079},{"start_s":10,"end_s":20,"key":"H"}]},
              {"track":4,"bpm":100,"key":"C"}
            ]}
            """;
        var tracks = SoundtrackKeys.ParseAnalysis(new MemoryStream(Encoding.UTF8.GetBytes(analysis)));

        var only = Assert.Single(tracks).Value;
        Assert.Equal((3, 171.0, 143.6, 7, false), (only.Track, only.DurationS, only.Bpm, only.Tonic, only.Minor));
        Assert.Equal([136.0], only.WindowBpms);
        Assert.Equal(new KeySegment(0, 10, 9, true, 0.079), Assert.Single(only.Segments));

        var matches = SoundtrackKeys.ParseMatches(new MemoryStream(Encoding.UTF8.GetBytes(
            """{"matches":[{"cue":1012,"track":13,"match":"likely"},{"cue":1}]}""")));
        Assert.Equal([new SoundtrackMatch(1012, 13, "likely")], matches);
    }

    [Fact]
    public void LoopsComeFromTheCueTablesCsv()
    {
        var loops = SoundtrackCommand.Loops([
            "cue_id,cue_name,length_ms,loop_start_s,loop_end_s",
            "1012,a,,0.000,90.967",
            "1000,b,69920,,",
        ]);

        Assert.Equal((0.0, 90.967), Assert.Single(loops).Value);
    }

    // The shipped table's format, which the generator's --check can't run in CI (its inputs stay local): every keyed row
    // is a matched cue, its keys start at 0 and stay inside the first pass, and a soundtrack row is a whole-bar loop.
    [Fact]
    public void TheShippedTableKeysOnlyMatchedCuesInsideTheirFirstPass()
    {
        var music = Path.Combine(RepositoryRoot(), "data", "music");
        IReadOnlyList<SoundtrackMatch> matches;
        using (var map = File.OpenRead(Path.Combine(music, "bgm-soundtrack-map.json")))
        {
            matches = SoundtrackKeys.ParseMatches(map);
        }
        var text = File.ReadAllText(Path.Combine(music, "bgm-tempo.json")).ReplaceLineEndings("\n");
        var (header, rows) = SoundtrackKeys.ParseTable(new MemoryStream(Encoding.UTF8.GetBytes(text)));

        // As the command writes it: a hand edit to a value or the layout shows here.
        Assert.Equal(text, SoundtrackKeys.Write(header, rows));
        Assert.All(rows.Where(r => r.Keys is null), row =>
            Assert.Equal(Math.Abs(row.LoopBars - Math.Round(row.LoopBars)) <= SoundtrackKeys.WholeBars, row.Sync));

        Assert.All(matches, m => Assert.Equal("likely", m.Match));
        Assert.Equal(matches.Select(m => m.Cue).Order(), rows.Where(r => r.Keys is not null).Select(r => r.Cue));
        Assert.All(rows.Where(r => r.Keys is not null), row =>
        {
            Assert.Equal(0, row.Keys![0].AtS);
            Assert.All(row.Keys, k => Assert.InRange(k.AtS, 0, row.LoopEndS));
            Assert.Equal(row.Keys.OrderBy(k => k.AtS), row.Keys);
        });
        Assert.All(rows.Where(r => r.TempoFrom == "soundtrack"), row =>
        {
            Assert.True(row.Sync);
            Assert.Equal(row.LoopStartS, row.BeatStartS);
            Assert.InRange(Math.Abs(row.LoopBars - Math.Round(row.LoopBars)), 0, SoundtrackKeys.WholeBars);
        });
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
