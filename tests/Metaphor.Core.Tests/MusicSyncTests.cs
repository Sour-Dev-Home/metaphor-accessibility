using System.Text;
using Metaphor.Core.Logging;
using Metaphor.Core.Music;

namespace Metaphor.Core.Tests;

/// <summary>Music-synced cues (#1615): the beat grid of the playing BGM cue, from the shipped tempo table, and the
/// transposition to its key.</summary>
[Trait("Category", "Unit")]
public sealed class MusicSyncTests
{
    // 120 BPM, a beat every 500 ms, no loop.
    private static readonly MusicTrack Even = new(7, 120, 4, 0, null, null, true, []);

    // 60 BPM, a beat every second, looping from 4.5 s back to 2.5 s.
    private static readonly MusicTrack Looping = new(8, 60, 4, 0, 2.5, 4.5, true, []);

    private BgmState? playing;
    private bool on = true;
    private int reads;

    private MusicSync Make(params MusicTrack[] tracks) =>
        new(tracks.ToDictionary(t => t.Cue), () =>
        {
            reads++;
            return playing;
        }, () => on);

    private void Start(MusicSync sync, int cue, long at, uint playback = 1)
    {
        playing = new BgmState(cue, playback, cue);
        sync.Observe(at);
    }

    [Fact]
    public void TheShippedTableHoldsTheNineteenAcbRowsAndFourFromTheSoundtrack()
    {
        var tracks = MusicTracks.Shipped;

        Assert.Equal(23, tracks.Count);
        Assert.Equal(16, tracks.Values.Count(t => t.Sync));
        var wastes = tracks[4017];
        Assert.Equal(120, wastes.Bpm);
        Assert.Equal(8, wastes.BeatsPerBar);
        Assert.Equal(16.0, wastes.LoopStartS);
        Assert.Equal(64.0, wastes.LoopEndS);
        Assert.True(wastes.Sync);
        Assert.False(tracks[1038].Sync);
        // Keys only where a soundtrack track is matched (docs/findings/bgm-cue-soundtrack-keys.md).
        Assert.Equal([1012, 1045, 1057, 1087, 1095, 1100], tracks.Values.Where(t => t.Keys.Count > 0).Select(t => t.Cue).Order());
    }

    // Grand Trad's town cue (#1615): no BeatSyncInfoTable row; 153 BPM from its soundtrack track and its whole-bar
    // loop, 0 to 90.967 s, keyed B minor with F sharp from 10 s.
    [Fact]
    public void GrandTradsCueSnapsToItsSoundtrackTempo()
    {
        var sync = new MusicSync(MusicTracks.Shipped, () => playing, () => on);
        Observe(sync, -1, -1000);
        Start(sync, 1012, 0);

        // A beat every 60 / 153 s: 784 and 1176 ms; 1000 is nearer the second.
        Assert.Equal(1176, sync.Snap(1000, 0));
        // At 90.704 s the next beat on the grid, 90.980 s, is past the loop's end: the loop start is the next beat.
        Assert.Equal(90967, sync.Snap(90900, 90700));
    }

    [Fact]
    public void GrandTradsCueMovesTheChimeIntoEachKeyItReaches()
    {
        var sync = new MusicSync(MusicTracks.Shipped, () => playing, () => on);
        Observe(sync, -1, -1000);
        Start(sync, 1012, 0);

        Assert.Equal(Math.Pow(2, -1 / 12.0), sync.PitchRatio(0, 5000), 9); // B minor: C down a semitone
        Assert.Equal(Math.Pow(2, -6 / 12.0), sync.PitchRatio(0, 15000), 9); // F sharp, mid-cue: down the tritone
        Assert.Equal(Math.Pow(2, -1 / 12.0), sync.PitchRatio(0, 25000), 9); // B minor again
        Assert.Equal(Math.Pow(2, -1 / 12.0), sync.PitchRatio(0, 96000), 9); // looped: 96 s is 5.033 s again
        // 105 s folds to 14.033 s, F sharp; unfolded it would still be B minor from 90 s.
        Assert.Equal(Math.Pow(2, -6 / 12.0), sync.PitchRatio(0, 105000), 9);
    }

