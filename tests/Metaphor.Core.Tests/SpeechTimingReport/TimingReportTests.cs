using Metaphor.SpeechTimingReport;

namespace Metaphor.Core.Tests.SpeechTimingReport;

/// <summary>The speech timing report (#1462) over fixture logs under <c>tests/fixtures/speech-timing/</c>, at a given 50
/// ms per character so each estimate can be worked by hand (the fixtures' comments in this file show the sums).</summary>
[Trait("Category", "Unit")]
public sealed class TimingReportTests
{
    private static TimingSession Load(string name) =>
        TimingSession.Parse(name, File.ReadLines(Path.Combine(AppContext.BaseDirectory, "speech-timing", name)));

    private static string Report(double? msPerChar, params string[] names) =>
        TimingReport.Write([.. names.Select(Load)], msPerChar);

    [Fact]
    public void EachContextGetsItsRowFromEveryLog()
    {
        var report = Report(50, "battle-backlog.txt", "field-cant-tell.txt");

        Assert.Contains("Logs: battle-backlog.txt, field-cant-tell.txt. Speaking rate: 50 ms per character, as given.", report, StringComparison.Ordinal);
        // Battle: 7 lines over 3 s of gaps; waits 0, 0, 0, 550 est (behind "Skill"), "Hit, 80" never started so has none; the backlog peaks at 1.7 s
        // when the long hit line queues behind "Skill" (ends 1850) and runs to the press's cut at 3000; "Attack" is cut
        // exactly (one line, backend could tell), the long hit line by estimate (3 of 7 words left), "Hit, 80" never
        // started; "A tip" replaced and "Enemy noticed" repeated (no words lost: just heard) are dropped by the policy.
        Assert.Contains("| battle | 7 | 140.0 | 0.0 s est | 0.6 s est | 1.7 s est | 29% | 2 (1 exact), ~6 words est | 3 (1 est), 5 words |", report, StringComparison.Ordinal);
        // Field, on a backend that can't tell: both lines estimated heard in full, the second waiting 0.6 s.
        Assert.Contains("| field | 2 | 26.7 | 0.0 s est | 0.6 s est | 1.4 s est | 100% | 0 (0 exact), ~0 words est | 0 (0 est), 0 words |", report, StringComparison.Ordinal);
        // Menu: "Items" cut 100 ms into its estimated 250, so estimated.
        Assert.Contains("| menu | 2 | 120.0 | 0.0 s | 0.0 s | 0.3 s est | 50% | 1 (0 exact), ~1 words est | 0 (0 est), 0 words |", report, StringComparison.Ordinal);
    }

    [Fact]
    public void PressesShowHowFarSpeechRanBehindThePlayer()
    {
        var report = Report(50, "battle-backlog.txt", "field-cant-tell.txt");

        // The press at 1200 had "Skill" (to 1850) ahead; the two at 2000 had the hit lines, cut at 3000, ahead.
        Assert.Contains("| battle | 3 | 2 | 1.0 s | 1.0 s |", report, StringComparison.Ordinal);
        Assert.Contains("| menu | 1 | 0 | 0.0 s | 0.0 s |", report, StringComparison.Ordinal);
        Assert.DoesNotContain("| field | ", report[report.IndexOf("## Speech behind", StringComparison.Ordinal)..report.IndexOf("## Lines most", StringComparison.Ordinal)], StringComparison.Ordinal);
    }

    [Fact]
    public void TheTopLinesAreThoseMostOftenCutDroppedOrRepeated()
    {
        var report = Report(50, "battle-backlog.txt");

        var top = report[report.IndexOf("### battle", StringComparison.Ordinal)..];
        Assert.Contains(
            "| Enemy noticed | 0 | 1 | 1 |\n| A tip | 0 | 1 | 0 |\n| Attack, 1 of 5 | 1 | 0 | 0 |\n"
            + "| Hit, 120 damage to the Spear Scourge | 1 | 0 | 0 |\n| Hit, 80 damage | 0 | 1 | 0 |",
            top.ReplaceLineEndings("\n"), StringComparison.Ordinal);
    }

    [Fact]
    public void TheRateIsMeasuredFromLinesHeardAloneToTheirEnd()
    {
        // Five 20-character lines, each 1200 ms from start to finish.
        var report = Report(null, "calibration.txt");

        Assert.Contains("Speaking rate: 60 ms per character, measured from 5 lines heard alone to their end.", report, StringComparison.Ordinal);
        Assert.Contains("1 log lines couldn't be read and were skipped.", report, StringComparison.Ordinal);
    }

