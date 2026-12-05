using Metaphor.Core.Input;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Tests.Messages;

/// <summary>The field barks' clip lengths (#1091): read by name from a made-up ACB's cue tables, and what a line's
/// VOICE tags make of them.</summary>
[Trait("Category", "Unit")]
public sealed class PartVoiceLengthsTests
{
    private const uint Endless = 0xFFFFFFFF;
    // 10 s of 10 ms waits for the read on the thread pool, as the repo's other thread-pool tests allow.
    private const int Tries = 1000;

    // Made-up cues; the names follow the partvoice pattern, the lengths are cue 1121's and cue 3477's
    // (docs/findings/lip-sync-length-word.md).
    private static byte[] Acb() => UtfTableBuilder.Header(
        ("CueTable", UtfTableBuilder.Table([new("CueId", 4, true), new("Length", 4, true)],
            [[1121u, 456u], [3477u, 659u], [9000u, Endless]])),
        ("CueNameTable", UtfTableBuilder.Table([new("CueName", 10, true), new("CueIndex", 2, true)],
            [["v_co_bark_a", 0], ["v_co_bark_b", 1], ["v_co_loop", 2], ["v_co_past_end", 7]])));

    [Fact]
    public void EachNamedCueHasItsLength()
    {
        var lengths = PartVoiceLengths.Read(Acb())!;

        Assert.Equal(456, lengths["v_co_bark_a"]);
        Assert.Equal(659, lengths["v_co_bark_b"]);
        Assert.False(lengths.ContainsKey("v_co_loop"));
        Assert.False(lengths.ContainsKey("v_co_past_end"));
    }

    [Fact]
    public void BytesWithoutCueTablesReadNothing()
    {
        Assert.Null(PartVoiceLengths.Read([1, 2, 3]));
        Assert.Null(PartVoiceLengths.Read(UtfTableBuilder.Header(
            ("CueTable", UtfTableBuilder.Table([new("Length", 4, true)], [[1u]])))));
    }

    [Fact]
    public void ALineTakesItsBarksLengthOnceTheArchiveHasLoaded()
    {
        var source = Source();
        const string line = "<VOICE \"v_co_bark_a\">Over here.";

        Assert.Equal(new LineClip(true, 456), Loaded(source, VoiceLanguage.English, line));
        Assert.Equal(new LineClip(true, 659), source.Clip(VoiceLanguage.English,
            "<VOICE \"v_co_bark_a\"><VOICE \"v_co_bark_b\">Two."));
    }

    [Fact]
    public void ALineWithNoClipIsUnvoiced() =>
        Assert.Equal(new LineClip(false, null), Source().Clip(VoiceLanguage.English, "Just text."));

    [Fact]
    public void AnEventClipOrAnUnknownLanguageHasNoLength()
    {
        var source = Source();
        Loaded(source, VoiceLanguage.English, "<VOICE \"v_co_bark_a\">x");

        Assert.Equal(new LineClip(true, null), source.Clip(VoiceLanguage.English, "<VOICE \"v_e00_002_001_01\">x"));
        Assert.Equal(new LineClip(true, null), source.Clip(VoiceLanguage.Unknown, "<VOICE \"v_co_bark_a\">x"));
    }

    [Fact]
    public void AnArchiveThatCantBeReadLeavesTheLengthUnknownAndSaysSo()
    {
        var lines = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var source = new PartVoiceLengthSource(() => throw new IOException("no archive"), lines.Enqueue);

        for (var tries = 0; tries < Tries && lines.IsEmpty; tries++)
        {
            Assert.Equal(new LineClip(true, null), source.Clip(VoiceLanguage.Japanese, "<VOICE \"v_co_bark_a\">x"));
            Thread.Sleep(10);
        }

        Assert.Equal(["bark lengths: can't read the archive: IOException"], lines.ToArray());
    }

    private static PartVoiceLengthSource Source()
    {
        var acb = Acb();
        return new PartVoiceLengthSource(
            () => CpkArchiveTests.Archive(("EN/sound", "partvoice.acb", acb, acb.Length)), _ => { });
    }

    // Asks until the read on the thread pool has finished; the first answers carry no length.
    private static LineClip Loaded(PartVoiceLengthSource source, VoiceLanguage language, string line)
    {
        var clip = source.Clip(language, line);
        for (var tries = 0; tries < Tries && clip.Milliseconds is null; tries++)
        {
            Thread.Sleep(10);
            clip = source.Clip(language, line);
        }
        Assert.True(clip.Milliseconds is not null, "the archive didn't load within 10 s");
        return clip;
    }
}
