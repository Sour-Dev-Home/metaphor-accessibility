using Metaphor.Core.Messages;
using Metaphor.Core.Recording;
using Metaphor.Replay;

namespace Metaphor.Settings.Tests;

/// <summary>Holding one build's replay against another's, and what the tool's report and exit code say (#1991).</summary>
[Trait("Category", "Unit")]
public sealed class ReplayBaselineTests
{
    [Fact]
    public void OneMissingLineIsOneDifferenceNotEveryLaterOne()
    {
        Assert.Equal([new LineChange(1, null)], LineDiff.Of(["a", "b", "c", "d"], ["a", "c", "d"]));
        Assert.Equal([new LineChange(null, 0), new LineChange(2, null), new LineChange(null, 3)],
            LineDiff.Of(["a", "b", "c"], ["x", "a", "b", "y"]));
        Assert.Empty(LineDiff.Of(["a"], ["a"]));
        Assert.Empty(LineDiff.Of([], []));
    }

    [Fact]
    public void EveryDifferenceIsListedWithItsEntryAndCounted()
    {
        var report = DeterminismReport.Of(new ReplayResult(
            ["a", "extra", "c"], ["a", "b", "c", "d"], null, 50, SaidAfter: [1, 20, 30], RecordedAt: [2, 22, 31, 40]));

        Assert.False(report.Passed);
        Assert.Contains("2 of 4 recorded lines matched, 2 not said, 1 said besides", report.Summary, StringComparison.Ordinal);
        Assert.Equal(
            ["not said at entry 22: \"b\"", "said besides at entry 20: \"extra\"", "not said at entry 40: \"d\""],
            report.Differences);
    }

