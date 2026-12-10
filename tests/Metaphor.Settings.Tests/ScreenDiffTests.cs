using Metaphor.Core.Announcements;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Metaphor.Core.Recording;
using Metaphor.Replay;

namespace Metaphor.Settings.Tests;

/// <summary>The screen-against-speech diff (#1916) over synthetic recordings written the way dev mode writes them: the
/// drawn text through <see cref="DrawnText"/>, the speech through <see cref="RecordedAnnouncer"/>, the focus as the
/// Archetype Tree's view read or a menu's cursor event, saved and read back as a file.</summary>
[Trait("Category", "Unit")]
public sealed class ScreenDiffTests
{
    private const string TreeFocus = "ArchetypeTreeView.Focused";
    private const long CostPane = 0x7ff6a000;
    private const long NamePane = 0x7ff6a100;

    private long now;

    // #933: the tree shows the discounted cost, 6900, and the mod said the table's, 9200.
    [Fact]
    public void TheArchetypeTreesShownCostTheModNeverSaidIsFlaggedWithTheCostItSaidInstead()
    {
        var diff = ScreenDiff.Of(Recording(recorder =>
        {
            At(1000, () => recorder.Read(TreeFocus, null, (int?)3));
            At(1016, () => DrawnText.For(recorder)!.Drawn(CostPane, "6900"));
            At(1020, () => Say(recorder, "Knight, 9200 MAG"));
        }));

        Assert.Equal(
            [
                new ScreenDiffFinding(1000, "ArchetypeTreeView", "3", ScreenDiffFinding.Unspoken, "6900"),
                new ScreenDiffFinding(1000, "ArchetypeTreeView", "3", ScreenDiffFinding.NotOnScreen, "9200"),
            ],
            diff.Findings);
        Assert.Equal(1, diff.Focuses);
    }

    [Fact]
    public void ACostSaidAsShownIsNotFlagged()
    {
        var diff = ScreenDiff.Of(Recording(recorder =>
        {
            At(1000, () => recorder.Read(TreeFocus, null, (int?)3));
            At(1016, () => DrawnText.For(recorder)!.Drawn(CostPane, "6,900"));
            At(1016, () => DrawnText.For(recorder)!.Drawn(NamePane, "Knight"));
            At(1020, () => Say(recorder, "knight, 6900 MAG"));
        }));

        Assert.Empty(diff.Findings);
    }

    [Fact]
    public void ANameOnScreenTheModNeverSaidIsFlagged()
    {
        var diff = ScreenDiff.Of(Recording(recorder =>
        {
            At(1000, () => recorder.Read(TreeFocus, null, (int?)3));
            At(1016, () => DrawnText.For(recorder)!.Drawn(NamePane, "Knight"));
            At(1020, () => Say(recorder, "Locked"));
        }));

        Assert.Equal(
            [new ScreenDiffFinding(1000, "ArchetypeTreeView", "3", ScreenDiffFinding.Unspoken, "Knight")], diff.Findings);
    }

    // A focus's details are drawn as it moves, and a pane drawn just before the focus read belongs to the new focus.
    [Fact]
    public void EachFocusIsDiffedOnItsOwnWithItsEntryTime()
    {
        var diff = ScreenDiff.Of(Recording(recorder =>
        {
            var drawn = DrawnText.For(recorder)!;
            At(1000, () => recorder.Read(TreeFocus, null, (int?)3));
            At(1016, () => drawn.Drawn(CostPane, "6900"));
            At(1020, () => Say(recorder, "6900 MAG"));
            At(1990, () => drawn.Drawn(CostPane, "4800"));
            At(2000, () => recorder.Read(TreeFocus, null, (int?)4));
            At(2020, () => Say(recorder, "Locked"));
        }));

        Assert.Equal(
            [new ScreenDiffFinding(2000, "ArchetypeTreeView", "4", ScreenDiffFinding.Unspoken, "4800")], diff.Findings);
        Assert.Equal(2, diff.Focuses);
    }

    [Fact]
    public void AMenusCursorIsAScreenAndFocusToo()
    {
        var diff = ScreenDiff.Of(Recording(recorder =>
        {
            At(500, () => recorder.Note(
                RecordKind.Event, RecordedEvents.Cursor, new CursorInput(1, null, 0, 0, 2, 1, 0, "ShopMenu")));
            At(510, () => DrawnText.For(recorder)!.Drawn(CostPane, "1200"));
            At(520, () => Say(recorder, "Potion"));
        }));

        Assert.Equal([new ScreenDiffFinding(500, "ShopMenu", "3", ScreenDiffFinding.Unspoken, "1200")], diff.Findings);
    }

