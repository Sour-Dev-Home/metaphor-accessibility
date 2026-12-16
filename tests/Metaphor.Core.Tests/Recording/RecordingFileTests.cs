using System.IO.Compression;
using Metaphor.Core.Logging;
using Metaphor.Core.Recording;

namespace Metaphor.Core.Tests.Recording;

/// <summary>The recording's file (#1872, ADR 0035): gzip-compressed JSON lines that read back as written, with every
/// string scrubbed on the way out.</summary>
[Trait("Category", "Unit")]
public sealed class RecordingFileTests
{
    [Fact]
    public void EntriesReadBackAsWritten()
    {
        RecordEntry[] entries =
        [
            new(0, RecordKind.Header, "mod", null, "\"abc\""),
            new(12, RecordKind.Read, "BattleUnits.Hp", "[160]", "42"),
            new(13, RecordKind.Read, "Field.Read", null, "null"),
            new(20, RecordKind.Input, "Pad", "[0,4096,true]", null),
            new(21, RecordKind.Spoken, RecordedAnnouncer.Queued, null, "\"Ward 3\""),
        ];

        Assert.Equal(entries, RoundTrip(entries, text => text));
    }

    [Fact]
    public void ItIsCompressed()
    {
        var entries = Enumerable.Range(0, 1000)
            .Select(i => new RecordEntry(i, RecordKind.Input, "Pad", "[0,0,true]", null)).ToList();
        using var stream = new MemoryStream();

        RecordingFile.Write(stream, entries, text => text);

        // About 45 KB as text.
        Assert.True(stream.Length < 5_000, $"{stream.Length} bytes");
        stream.Position = 0;
        using var zip = new GZipStream(stream, CompressionMode.Decompress);
        Assert.True(zip.ReadByte() >= 0);
    }

    [Fact]
    public void EveryStringAndKeyIsScrubbedButNumbersAreNot()
    {
        var scrubber = new LogScrubber([@"C:\Players\someone"]);
        scrubber.AddName("Avelyn");
        RecordEntry[] entries =
        [
            new(1, RecordKind.Spoken, RecordedAnnouncer.Queued, null, "\"Avelyn joined the party.\""),
            new(3, RecordKind.Read, "Names.Typed", "[\"Avelyn\"]", "{\"Avelyn\":7,\"text\":\"C:\\\\Players\\\\someone\\\\x\"}"),
        ];

        var read = RoundTrip(entries, scrubber.Scrub);
        var all = string.Join('\n', read.Select(entry => entry.Args + entry.Value));

        Assert.DoesNotContain("Avelyn joined", all, StringComparison.Ordinal);
        Assert.Contains(LogScrubber.Name + " joined the party.", all, StringComparison.Ordinal);
        Assert.Contains("[\"" + LogScrubber.Name + "\"]", all, StringComparison.Ordinal);
        Assert.DoesNotContain(@"Players\\someone", all, StringComparison.Ordinal);
        // A dictionary's key can be text too.
        Assert.Contains("\"" + LogScrubber.Name + "\":7", all, StringComparison.Ordinal);
    }

    [Fact]
    public void ARepeatedStringIsScrubbedOnceAndStillScrubbed()
    {
        var calls = 0;
        var entries = Enumerable.Range(0, 50)
            .Select(i => new RecordEntry(i, RecordKind.Read, "Field.Read", null, "{\"Name\":\"secret\"}")).ToList();

        var read = RoundTrip(entries, text =>
        {
            calls++;
            return text.Replace("secret", "x", StringComparison.Ordinal);
        });

        Assert.All(read, entry => Assert.Equal("{\"Name\":\"x\"}", entry.Value));
        // Kind's name, "Name" and its value: three distinct strings across 50 entries (plus the entry name).
        Assert.True(calls <= 4, $"{calls} scrubs");
    }

    [Fact]
    public void AnotherFileIsRefused()
    {
        using var stream = new MemoryStream();
        using (var zip = new GZipStream(stream, CompressionLevel.Fastest, leaveOpen: true))
        {
            zip.Write("{\"format\":\"something-else\",\"version\":1}\n"u8);
        }
        stream.Position = 0;

        Assert.Throws<InvalidDataException>(() => RecordingFile.Read(stream));
    }

    private static IReadOnlyList<RecordEntry> RoundTrip(IEnumerable<RecordEntry> entries, Func<string, string> scrub)
    {
        using var stream = new MemoryStream();
        RecordingFile.Write(stream, entries, scrub);
        stream.Position = 0;
        return RecordingFile.Read(stream);
    }
}
