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

    private static readonly ScreenDiffOptions WithNumbers = new(NotOnScreen: true);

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
        }), WithNumbers);

        Assert.Equal(
            [
                new ScreenDiffFinding(1000, "ArchetypeTreeView", "3", ScreenDiffFinding.NotOnScreen, "9200"),
                new ScreenDiffFinding(1016, "ArchetypeTreeView", "3", ScreenDiffFinding.Unspoken, "6900"),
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

    // The mod's list positions are its own words; an "of" that is a value, as HP is, is still checked.
    [Fact]
    public void ThePositionsTheModSaysAreNotFlaggedButAValueSaidAsNOfMIs()
    {
        var diff = ScreenDiff.Of(Recording(recorder =>
        {
            At(1000, () => recorder.Read(TreeFocus, null, (int?)3));
            At(1016, () => DrawnText.For(recorder)!.Drawn(CostPane, "6900"));
            At(1020, () => Say(recorder, "Knight, 6900 MAG, 3 of 9"));
            At(1030, () => Say(recorder, "Page 2 of 4. Leon 1140 of 1440 HP"));
        }), WithNumbers);

        Assert.Equal(
            [
                new ScreenDiffFinding(1000, "ArchetypeTreeView", "3", ScreenDiffFinding.NotOnScreen, "1140"),
                new ScreenDiffFinding(1000, "ArchetypeTreeView", "3", ScreenDiffFinding.NotOnScreen, "1440"),
            ],
            diff.Findings);
    }

    // #933's other half: the tree shows a prerequisite, "Brawler rank 20", and the mod named the archetype but not its
    // rank. A 20 said elsewhere (the position) doesn't count; the number has to be said with its words.
    [Fact]
    public void ARequirementSaidWithoutItsRankIsFlagged()
    {
        var diff = ScreenDiff.Of(Recording(recorder =>
        {
            At(1000, () => recorder.Read(TreeFocus, null, (int?)3));
            At(1016, () => DrawnText.For(recorder)!.Drawn(NamePane, "Brawler rank 20"));
            At(1016, () => DrawnText.For(recorder)!.Drawn(CostPane, "6900 MAG"));
            At(1020, () => Say(recorder, "Knight, requires Brawler, 6900 MAG, 2 of 20"));
        }));

        Assert.Equal(
            [new ScreenDiffFinding(1016, "ArchetypeTreeView", "3", ScreenDiffFinding.Unspoken, "Brawler rank 20")],
            diff.Findings);
        Assert.Contains(
            "unspoken value #" + ScreenDiff.Hash("Brawler rank 20"),
            ScreenDiff.Lines(diff, LogScrubber.None(), text: false)[0],
            StringComparison.Ordinal);
    }

    [Fact]
    public void ARequirementAndACostSaidWithTheirWordsAreNotFlagged()
    {
        var diff = ScreenDiff.Of(Recording(recorder =>
        {
            At(1000, () => recorder.Read(TreeFocus, null, (int?)3));
            At(1016, () => DrawnText.For(recorder)!.Drawn(NamePane, "Brawler rank 20\nKnight"));
            At(1016, () => DrawnText.For(recorder)!.Drawn(CostPane, "6,900 MAG"));
            At(1020, () => Say(recorder, "Knight, requires brawler at rank 20, 6900 MAG"));
        }));

        Assert.Empty(diff.Findings);
    }

    // A fix checked offline: the recording said the table's cost, the replayed mod says the shown one.
    [Fact]
    public void AReplaysSpeechIsDiffedInPlaceOfTheRecordedSpeech()
    {
        var entries = Recording(recorder =>
        {
            At(1000, () => recorder.Read(TreeFocus, null, (int?)3));
            At(1016, () => DrawnText.For(recorder)!.Drawn(CostPane, "6900"));
            At(1020, () => Say(recorder, "Knight, 9200 MAG"));
        });
        var focus = entries.ToList().FindIndex(entry => entry.Name == TreeFocus);
        var replay = new ReplayResult(["Knight, 6900 MAG"], ["Knight, 9200 MAG"], null, entries.Count, [focus]);

        Assert.Equal(2, ScreenDiff.Of(entries, WithNumbers).Findings.Count);
        Assert.Empty(ScreenDiff.Of(entries, replay, WithNumbers).Findings);
        Assert.Single(ScreenDiff.Of(entries, replay with { Said = [] }, WithNumbers).Findings);
    }

    // #2028: a cursor event written damaged (a level-up's points that don't add up, #2013) is counted and left out.
    [Fact]
    public void ADamagedCursorEventIsSkippedAndCounted()
    {
        const string Damaged = "{\"Manager\":1,\"Command\":1,\"Result\":0,\"Top\":0,\"Row\":0,\"Flags\":0,\"ScreenClass\":\"ShopMenu\","
            + "\"LevelUp\":{\"Member\":0,\"Distributing\":true,\"ShownValues\":[1],\"PointsPutIn\":[1,2,3,4,5],\"PointsField\":0}}";
        var entries = Recording(recorder => At(1016, () => DrawnText.For(recorder)!.Drawn(NamePane, "Knight")))
            .Prepend(new RecordEntry(900, RecordKind.Event, RecordedEvents.Cursor, null, Damaged)).ToList();

        var diff = ScreenDiff.Of(entries);

        Assert.Equal(1, diff.Skipped);
        Assert.Equal(0, diff.Focuses);
        Assert.Equal([new ScreenDiffFinding(1016, ScreenDiffFinding.Outside, "-", ScreenDiffFinding.NoFocus, "Knight")], diff.Findings);
        Assert.Contains("1 unreadable cursor events skipped", ScreenDiff.Lines(diff, LogScrubber.None(), text: false)[^1], StringComparison.Ordinal);
    }

    // #2028: a focus ends when every pane drawn on it is gone; what is drawn after that has no focus.
    [Fact]
    public void AFocusEndsWhenItsPanesAreGoneAndLaterTextHasNoFocus()
    {
        var diff = ScreenDiff.Of(Recording(recorder =>
        {
            var drawn = DrawnText.For(recorder)!;
            At(1000, () => recorder.Read(TreeFocus, null, (int?)3));
            At(1016, () => drawn.Drawn(NamePane, "Knight"));
            At(2000, () => recorder.Read(DrawnText.Read, DrawnText.Args(NamePane), (string?)null));
            At(5000, () => drawn.Drawn(CostPane, "Third Screen"));
        }));

        Assert.Equal(
            [
                new ScreenDiffFinding(1016, "ArchetypeTreeView", "3", ScreenDiffFinding.Unspoken, "Knight"),
                new ScreenDiffFinding(5000, ScreenDiffFinding.Outside, "-", ScreenDiffFinding.NoFocus, "Third Screen"),
            ],
            diff.Findings);
    }

    // #2028: text drawn with no focus is judged by what was said near it, before or after.
    [Fact]
    public void TextDrawnWithNoFocusIsFlaggedUnlessSaidNearIt()
    {
        var diff = ScreenDiff.Of(Recording(recorder =>
        {
            var drawn = DrawnText.For(recorder)!;
            At(1000, () => Say(recorder, "Go to the first place"));
            At(1500, () => drawn.Drawn(NamePane, "Go to the first place"));
            At(30000, () => drawn.Drawn(CostPane, "Do the second thing"));
        }));

        Assert.Equal(
            [new ScreenDiffFinding(30000, ScreenDiffFinding.Outside, "-", ScreenDiffFinding.NoFocus, "Do the second thing")], diff.Findings);
    }

    // #2028: text said just before the focus counts as said on it, as the mod speaks as a screen opens.
    [Fact]
    public void TextSaidJustBeforeTheFocusCountsAsSaidOnIt()
    {
        var diff = ScreenDiff.Of(Recording(recorder =>
        {
            At(900, () => Say(recorder, "Knight"));
            At(1000, () => recorder.Read(TreeFocus, null, (int?)3));
            At(1016, () => DrawnText.For(recorder)!.Drawn(NamePane, "Knight"));
        }));

        Assert.Empty(diff.Findings);
    }

    // #2028: a cursor event with no screen class is no focus; it is listed once per class, by the class's address.
    [Fact]
    public void ACursorEventWithoutAScreenClassIsListedOncePerClass()
    {
        var diff = ScreenDiff.Of(Recording(recorder =>
        {
            At(500, () => recorder.Note(RecordKind.Event, RecordedEvents.Cursor, new CursorInput(1, 777, 0, 0, 2, 1, 0)));
            At(600, () => recorder.Note(RecordKind.Event, RecordedEvents.Cursor, new CursorInput(1, 777, 0, 0, 3, 1, 0)));
            At(700, () => recorder.Note(RecordKind.Event, RecordedEvents.Cursor, new CursorInput(1, 777, 0x14, 0, 3, 1, 0)));
        }));

        Assert.Equal([new ScreenDiffFinding(500, ScreenDiffFinding.Outside, "3", ScreenDiffFinding.NoClass, "777")], diff.Findings);
        Assert.Equal(0, diff.Focuses);
        Assert.Equal(2, ScreenDiff.Of(Recording(recorder =>
        {
            At(500, () => recorder.Note(RecordKind.Event, RecordedEvents.Cursor, new CursorInput(1, 777, 0, 0, 2, 1, 0)));
            At(600, () => recorder.Note(RecordKind.Event, RecordedEvents.Cursor, new CursorInput(1, 777, 0, 0, 3, 1, 0)));
        }), new ScreenDiffOptions(All: true)).Findings.Count);
    }

    // #2028: a number drawn with a thousands separator is still found, so it keeps its time.
    [Fact]
    public void ANumberDrawnWithASeparatorKeepsItsDrawTime()
    {
        var diff = ScreenDiff.Of(Recording(recorder => At(4321, () => DrawnText.For(recorder)!.Drawn(CostPane, "6,900"))));

        Assert.Equal([new ScreenDiffFinding(4321, ScreenDiffFinding.Outside, "-", ScreenDiffFinding.NoFocus, "6900")], diff.Findings);
    }

    // #2028: each distinct text is listed once with its first time, unless every one is asked for.
    [Fact]
    public void EachDistinctTextIsListedOnceWithItsFirstTimeUnlessAllIsAskedFor()
    {
        IReadOnlyList<RecordEntry> Make() => Recording(recorder =>
        {
            var drawn = DrawnText.For(recorder)!;
            At(1000, () => drawn.Drawn(NamePane, "Confirm"));
            At(9000, () => drawn.Drawn(NamePane, "Back"));
            At(20000, () => drawn.Drawn(NamePane, "Confirm"));
        });

        var once = ScreenDiff.Of(Make());
        var every = ScreenDiff.Of(Make(), new ScreenDiffOptions(All: true));

        Assert.Equal(["Confirm", "Back"], once.Findings.Select(finding => finding.Value));
        Assert.Equal(1, once.Repeats);
        Assert.Equal(3, every.Findings.Count);
    }

    // #2028: the game's own digits aren't recorded, so a number the mod said is not checked unless asked for, and the
    // summary says so.
    [Fact]
    public void NumbersSaidAreNotCheckedAgainstThePanesUnlessAskedFor()
    {
        IReadOnlyList<RecordEntry> Make() => Recording(recorder =>
        {
            At(1000, () => recorder.Read(TreeFocus, null, (int?)3));
            At(1020, () => Say(recorder, "Leon, 550 max"));
        });

        Assert.Empty(ScreenDiff.Of(Make()).Findings);
        Assert.Contains("not on screen unchecked", ScreenDiff.Lines(ScreenDiff.Of(Make()), LogScrubber.None(), text: false)[^1], StringComparison.Ordinal);
        Assert.Single(ScreenDiff.Of(Make(), WithNumbers).Findings);
    }

    // #2028: a pane that draws very many texts (a dialogue box, a button prompt row) is one line, not one per text.
    [Fact]
    public void APaneThatDrawsManyTextsIsCountedNotListed()
    {
        var diff = ScreenDiff.Of(Recording(recorder =>
        {
            var drawn = DrawnText.For(recorder)!;
            for (var i = 0; i < 30; i++)
            {
                At(1000 + (i * 1000), () => drawn.Drawn(NamePane, "Line " + i.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            }
        }));

        var only = Assert.Single(diff.Findings);
        Assert.Equal(ScreenDiffFinding.BusyPane, only.Kind);
        Assert.Equal("30", only.Focus);
    }

    // #2028: what a replay changes: the gaps it closes and the ones it opens, compared by value.
    [Fact]
    public void AReplaysChangesAreTheGapsItClosesAndTheOnesItOpens()
    {
        static ScreenDiffResult Of(params string[] values) =>
            new(1, [.. values.Select(value => new ScreenDiffFinding(1, "S", "0", ScreenDiffFinding.Unspoken, value))]);

        var (closed, opened) = ScreenDiff.Changes(Of("a", "b"), Of("b", "c"));

        Assert.Equal(["a"], closed.Findings.Select(finding => finding.Value));
        Assert.Equal(["c"], opened.Findings.Select(finding => finding.Value));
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
            [new ScreenDiffFinding(1016, "ArchetypeTreeView", "3", ScreenDiffFinding.Unspoken, "Knight")], diff.Findings);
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
            [new ScreenDiffFinding(1990, "ArchetypeTreeView", "4", ScreenDiffFinding.Unspoken, "4800")], diff.Findings);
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

        Assert.Equal([new ScreenDiffFinding(510, "ShopMenu", "3", ScreenDiffFinding.Unspoken, "1200")], diff.Findings);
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
        }), WithNumbers);

        var hashed = string.Join('\n', ScreenDiff.Lines(diff, LogScrubber.None(), text: false));
        var shown = string.Join('\n', ScreenDiff.Lines(diff, LogScrubber.None(), text: true));

        foreach (var value in new[] { "6900", "9200", "Knight" })
        {
            Assert.DoesNotContain(value, hashed, StringComparison.Ordinal);
            Assert.Contains(value, shown, StringComparison.Ordinal);
            Assert.Contains(ScreenDiff.Hash(value), hashed, StringComparison.Ordinal);
        }
        Assert.Contains("1016 ms ArchetypeTreeView focus 3: unspoken number #", hashed, StringComparison.Ordinal);
        Assert.StartsWith(
            "screen-diff: 1 focuses, 2 unspoken, 0 unspoken with no focus, 0 cursors without a class, 0 busy panes, 1 not on screen",
            hashed.Split('\n')[^1],
            StringComparison.Ordinal);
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

            var hashed = await Run(file, "--numbers");
            var shown = await Run(file, "--text");

            Assert.Equal(
                $"1000 ms ArchetypeTreeView focus 3: not on screen number #{ScreenDiff.Hash("9200")}\n" +
                $"1016 ms ArchetypeTreeView focus 3: unspoken number #{ScreenDiff.Hash("6900")}\n",
                string.Join('\n', hashed.ReplaceLineEndings("\n").Split('\n').Take(2)) + "\n");
            Assert.Contains("1 not on screen", hashed, StringComparison.Ordinal);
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