    // Committed output (an issue, a PR) holds no game text: each value is a hash. --text shows it, locally.
    [Fact]
    public void TheLinesHashEachValueUnlessTextIsAskedFor()
    {
        var diff = ScreenDiff.Of(Recording(recorder =>
        {
            At(1000, () => recorder.Read(TreeFocus, null, (int?)3));
            At(1016, () => DrawnText.For(recorder)!.Drawn(CostPane, "6900"));
            At(1016, () => DrawnText.For(recorder)!.Drawn(NamePane, "Knight"));
            At(1020, () => Say(recorder, "9200 MAG"));
        }));

        var hashed = string.Join('\n', ScreenDiff.Lines(diff, LogScrubber.None(), text: false));
        var shown = string.Join('\n', ScreenDiff.Lines(diff, LogScrubber.None(), text: true));

        foreach (var value in new[] { "6900", "9200", "Knight" })
        {
            Assert.DoesNotContain(value, hashed, StringComparison.Ordinal);
            Assert.Contains(value, shown, StringComparison.Ordinal);
            Assert.Contains(ScreenDiff.Hash(value), hashed, StringComparison.Ordinal);
        }
        Assert.Contains("1000 ms ArchetypeTreeView focus 3: unspoken number #", hashed, StringComparison.Ordinal);
        Assert.Equal("screen-diff: 1 focuses, 2 unspoken, 1 not on screen", hashed.Split('\n')[^1]);
    }

    [Fact]
    public void TheShownTextIsScrubbed()
    {
        var scrubber = new LogScrubber([]);
        scrubber.AddName("Leonhart");
        var diff = ScreenDiff.Of(Recording(recorder =>
        {
            At(1000, () => recorder.Read(TreeFocus, null, (int?)3));
            At(1016, () => DrawnText.For(recorder)!.Drawn(NamePane, "Leonhart's tree"));
        }));

        var shown = string.Join('\n', ScreenDiff.Lines(diff, scrubber, text: true));

        Assert.DoesNotContain("Leonhart", shown, StringComparison.Ordinal);
        Assert.Contains(LogScrubber.Name, shown, StringComparison.Ordinal);
    }

    // The tool as the maintainer runs it on a saved recording: hashed by default, text only when asked.
    [Fact]
    public async Task TheReplayToolsDiffCommandPrintsHashesUnlessTextIsAskedFor()
    {
        var entries = Recording(recorder =>
        {
            At(1000, () => recorder.Read(TreeFocus, null, (int?)3));
            At(1016, () => DrawnText.For(recorder)!.Drawn(CostPane, "6900"));
            At(1020, () => Say(recorder, "9200 MAG"));
        });
        var folder = Directory.CreateTempSubdirectory("screen-diff-tool-");
        try
        {
            var file = Path.Combine(folder.FullName, "recording-mark-1.mrec");
            using (var stream = File.Create(file))
            {
                RecordingFile.Write(stream, entries, text => text);
            }

            var hashed = await Run(file);
            var shown = await Run(file, "--text");

            Assert.Equal(
                $"1000 ms ArchetypeTreeView focus 3: unspoken number #{ScreenDiff.Hash("6900")}\n" +
                $"1000 ms ArchetypeTreeView focus 3: not on screen number #{ScreenDiff.Hash("9200")}\n" +
                "screen-diff: 1 focuses, 1 unspoken, 1 not on screen\n",
                hashed.ReplaceLineEndings("\n"));
            Assert.Contains("unspoken number \"6900\"", shown, StringComparison.Ordinal);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static async Task<string> Run(params string[] args)
    {
        var start = new System.Diagnostics.ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add(typeof(ScreenDiff).Assembly.Location);
        start.ArgumentList.Add("diff");
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }
        using var process = System.Diagnostics.Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        await process.WaitForExitAsync(limit.Token);
        Assert.Equal(string.Empty, await error);
        Assert.Equal(0, process.ExitCode);
        return await output;
    }

    // A raw recording cut to a fixture keeps the drawn text's reads, never their text.
    [Fact]
    public void CuttingARecordingDropsTheDrawnText()
    {
        var entries = Recording(recorder => At(1016, () => DrawnText.For(recorder)!.Drawn(CostPane, "Knight 6900")));

        var cut = RecordingCutter.Cut(entries);

        Assert.Contains(DrawnText.Read, cut, StringComparison.Ordinal);
        Assert.DoesNotContain("Knight", cut, StringComparison.Ordinal);
        Assert.DoesNotContain("6900", cut, StringComparison.Ordinal);
    }

    private static void Say(IRecorder recorder, string line) =>
        new RecordedAnnouncer(new SilentAnnouncer(), recorder).Announce(new Announcement(line, true));

    private void At(long milliseconds, Action write)
    {
        now = milliseconds;
        write();
    }

    private IReadOnlyList<RecordEntry> Recording(Action<IRecorder> run)
    {
        var recorder = new RollingRecorder(() => now, window: null);
        run(recorder);
        using var stream = new MemoryStream();
        RecordingFile.Write(stream, recorder.Snapshot(), text => text);
        stream.Position = 0;
        return RecordingFile.Read(stream);
    }
}