    // A battle cue whose grid starts on its loop start, 43.423 s, a bar line of its whole-bar loop at 155 BPM.
    [Fact]
    public void ASoundtrackGridStartsOnTheLoopStart()
    {
        var sync = new MusicSync(MusicTracks.Shipped, () => playing, () => on);
        Observe(sync, -1, -1000);
        Start(sync, 1100, 0);

        Assert.Equal(43423, sync.Snap(43500, 43000));
        Assert.Equal(Math.Pow(2, 0 / 12.0), sync.PitchRatio(0, 1000), 9); // C minor
        Assert.Equal(Math.Pow(2, -5 / 12.0), sync.PitchRatio(0, 65000), 9); // G minor from 60 s
    }

    // The mine's cue: 58 BPM in bgm.acb, a loop 0.02 bar off whole, which its soundtrack track's tempo backs; A major.
    [Fact]
    public void TheMinesCueSyncsOnItsAcbTempoBackedByTheSoundtrack()
    {
        var sync = new MusicSync(MusicTracks.Shipped, () => playing, () => on);
        Observe(sync, -1, -1000);
        Start(sync, 1045, 0);

        // A beat every 60 / 58 s: 2069 ms is the second.
        Assert.Equal(2069, sync.Snap(2000, 0));
        Assert.Equal(Math.Pow(2, -3 / 12.0), sync.PitchRatio(0, 40000), 9); // A: C down a minor third
    }

    [Fact]
    public void ACueStartedWhileOnSnapsToTheNearestBeatNoEarlierThanAsked()
    {
        var sync = Make(Even);
        Observe(sync, -1, -1000);
        Start(sync, 7, 1000);

        Assert.Equal(3500, sync.Snap(3600, 1600));
        Assert.Equal(4000, sync.Snap(3800, 1600));
        // The nearest beat, 1000, is before the floor, so the first beat after it.
        Assert.Equal(2000, sync.Snap(1100, 1700));
    }

    [Fact]
    public void TheGridFollowsTheLoopBackToItsStart()
    {
        var sync = Make(Looping);
        Observe(sync, -1, -1000);
        Start(sync, 8, 0);

        // At 4.4 s the next beat in the track, 5 s, is past the loop's end at 4.5 s: the track jumps back to 2.5 s and
        // the next beat is its 3 s, 0.1 + 0.5 s later.
        Assert.Equal(5000, sync.Snap(4900, 4400));
        // Two loops on: 6.5 s wraps to 2.5 s again, so 7.2 s is track time 3.2 s, nearest beat 3 s at 7 s.
        Assert.Equal(7000, sync.Snap(7200, 6000));
    }

    [Fact]
    public void WithNoKnownGridTheTimeIsLeftAlone()
    {
        var unsynced = Even with { Cue = 9, Sync = false };
        var sync = Make(Even, unsynced);
        Observe(sync, -1, -1000);

        Assert.Equal(3333, sync.Snap(3333, 0)); // no BGM
        Start(sync, 9, 100);
        Assert.Equal(3333, sync.Snap(3333, 0)); // a loop that isn't whole bars
        Start(sync, 1234, 200);
        Assert.Equal(3333, sync.Snap(3333, 0)); // no tempo row
    }

    [Fact]
    public void ACuePlayingBeforeTheFirstLookHasNoKnownStart()
    {
        var sync = Make(Even);
        Start(sync, 7, 1000);

        Assert.Equal(3333, sync.Snap(3333, 0));
    }

    [Fact]
    public void ANewCueOrANewPlaybackRestartsTheGridAndAFailedReadKeepsIt()
    {
        var sync = Make(Even, Even with { Cue = 10 });
        Observe(sync, -1, -1000);
        Start(sync, 7, 1000);
        Start(sync, 10, 1234);
        Assert.Equal(3234, sync.Snap(3300, 0));

        Start(sync, 10, 1300, playback: 2);
        Assert.Equal(3300, sync.Snap(3300, 0));

        playing = null;
        sync.Observe(1400);
        Assert.Equal(3300, sync.Snap(3300, 0));
    }