    [Fact]
    public void WithTooFewMeasuredLinesTheRateIsTheAssumedOneAndSaysSo()
    {
        var report = Report(null, "field-cant-tell.txt");

        Assert.Contains("Speaking rate: 65 ms per character, assumed: only 0 lines could measure it", report, StringComparison.Ordinal);
    }

    [Fact]
    public void ACutTheBackendSawAloneIsExactAndOneItCouldntSeeIsEstimated()
    {
        var battle = Load("battle-backlog.txt");
        battle.Resolve(50);
        var menu = Load("field-cant-tell.txt");
        menu.Resolve(50);

        var attack = battle.Lines.Single(l => l.Text == "Attack, 1 of 5");
        Assert.Equal((Outcome.Cut, false, 3), (attack.Outcome, attack.OutcomeEstimated, attack.WordsLost));
        var notStarted = battle.Lines.Single(l => l.Text == "Hit, 80 damage");
        Assert.Equal((Outcome.Dropped, true, "cut-before-start"), (notStarted.Outcome, notStarted.OutcomeEstimated, notStarted.DroppedWhy));
        var items = menu.Lines.Single(l => l.Text == "Items");
        Assert.Equal((Outcome.Cut, true, 1), (items.Outcome, items.OutcomeEstimated, items.WordsLost));
    }

    [Fact]
    public void ADialogueLineIsNeverQuotedInTheTopLines()
    {
        var session = TimingSession.Parse("dialogue.txt", [
            "1000 queued id=1 ctx=dialogue kind=Dialogue set=none held=0 ahead=0 chars=20 words=4 text=\"A line of the script\"",
            "1000 started id=1 mode=interrupt",
            "1100 queued id=2 ctx=dialogue kind=Dialogue set=none held=0 ahead=1 chars=14 words=3 text=\"The next line.\"",
            "1100 cut ids=1 by=line:2",
            "1100 started id=2 mode=interrupt",
        ]);

        var report = TimingReport.Write([session], 50);

        Assert.DoesNotContain("A line of the script", report, StringComparison.Ordinal);
        Assert.Contains($"| {TimingReport.DialogueLine} | 1 | 0 | 0 |", report, StringComparison.Ordinal);
    }

    [Fact]
    public void InterruptingLinesAndAHeldLineDroppedStaleLeaveNoBacklog()
    {
        var session = TimingSession.Parse("interrupts.txt", [
            "1000 queued id=1 ctx=field kind=Key set=none held=0 ahead=0 chars=400 words=80 text=\"Long\"",
            "1000 started id=1 mode=interrupt",
            "1001 queued id=2 ctx=field kind=Help set=none held=0 ahead=1 chars=100 words=20 text=\"Held\"",
            "1100 press n=1",
            "1101 queued id=3 ctx=field kind=Key set=none held=1 ahead=1 chars=20 words=4 text=\"Row\"",
            "1101 cut ids=1 by=line:3 speaking=yes",
            "1101 started id=3 mode=interrupt",
            "1500 press n=1",
            "1501 queued id=4 ctx=field kind=Key set=none held=1 ahead=1 chars=20 words=4 text=\"Row two\"",
            "1501 cut ids=3 by=line:4 speaking=yes",
            "1501 started id=4 mode=interrupt",
            "2501 finished ids=4",
            "60000 dropped id=2 why=stale",
        ]);

        var report = TimingReport.Write([session], 50);

        // Presses at 1100 and 1500 see only the line the next one cuts at once, not the held line's 59 s to its drop.
        Assert.Contains("| field | 2 | 0 | 0.0 s |", report, StringComparison.Ordinal);
        Assert.DoesNotContain("59", report, StringComparison.Ordinal);
    }

    [Fact]
    public void ACutLineWithNoWordsDoesntStopTheReport()
    {
        var session = TimingSession.Parse("blank.txt", [
            "1000 queued id=1 ctx=menu kind=Notice set=none held=0 ahead=0 chars=3 words=0 text=\"\"",
            "1000 started id=1 mode=queue",
            "1050 cut ids=1 by=press speaking=yes",
        ]);

        session.Resolve(50);

        Assert.Equal((Outcome.Cut, 0), (session.Lines[0].Outcome, session.Lines[0].WordsLost));
    }