    // A replay that stopped isn't charged with the lines after the stop.
    [Fact]
    public void AStoppedReplayIsComparedAsFarAsItGot()
    {
        var report = DeterminismReport.Of(new ReplayResult(
            ["a"], ["a", "b"], "a read", 10, SaidAfter: [1], RecordedAt: [2, 22]));

        Assert.False(report.Passed);
        Assert.Empty(report.Differences);
        Assert.StartsWith("determinism: stopped after 1 matching lines", report.Summary, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(3_000, false)]
    [InlineData(600_000, true)]
    public void ARecordingWhoseWindowDroppedTheStartIsNotCalledARecorderBug(long firstEvent, bool midRun)
    {
        RecordEntry[] entries =
        [
            .. ReplayFidelityTests.Record([], _ => { }),
            new(firstEvent, RecordKind.Input, "WindowMessage", "[132]", null),
            new(firstEvent, RecordKind.Spoken, "queued", null, "\"A line only the live run said\""),
        ];

        var report = DeterminismReport.Of(Replayer.Run(entries));

        Assert.Contains(midRun ? "differs from the live run at line 1" : "recorder bug at line 1", report.Summary, StringComparison.Ordinal);
    }

    // Both builds lack what came before the window, so only what the code changed is listed.
    [Fact]
    public void TheBaselineListsOnlyWhatTheTwoBuildsSayDifferently()
    {
        string[] live = ["first", "137", "last"];
        var baseline = ReplayBaseline.Of(new(["first", "137 damage", "last"], live, null, 9), "hash", "aaaa");

        var same = baseline.Compare(new(["first", "137 damage", "last"], live, null, 9));
        var changed = baseline.Compare(new(["first", "137 damage", "new"], live, null, 9, SaidAfter: [1, 2, 3]));

        Assert.True(same.Passed);
        Assert.Contains("against the live run, aaaa matched 2 of 3 lines", same.Lines[^2], StringComparison.Ordinal);
        Assert.False(changed.Passed);
        Assert.Equal(["no longer said: \"last\"", "now said at entry 3: \"new\""], changed.Lines.Take(2));
    }

    [Fact]
    public void AReadOnlyTheNewBuildAsksOrAStopIsNeverTheSame()
    {
        var baseline = ReplayBaseline.Of(new(["a"], ["a"], null, 9, Unmatched: [new("StoryFlag[1]", 1, 4)]), "hash", "aaaa");

        Assert.True(baseline.Compare(new(["a"], ["a"], null, 9, Unmatched: [new("StoryFlag[1]", 1, 4)])).Passed);
        Assert.False(baseline.Compare(new(["a"], ["a"], null, 9, Unmatched: [new("StoryFlag[2]", 1, 4)])).Passed);
        Assert.False(baseline.Compare(new(["a"], ["a"], null, 9, Unmatched: [new("StoryFlag[1]", 1, 5)])).Passed);
        Assert.False(baseline.Compare(new(["a"], ["a"], "a view", 5)).Passed);
    }

    // The same words, but interrupting, or later, are not what the other build said.
    [Fact]
    public void ALineThatInterruptsOrComesAtAnotherEntryIsAChange()
    {
        ReplayResult Said(bool interrupts, int entry) => new(
            ["a"], ["a"], null, 9, SaidAfter: [entry], SaidInterrupting: [interrupts], RecordedInterrupting: [false]);
        var baseline = ReplayBaseline.Of(Said(false, 4), "hash", "aaaa");

        Assert.True(baseline.Compare(Said(false, 4)).Passed);
        Assert.False(baseline.Compare(Said(true, 4)).Passed);
        Assert.Equal("said at another time, entry 6, was 4: \"a\"", baseline.Compare(Said(false, 6)).Lines[0]);
        Assert.False(baseline.Compare(Said(false, 6)).Passed);
        Assert.True(DeterminismReport.Of(Said(false, 4)).Passed);
        Assert.False(DeterminismReport.Of(Said(true, 4)).Passed);
    }

    [Fact]
    public void AFileThatIsNotAnArchiveIsMissing()
    {
        var folder = Directory.CreateTempSubdirectory("replay-archive-");
        try
        {
            var archive = Path.Combine(folder.FullName, "base.cpk");
            File.WriteAllText(archive, "garbage");

            using var inputs = new ReplayInputs(null, archive, _ => null);

            Assert.Contains("isn't a game archive", Assert.Single(inputs.Missing), StringComparison.Ordinal);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void AReplaysFolderIsACopySoADeployedModsLogsAreLeftAlone()
    {
        var mod = Directory.CreateTempSubdirectory("replay-mod-");
        try
        {
            Directory.CreateDirectory(Path.Combine(mod.FullName, "data", "objectives"));
            File.WriteAllText(Path.Combine(mod.FullName, "data", "objectives", "places.json"), "{}");
            File.WriteAllText(Path.Combine(mod.FullName, "trail.txt"), "live");

            string own;
            using (var inputs = new ReplayInputs(mod.FullName, null, _ => null))
            {
                own = inputs.Options.ModFolder;
                Assert.NotEqual(mod.FullName, own);
                Assert.True(File.Exists(Path.Combine(own, "data", "objectives", "places.json")));
                Assert.False(File.Exists(Path.Combine(own, "trail.txt")));
                Assert.Contains("archive", Assert.Single(inputs.Missing), StringComparison.Ordinal);
            }
            Assert.False(Directory.Exists(own));
        }
        finally
        {
            mod.Delete(recursive: true);
        }
    }

    [Fact]
    public void AnArchiveOfAnotherGameBuildIsNotTheRecordings()
    {
        var game = Directory.CreateTempSubdirectory("replay-game-");
        try
        {
            var archive = Path.Combine(game.FullName, "base.cpk");
            using (var cpk = File.Create(archive))
            {
                TestCpk.Archive().CopyTo(cpk);
            }
            File.WriteAllText(Path.Combine(game.FullName, "METAPHOR.exe"), "made up");
            string own;
            using (var exe = File.OpenRead(Path.Combine(game.FullName, "METAPHOR.exe")))
            {
                own = ReplayBaseline.Hash(exe);
            }

            using var other = new ReplayInputs(null, archive, _ => null, "another build");
            using var same = new ReplayInputs(null, archive, _ => null, own);
            File.Delete(Path.Combine(game.FullName, "METAPHOR.exe"));
            using var untold = new ReplayInputs(null, archive, _ => null, own);

            Assert.Single(untold.Missing);
            Assert.Contains("another", Assert.Single(other.Missing), StringComparison.Ordinal);
            Assert.Empty(same.Missing); // The data is this build's own, beside the tool.
        }
        finally
        {
            game.Delete(recursive: true);
        }
    }

    // diff --replay exited 0 whatever the replay went past, and a baseline must be of this recording.
    [Fact]
    public async Task TheToolsExitCodeTellsAProvenReplayFromAnyOther()
    {
        var folder = Directory.CreateTempSubdirectory("replay-exit-");
        try
        {
            var archive = Path.Combine(folder.FullName, "base.cpk");
            using (var cpk = File.Create(archive))
            {
                TestCpk.Archive().CopyTo(cpk);
            }
            var whole = Save("recording-mark-1.mrec", Recorded());
            var lacking = Save("recording-mark-2.mrec",
                [.. Recorded().Append(new(1, RecordKind.Unrecordable, RecordedEvents.Shown, null, null))]);

            await Exits(0, [whole], archive);
            await Exits(1, [whole], null);
            await Exits(0, ["diff", whole, "--replay"], archive);
            await Exits(1, ["diff", lacking, "--replay"], archive);
            var silent = Save("recording-mark-3.mrec",
                [.. Recorded(), new(9, RecordKind.Spoken, RecordedAnnouncer.Queued, null, "\"A line only the live run said\"")]);
            await Exits(1, ["diff", silent, "--replay"], archive);
            await Exits(0, ["diff", lacking], archive);
            await Exits(2, [whole, "--baseline"], archive);
            await Exits(0, [whole, "--save-baseline"], archive);
            await Exits(0, [whole, "--baseline"], archive);
            File.Copy(ReplayBaseline.PathFor(whole), ReplayBaseline.PathFor(lacking));
            await Exits(2, [lacking, "--baseline"], archive);
            await Exits(1, [lacking, "--save-baseline"], archive);
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        string Save(string name, IReadOnlyList<RecordEntry> entries)
        {
            var path = Path.Combine(folder.FullName, name);
            using var stream = File.Create(path);
            RecordingFile.Write(stream, entries, text => text);
            return path;
        }
    }

    // Recorded with the archive and data there, as the live run has them: a feature with its tables asks the game more.
    private static IReadOnlyList<RecordEntry> Recorded()
    {
        using var inputs = new ReplayInputs(null, null, _ => null);
        var background = new FrameScheduler();
        return ReplayFidelityTests.Record([], composed =>
        {
            background.RunPending();
            Play(composed);
        }, reads => reads with { OpenArchive = () => TestCpk.Archive(), Background = background }, inputs.Options.ModFolder);
    }

    private static void Play(Composition.ComposedMod composed)
    {
        composed.Events.Compiled(new MessageFileCompiled(
            "event/e100.msg", 7, "@MES_a\n{\n<NS>Ada<NE>\nThe gate is open.\n<WAIT>\n}\n"));
        composed.Events.Requested(new LineRequested(0, "MES_a"));
    }

    // The tool as it is run, with the archive beside METAPHOR_GAME_EXE or none.
    private static async Task Exits(int code, string[] args, string? archive)
    {
        var start = new System.Diagnostics.ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
        start.Environment["METAPHOR_GAME_EXE"] = archive is null ? "" : Path.Combine(Path.GetDirectoryName(archive)!, "METAPHOR.exe");
        start.ArgumentList.Add(typeof(Replayer).Assembly.Location);
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }
        using var process = System.Diagnostics.Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        await process.WaitForExitAsync(limit.Token);
        Assert.True(process.ExitCode == code, $"exit {process.ExitCode}, not {code}: {await output}{await error}");
    }
}