    [Fact]
    public void OffItNeverReadsTheGameAndForgetsTheStart()
    {
        var sync = Make(Even);
        Observe(sync, -1, -1000);
        Start(sync, 7, 1000);
        on = false;
        reads = 0;

        sync.Observe(1100);
        Assert.Equal(3333, sync.Snap(3333, 0));
        Assert.Equal(0, reads);

        // Back on mid-track, the start is unknown again.
        on = true;
        sync.Observe(1200);
        Assert.Equal(3333, sync.Snap(3333, 0));
    }

    [Fact]
    public void ItReadsTheGameAtMostOnceEveryTwentyMilliseconds()
    {
        var sync = Make(Even);
        Observe(sync, -1, 0);
        Observe(sync, -1, MusicSync.ReadMilliseconds - 1);
        Assert.Equal(1, reads);

        Start(sync, 7, MusicSync.ReadMilliseconds);
        Assert.Equal(2, reads);
        Assert.Equal(MusicSync.ReadMilliseconds + 500, sync.Snap(MusicSync.ReadMilliseconds + 450, 0));
    }

    [Theory]
    [InlineData(2, false, 2)] // D: up two semitones
    [InlineData(7, false, -5)] // G: down a fourth rather than up a fifth
    [InlineData(6, true, -6)] // F sharp minor: the tritone goes down
    [InlineData(0, true, 0)] // C minor: unchanged
    public void TheRootMovesToTheKeysTonicTheShorterWay(int tonic, bool minor, int semitones)
    {
        var keyed = Even with { Keys = [new MusicKey(0, tonic, minor)] };
        var sync = Make(keyed);
        Observe(sync, -1, -1000);
        Start(sync, 7, 0);

        Assert.Equal(Math.Pow(2, semitones / 12.0), sync.PitchRatio(0, 100), 9);
    }

    [Fact]
    public void TheKeyInForceIsTheLastOneStartedAndNoKeyLeavesThePitch()
    {
        var keyed = Looping with { Keys = [new MusicKey(0, 2, false), new MusicKey(3, 4, false)] };
        var sync = Make(keyed, Even);
        Observe(sync, -1, -1000);
        Start(sync, 8, 0);

        Assert.Equal(Math.Pow(2, 2 / 12.0), sync.PitchRatio(0, 2900), 9);
        Assert.Equal(Math.Pow(2, 4 / 12.0), sync.PitchRatio(0, 3100), 9);
        // 4.6 s wraps to 2.6 s, before the second key.
        Assert.Equal(Math.Pow(2, 2 / 12.0), sync.PitchRatio(0, 4600), 9);

        Start(sync, 7, 5000);
        Assert.Equal(1.0, sync.PitchRatio(0, 5100));
        on = false;
        Assert.Equal(1.0, sync.PitchRatio(0, 5100));
    }

    [Fact]
    public void ParseSkipsRowsWithoutATempoAndReadsKeys()
    {
        const string json = """
            {"cues":[
              {"cue":1,"bpm":90,"beatsPerBar":3,"beatStartS":0.5,"loopStartS":1,"loopEndS":9,"sync":true,
               "keys":[{"atS":0,"tonic":9,"minor":true},{"atS":"x"}]},
              {"cue":2,"bpm":0,"beatsPerBar":4,"sync":true},
              {"cue":3,"beatsPerBar":4,"sync":true},
              {"bpm":100}
            ]}
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));

        var tracks = MusicTracks.Parse(stream);

        var only = Assert.Single(tracks).Value;
        Assert.Equal(new MusicTrack(1, 90, 3, 0.5, 1, 9, true, only.Keys), only);
        Assert.Equal(new MusicKey(0, 9, true), Assert.Single(only.Keys));
    }

    // The BGM object as it reads with no cue: -1, its player cleared.
    private void Observe(MusicSync sync, int cue, long at)
    {
        playing = new BgmState(cue, uint.MaxValue, cue);
        sync.Observe(at);
    }
}