    // #1091: a status line folded into the one said before it is heard there, so it loses no words.
    [Fact]
    public void AFoldedLineLosesNoWords()
    {
        var session = TimingSession.Parse("folded.txt", [
            "1000 queued id=1 ctx=field kind=Status set=date held=0 ahead=1 chars=9 words=1 text=\"Watersday\"",
            "1500 dropped id=1 why=folded",
        ]);

        session.Resolve(50);

        Assert.Equal((Outcome.Dropped, 0), (session.Lines[0].Outcome, session.Lines[0].WordsLost));
    }

    [Fact]
    public void OneFinishedEventForSeveralLinesEndsOnlyTheLastThere()
    {
        // "Door, open" (10 characters, 500 ms) speaks from 0; "Next" is handed over behind it at 100 and the backend
        // reports silence at 3000: "Next" starts when "Door, open" ends, at 500, not at 3000.
        var session = TimingSession.Parse("group.txt", [
            "0 queued id=1 ctx=field kind=Callout set=none held=0 ahead=0 chars=10 words=2 text=\"Door, open\"",
            "0 started id=1 mode=queue",
            "100 queued id=2 ctx=field kind=Callout set=none held=0 ahead=1 chars=4 words=1 text=\"Next\"",
            "100 sent id=2 ahead=1",
            "3000 finished ids=1,2",
        ]);

        session.Resolve(50);

        Assert.Equal((500L, 500L, 3000L), (session.Lines[0].EndAt, session.Lines[1].StartAt!.Value, session.Lines[1].EndAt));
    }

    [Fact]
    public void ACutTheBackendWasntSeenSpeakingAtIsNotExact()
    {
        var session = TimingSession.Parse("unseen.txt", [
            "1000 queued id=1 ctx=menu kind=Key set=none held=0 ahead=0 chars=40 words=8 text=\"A long description of the item you chose\"",
            "1000 started id=1 mode=interrupt",
            "1100 cut ids=1 by=press speaking=unknown",
        ]);

        session.Resolve(50);

        Assert.Equal((Outcome.Cut, true), (session.Lines[0].Outcome, session.Lines[0].OutcomeEstimated));
    }

    [Fact]
    public void CutsAndDropsAreCountedByCause()
    {
        var report = Report(50, "battle-backlog.txt");

        // "Attack" cut by the next line; the long hit line cut by the press; "Hit, 80" never started; "A tip" replaced;
        // the second "Enemy noticed" a repeat.
        Assert.Contains("| Context | cut by line | cut by press | dropped: cut-before-start | dropped: repeat | dropped: replaced |", report, StringComparison.Ordinal);
        Assert.Contains("| battle | 1 | 1 | 1 | 1 | 1 |", report, StringComparison.Ordinal);
    }

    [Fact]
    public void EachLogGetsARowSplittingGameScriptFromModLines()
    {
        var game = TimingSession.Parse("game.txt",
        [
            "1000 queued id=1 ctx=dialogue kind=Dialogue set=none held=0 ahead=0 chars=10 words=2 text=\"x y\"",
            "1000 started id=1 mode=interrupt",
            "1100 queued id=2 ctx=dialogue kind=Navigation set=none held=0 ahead=1 chars=10 words=2 text=\"a b\"",
            "1100 cut ids=1 by=line:2 speaking=yes",
            "1100 started id=2 mode=interrupt",
            "5000 press n=2",
        ]);

        var report = TimingReport.Write([game, Load("battle-backlog.txt")], 50);

        Assert.Contains("| game.txt | 1 | 1 | 1 | 1 | 0 | 2 | 2 |", report, StringComparison.Ordinal);
        Assert.Contains("| battle-backlog.txt | 0 | 7 | 2 | 2 | 3 | 11 | 3 |", report, StringComparison.Ordinal);
    }

    [Fact]
    public void EscapedTextIsReadBack()
    {
        var session = TimingSession.Parse("x", ["1 queued id=1 ctx=menu kind=Key set=none held=0 ahead=0 chars=9 words=2 text=\"Say \\x22yes\\x22\""]);

        Assert.Equal("Say \"yes\"", Assert.Single(session.Lines).Text);
    }
}
