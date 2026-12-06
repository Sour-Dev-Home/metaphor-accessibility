using Metaphor.Core.Announcements;

namespace Metaphor.Core.Tests.Announcements;

/// <summary>The speech policy (#1326, decisions of 2026-12-03): classes by kind, the queue, staleness, the focus-move
/// drop and the repeat filter, all behind <c>speech.policy</c>.</summary>
[Trait("Category", "Unit")]
public sealed class SpeechPolicyTests : IDisposable
{
    private readonly ManualClock clock = new();
    private readonly RecordingAnnouncer speech = new();
    private readonly Progress progress = new() { Speaking = false };
    private readonly SpeechPolicy policy;
    private bool on = true;

    public SpeechPolicyTests() => policy = new SpeechPolicy(speech, progress, () => on, clock);

    public void Dispose() => policy.Dispose();

    private static Announcement Line(string text, SpeechKind? kind, bool interrupt = false, bool lasting = false) =>
        new(text, interrupt) { Kind = kind, Lasting = lasting };

    private List<string> Said() => [.. speech.Said.Select(said => said.Text)];

    // A line starts speaking: the backend reports it until the test ends it.
    private void Speaking() => progress.Speaking = true;

    private void SpeechEnds()
    {
        progress.Speaking = false;
        clock.Advance(PacedBackend.Settle);
        clock.Tick();
    }

    [Fact]
    public void EveryKindHasAClass()
    {
        foreach (var kind in Enum.GetValues<SpeechKind>())
        {
            Assert.True(Enum.IsDefined(SpeechKinds.ClassOf(kind)), $"{kind} has no class");
        }
    }

    [Theory]
    [InlineData(SpeechKind.Navigation, SpeechClass.Interrupt)]
    [InlineData(SpeechKind.Key, SpeechClass.Interrupt)]
    [InlineData(SpeechKind.Dialogue, SpeechClass.Interrupt)]
    [InlineData(SpeechKind.Notice, SpeechClass.Queue)]
    [InlineData(SpeechKind.Callout, SpeechClass.Queue)]
    [InlineData(SpeechKind.Help, SpeechClass.Queue)]
    [InlineData(SpeechKind.Target, SpeechClass.Queue)]
    [InlineData(SpeechKind.BattleEvent, SpeechClass.Queue)]
    [InlineData(SpeechKind.Popup, SpeechClass.Queue)]
    [InlineData(SpeechKind.Urgent, SpeechClass.Urgent)]
    [InlineData(SpeechKind.Status, SpeechClass.Queue)]
    public void EachKindHasTheDecidedClass(SpeechKind kind, SpeechClass expected) =>
        Assert.Equal(expected, SpeechKinds.ClassOf(kind));

    // #1485: on a save load the area, date and mission came together behind a dialogue line; none takes another's
    // place, and a lasting one outlives a long line. #1091: at their turn they are said as one line, not three starts
    // spaced out over the scene start, each of which can land on the next voiced line.
    [Fact]
    public void StatusLinesWaitingTogetherAreSaidAsOneLineAndOnlyALaterOneOfTheSameSourceReplacesOne()
    {
        policy.Announce(Line("Gallica: All right, let's go!", SpeechKind.Dialogue, interrupt: true));
        Speaking();
        policy.Announce(StatusLine.Of("Old Town", StatusLine.Area, lasting: true));
        policy.Announce(StatusLine.Of("Watersday", StatusLine.Date, lasting: true));
        policy.Announce(StatusLine.Of("Mission: Go.", StatusLine.Mission, lasting: true));
        policy.Announce(StatusLine.Of("Autosaving", StatusLine.Autosave));
        policy.Announce(StatusLine.Of("Forsaken Tower", StatusLine.Area, lasting: true));
        clock.Advance(StaleAfter());
        SpeechEnds();
        Speaking();
        SpeechEnds();

        Assert.Equal(["Gallica: All right, let's go!", "Forsaken Tower. Watersday. Mission: Go."], Said());
        Assert.False(speech.Said[1].Interrupt);
        Assert.Equal(0, policy.Waiting);
    }

    // #1091: a fold takes only the status lines; a line of another kind waiting between them keeps its turn after it.
    [Fact]
    public void AFoldTakesOnlyStatusLinesAndTheOthersFollowIt()
    {
        policy.Announce(Line("Gallica: All right, let's go!", SpeechKind.Dialogue, interrupt: true));
        Speaking();
        policy.Announce(StatusLine.Of("Old Town", StatusLine.Area, lasting: true));
        policy.Announce(Line("Press F1 for help.", SpeechKind.Help));
        policy.Announce(StatusLine.Of("Autosaving", StatusLine.Autosave));
        SpeechEnds();
        Speaking();
        SpeechEnds();

        Assert.Equal(["Gallica: All right, let's go!", "Old Town. Autosaving", "Press F1 for help."], Said());
    }

    // #1091: a fold never jumps a kept set's line (#1450) waiting between two status lines.
    [Fact]
    public void AFoldStopsAtAKeptSetsLine()
    {
        var results = new SpeechSet("results") { Kept = true };
        policy.Announce(Line("Victory", SpeechKind.BattleEvent) with { Set = results });
        Speaking();
        policy.Announce(Line("100 EXP", SpeechKind.BattleEvent) with { Set = results });
        policy.Announce(StatusLine.Of("Old Town", StatusLine.Area, lasting: true));
        policy.Announce(Line("50 Reeve", SpeechKind.BattleEvent) with { Set = results });
        policy.Announce(StatusLine.Of("Autosaving", StatusLine.Autosave));
        for (var i = 0; i < 4; i++)
        {
            SpeechEnds();
            Speaking();
        }

        Assert.Equal(["Victory", "100 EXP", "Old Town", "50 Reeve", "Autosaving"], Said());
    }

    // #1091: a status line too stale to say is dropped, not folded in.
    [Fact]
    public void AStaleStatusLineIsNotFoldedIn()
    {
        policy.Announce(Line("Gallica: All right, let's go!", SpeechKind.Dialogue, interrupt: true));
        Speaking();
        policy.Announce(StatusLine.Of("Old Town", StatusLine.Area, lasting: true));
        policy.Announce(StatusLine.Of("Autosaving", StatusLine.Autosave));
        clock.Advance(StaleAfter());
        SpeechEnds();

        Assert.Equal(["Gallica: All right, let's go!", "Old Town"], Said());
    }

    private static TimeSpan StaleAfter() => SpeechPolicy.StaleAfter + TimeSpan.FromSeconds(1);

    [Fact]
    public void WhileOffEveryLineIsPassedOnUnchanged()
    {
        on = false;
        Speaking();
        Announcement[] lines =
        [
            Line("Door, in reach", SpeechKind.Callout, interrupt: true),
            Line("Door, in reach", SpeechKind.Callout, interrupt: true),
            Line("Select a language.", SpeechKind.Help),
            Line("Sword Foe", SpeechKind.Target),
            Line("Voice, 4 of 6", SpeechKind.Navigation, interrupt: true),
            Line("Ambushed", SpeechKind.Urgent),
        ];

        foreach (var line in lines)
        {
            policy.Announce(line);
        }
        clock.Advance(SpeechPolicy.StaleAfter * 2);
        SpeechEnds();

        Assert.Equal(lines, speech.Said);
        Assert.Equal(0, policy.Waiting);
    }

    [Fact]
    public void ALineWithNoKindIsPassedOnUnchanged()
    {
        Speaking();
        var line = new Announcement("Loaded", Interrupt: true);

        policy.Announce(line);
        policy.Announce(line);

        Assert.Equal([line, line], speech.Said);
    }

    [Fact]
    public void AnInterruptKindCutsTheSpeechEvenWhenItsCallQueues()
    {
        Speaking();

        policy.Announce(Line("Items, Potion, 1 of 3", SpeechKind.Navigation, interrupt: true));

        Assert.Equal(["Items, Potion, 1 of 3"], Said());
        Assert.True(speech.Said[0].Interrupt);
    }

    [Fact]
    public void TheNextOfASetFollowsItsFirstLine()
    {
        policy.Announce(Line("Plaza", SpeechKind.Key, interrupt: true));
        Speaking();

        policy.Announce(Line("Camera looking down", SpeechKind.Key));

        Assert.Equal(["Plaza", "Camera looking down"], Said());
        Assert.False(speech.Said[1].Interrupt);
    }

    [Fact]
    public void AQueueKindWaitsForTheSpeechThoughItsCallInterrupts()
    {
        Speaking();

        policy.Announce(Line("Door, in reach", SpeechKind.Callout, interrupt: true));
        Assert.Empty(Said());

        SpeechEnds();

        Assert.Equal(["Door, in reach"], Said());
        Assert.False(speech.Said[0].Interrupt);
    }

    [Fact]
    public void AQueueKindWhileNothingSpeaksIsSaidAtOnceQueued()
    {
        policy.Announce(Line("Autosaving", SpeechKind.Notice, interrupt: true));

        Assert.Equal(["Autosaving"], Said());
        Assert.False(speech.Said[0].Interrupt);
    }

    [Fact]
    public void QueuedLinesAreSaidFirstInFirstOutOnePerTurn()
    {
        Speaking();
        policy.Announce(Line("Autosaving", SpeechKind.Notice));
        policy.Announce(Line("Door, in reach", SpeechKind.Callout));
        policy.Announce(Line("Got Potion", SpeechKind.Popup));

        SpeechEnds();
        Assert.Equal(["Autosaving"], Said());
        Speaking();
        SpeechEnds();
        Assert.Equal(["Autosaving", "Door, in reach"], Said());
        Speaking();
        SpeechEnds();

        Assert.Equal(["Autosaving", "Door, in reach", "Got Potion"], Said());
    }

    [Fact]
    public void ANewerLineReplacesAWaitingOneOfItsKindInItsPlace()
    {
        Speaking();
        policy.Announce(Line("Sword Foe", SpeechKind.Target));
        policy.Announce(Line("Autosaving", SpeechKind.Notice));
        policy.Announce(Line("Bow Foe", SpeechKind.Target));
        Assert.Equal(2, policy.Waiting);

        SpeechEnds();
        Speaking();
        SpeechEnds();

        Assert.Equal(["Bow Foe", "Autosaving"], Said());
    }

    [Fact]
    public void ASetOfThreeLinesOfOneKindAllSpeaks()
    {
        var results = new SpeechSet("results");
        Speaking();
        foreach (var text in new[] { "Victory", "Gained 120 money", "Spoils: Potion" })
        {
            policy.Announce(Line(text, SpeechKind.BattleEvent) with { Set = results });
        }
        Assert.Equal(3, policy.Waiting);

        for (var turn = 0; turn < 3; turn++)
        {
            SpeechEnds();
            Speaking();
        }

        Assert.Equal(["Victory", "Gained 120 money", "Spoils: Potion"], Said());
    }

    [Fact]
    public void ALaterSetOfTheSameSourceReplacesAWaitingOneInItsPlace()
    {
        Speaking();
        var first = new SpeechSet("reload");
        policy.Announce(Line("Voice volume: 40.", SpeechKind.Notice) with { Set = first });
        policy.Announce(Line("Keys changed.", SpeechKind.Notice) with { Set = first });
        policy.Announce(Line("Door, in reach", SpeechKind.Callout));
        var later = new SpeechSet("reload");
        policy.Announce(Line("Voice volume: 60.", SpeechKind.Notice) with { Set = later });
        policy.Announce(Line("Sound cues: off.", SpeechKind.Notice) with { Set = later });

        for (var turn = 0; turn < 3; turn++)
        {
            SpeechEnds();
            Speaking();
        }

        // The later set's first line takes the earlier set's place; its next waits its turn.
        Assert.Equal(["Voice volume: 60.", "Door, in reach", "Sound cues: off."], Said());
    }

    [Fact]
    public void ASetsLaterLineWaitsBehindALineQueuedBeforeIt()
    {
        Speaking();
        var hits = new SpeechSet("hits");
        policy.Announce(Line("Enemy, 10", SpeechKind.BattleEvent) with { Set = hits });
        policy.Announce(Line("Door, in reach", SpeechKind.Callout));
        policy.Announce(Line("Enemy, 12", SpeechKind.BattleEvent) with { Set = hits });

        for (var turn = 0; turn < 3; turn++)
        {
            SpeechEnds();
            Speaking();
        }

        Assert.Equal(["Enemy, 10", "Door, in reach", "Enemy, 12"], Said());
    }

    [Fact]
    public void NeitherALoneLineNorAnotherSourcesSetReplacesASet()
    {
        Speaking();
        policy.Announce(Line("Victory", SpeechKind.BattleEvent) with { Set = new SpeechSet("results") });
        policy.Announce(Line("Leon, 34", SpeechKind.BattleEvent) with { Set = new SpeechSet("hits") });
        policy.Announce(Line("Enemy turn", SpeechKind.BattleEvent));
        policy.Announce(Line("Your turn, 4 actions", SpeechKind.BattleEvent));

        for (var turn = 0; turn < 3; turn++)
        {
            SpeechEnds();
            Speaking();
        }

        Assert.Equal(["Victory", "Leon, 34", "Your turn, 4 actions"], Said());
    }

    [Fact]
    public void ALineDroppedUnsaidIsToldSoAndASaidOneIsNot()
    {
        var dropped = new List<string>();
        Announcement Told(string text, SpeechKind kind) =>
            Line(text, kind) with { OnDropped = () => dropped.Add(text) };
        Speaking();
        policy.Announce(Told("Press F1 for help.", SpeechKind.Help));
        policy.Announce(Told("Door, in reach", SpeechKind.Callout));
        policy.Announce(Told("Stairs, in reach", SpeechKind.Callout));
        policy.Announce(Line("Subtitles, on, 5 of 6", SpeechKind.Navigation, interrupt: true));
        Assert.Equal(["Door, in reach", "Press F1 for help."], dropped); // Replaced, then dropped by the focus move.

        policy.Announce(Told("Autosaving", SpeechKind.Notice));
        clock.Advance(SpeechPolicy.StaleAfter);
        SpeechEnds();
        Assert.Equal(["Door, in reach", "Press F1 for help.", "Stairs, in reach", "Autosaving"], dropped); // Stale.

        policy.Announce(Told("Chest, in reach", SpeechKind.Callout));
        Speaking();
        policy.Announce(Told("Gate, in reach", SpeechKind.Notice));
        policy.Clear();
        Assert.Equal("Gate, in reach", dropped[^1]);
        Assert.DoesNotContain("Chest, in reach", dropped);
    }

    [Fact]
    public void ANewerLineNeverReplacesTheOneSpeaking()
    {
        policy.Announce(Line("Sword Foe", SpeechKind.Target));
        Speaking();

        policy.Announce(Line("Bow Foe", SpeechKind.Target));
        SpeechEnds();

        Assert.Equal(["Sword Foe", "Bow Foe"], Said());
    }

    // #1699, by ear 2026-12-05: the next turn's target line waited behind the turn's battle lines and was dropped stale.
    // Only the latest target line waits, so it is never out of date.
    [Fact]
    public void AWaitingTargetLineNeverGoesStale()
    {
        Speaking();
        policy.Announce(Line("Sword Foe, 1 of 3", SpeechKind.Target, interrupt: true));
        clock.Advance(StaleAfter());
        SpeechEnds();

        Assert.Equal(["Sword Foe, 1 of 3"], Said());
    }

    // #1448, by ear 2026-12-03: target lines waited behind each other, so the mod said Sword while the cursor was on
    // Spear. A target move is the player's own, and only the current target matters.
    [Fact]
    public void ATargetMoveCutsTheTargetLineBeingSaidAndDropsAWaitingOne()
    {
        policy.Announce(Line("Spear Foe, 2 of 3", SpeechKind.Target, interrupt: true));
        Speaking();
        policy.Announce(Line("Bow Foe, 3 of 3", SpeechKind.Target, interrupt: true));
        policy.Announce(Line("Sword Foe, 1 of 3", SpeechKind.Target, interrupt: true));
        SpeechEnds();

        Assert.Equal(["Spear Foe, 2 of 3", "Bow Foe, 3 of 3", "Sword Foe, 1 of 3"], Said());
        Assert.All(speech.Said.Skip(1), said => Assert.True(said.Interrupt));
        Assert.Equal(0, policy.Waiting);
    }

    [Fact]
    public void ATargetMoveStillWaitsBehindAnyOtherLine()
    {
        policy.Announce(Line("516, 522", SpeechKind.BattleEvent));
        Speaking();
        policy.Announce(Line("Bow Foe, 3 of 3", SpeechKind.Target, interrupt: true));
        Assert.Equal(["516, 522"], Said());
        SpeechEnds();

        Assert.Equal(["516, 522", "Bow Foe, 3 of 3"], Said());
        Assert.False(speech.Said[1].Interrupt);
    }

    [Fact]
    public void ALineOlderThanFiveSecondsAtItsTurnIsDropped()
    {
        Speaking();
        policy.Announce(Line("Door, in reach", SpeechKind.Callout));
        policy.Announce(Line("Autosaving", SpeechKind.Notice));

        clock.Advance(SpeechPolicy.StaleAfter);
        SpeechEnds();

        Assert.Empty(Said());
        Assert.Equal(0, policy.Waiting);
    }

    [Fact]
    public void ALineAtItsTurnWithinFiveSecondsIsSaid()
    {
        Speaking();
        policy.Announce(Line("Door, in reach", SpeechKind.Callout));

        clock.Advance(SpeechPolicy.StaleAfter - PacedBackend.Settle - TimeSpan.FromMilliseconds(1));
        SpeechEnds();

        Assert.Equal(["Door, in reach"], Said());
    }

    [Fact]
    public void UrgentLinesAndBattleResultsNeverGoStale()
    {
        policy.Announce(Line("Gallica: Look out.", SpeechKind.Dialogue, interrupt: true));
        Speaking();
        policy.Announce(Line("Gained 120 money", SpeechKind.BattleEvent, lasting: true));
        policy.Announce(Line("Ambushed", SpeechKind.Urgent));

        clock.Advance(SpeechPolicy.StaleAfter * 3);
        SpeechEnds();
        Speaking();
        SpeechEnds();

        Assert.Equal(["Gallica: Look out.", "Ambushed", "Gained 120 money"], Said());
    }

    [Fact]
    public void AFocusMoveDropsWaitingHelpButKeepsTheRest()
    {
        Speaking();
        policy.Announce(Line("Select an audio language.", SpeechKind.Help));
        policy.Announce(Line("Autosaving", SpeechKind.Notice));

        policy.Announce(Line("Subtitles, on, 5 of 6", SpeechKind.Navigation, interrupt: true));
        SpeechEnds();

        Assert.Equal(["Subtitles, on, 5 of 6", "Autosaving"], Said());
    }

    [Fact]
    public void AKeyKeepsWaitingHelp()
    {
        Speaking();
        policy.Announce(Line("Select an audio language.", SpeechKind.Help));

        policy.Announce(Line("Voice, English", SpeechKind.Key, interrupt: true));
        SpeechEnds();

        Assert.Equal(["Voice, English", "Select an audio language."], Said());
    }

    [Fact]
    public void ADialogueLineCutsOnlyTheCurrentLineAndTheQueueSurvives()
    {
        Speaking();
        policy.Announce(Line("Door, in reach", SpeechKind.Callout));

        policy.Announce(Line("Gallica: This way.", SpeechKind.Dialogue, interrupt: true));
        Assert.True(speech.Said[^1].Interrupt);
        SpeechEnds();

        Assert.Equal(["Gallica: This way.", "Door, in reach"], Said());
    }

    [Fact]
    public void AnUrgentLineCutsAnythingButDialogue()
    {
        policy.Announce(Line("Items, Potion, 1 of 3", SpeechKind.Navigation, interrupt: true));
        Speaking();

        policy.Announce(Line("Goblin noticed you", SpeechKind.Urgent));

        Assert.Equal(["Items, Potion, 1 of 3", "Goblin noticed you"], Said());
        Assert.True(speech.Said[1].Interrupt);
    }

    [Fact]
    public void AnUrgentLineWaitsFirstBehindADialogueLine()
    {
        policy.Announce(Line("Gallica: This way.", SpeechKind.Dialogue, interrupt: true));
        Speaking();
        policy.Announce(Line("Door, in reach", SpeechKind.Callout));

        policy.Announce(Line("Goblin noticed you", SpeechKind.Urgent));
        Assert.Single(speech.Said);
        SpeechEnds();

        Assert.Equal(["Gallica: This way.", "Goblin noticed you"], Said());
        Assert.False(speech.Said[1].Interrupt);
    }

    [Fact]
    public void AnUrgentLineBehindDialogueThatCantTellIsSaidQueued()
    {
        policy.Announce(Line("Gallica: This way.", SpeechKind.Dialogue, interrupt: true));
        progress.Speaking = null;

        policy.Announce(Line("Goblin noticed you", SpeechKind.Urgent));

        Assert.Equal(["Gallica: This way.", "Goblin noticed you"], Said());
        Assert.False(speech.Said[1].Interrupt);
    }

    [Fact]
    public void AnExactRepeatWithinTwoSecondsIsDropped()
    {
        policy.Announce(Line("Person, in reach", SpeechKind.Callout));
        clock.Advance(SpeechPolicy.RepeatWindow - TimeSpan.FromMilliseconds(1));

        policy.Announce(Line("Person, in reach", SpeechKind.Callout));
        policy.Announce(Line("1, total 200 money", SpeechKind.Navigation, interrupt: true));
        policy.Announce(Line("1, total 200 money", SpeechKind.Navigation, interrupt: true));

        Assert.Equal(["Person, in reach", "1, total 200 money"], Said());
    }

    [Fact]
    public void ARepeatAfterTwoSecondsIsSaid()
    {
        policy.Announce(Line("Person, in reach", SpeechKind.Callout));
        clock.Advance(SpeechPolicy.RepeatWindow);

        policy.Announce(Line("Person, in reach", SpeechKind.Callout));

        Assert.Equal(["Person, in reach", "Person, in reach"], Said());
    }

    [Fact]
    public void ALastingBattleEventSkipsTheRepeatFilter()
    {
        // #1449: two enemies' same attack for the same number are two actions, each never dropped.
        policy.Announce(Line("Attack: Strohl 18", SpeechKind.BattleEvent, lasting: true));
        policy.Announce(Line("Attack: Strohl 18", SpeechKind.BattleEvent, lasting: true));
        SpeechEnds();

        Assert.Equal(["Attack: Strohl 18", "Attack: Strohl 18"], Said());
    }

    [Theory]
    [InlineData(SpeechKind.BattleEvent, false)]
    [InlineData(SpeechKind.Status, true)]
    public void OtherRepeatsAreStillDropped(SpeechKind kind, bool lasting)
    {
        policy.Announce(Line("Grand Trad", kind, lasting: lasting));
        policy.Announce(Line("Grand Trad", kind, lasting: lasting));

        Assert.Equal(["Grand Trad"], Said());
    }

    [Theory]
    [InlineData(SpeechKind.Key)]
    [InlineData(SpeechKind.Dialogue)]
    public void KeysAndDialogueSkipTheRepeatFilter(SpeechKind kind)
    {
        policy.Announce(Line("No more details", kind, interrupt: true));
        policy.Announce(Line("No more details", kind, interrupt: true));

        Assert.Equal(["No more details", "No more details"], Said());
    }

    [Fact]
    public void WhenTheSpeechCantTellAQueuedLineIsSaidAtOnceQueued()
    {
        progress.Speaking = null;

        policy.Announce(Line("Door, in reach", SpeechKind.Callout, interrupt: true));

        Assert.Equal(["Door, in reach"], Said());
        Assert.False(speech.Said[0].Interrupt);
    }

    [Fact]
    public void ClearDropsTheWaitingLines()
    {
        Speaking();
        policy.Announce(Line("Door, in reach", SpeechKind.Callout));

        policy.Clear();
        SpeechEnds();

        Assert.Empty(Said());
    }

    // #1450: the results line, a kept set's, is not cut by the player's own move; the move waits for it.
    private static Announcement Results() =>
        new("Gained 119 experience", Interrupt: false)
        {
            Kind = SpeechKind.BattleEvent,
            Lasting = true,
            Set = new SpeechSet("results") { Kept = true },
        };

    [Fact]
    public void AMoveWaitsForAKeptSetsLineRatherThanCuttingIt()
    {
        policy.Announce(Results());
        Speaking();
        policy.Announce(Line("Items, 2 of 6", SpeechKind.Navigation, interrupt: true));

        Assert.Equal(["Gained 119 experience"], Said());
        SpeechEnds();
        Assert.Equal(["Gained 119 experience", "Items, 2 of 6"], Said());
        Assert.False(speech.Said[^1].Interrupt);
    }

    [Fact]
    public void OnlyTheLastMoveWaitsForAKeptLineAndItsNextLineFollowsIt()
    {
        policy.Announce(Results());
        Speaking();
        policy.Announce(Line("Items, 2 of 6", SpeechKind.Navigation, interrupt: true));
        policy.Announce(Line("Skills, 3 of 6", SpeechKind.Navigation, interrupt: true));
        policy.Announce(Line("Tilted left", SpeechKind.Navigation));
        SpeechEnds();
        SpeechEnds();

        Assert.Equal(["Gained 119 experience", "Skills, 3 of 6", "Tilted left"], Said());
    }

    [Fact]
    public void ALineOfAnUnkeptSetIsCutByAMoveAsBefore()
    {
        policy.Announce(Line("Gained 119 experience", SpeechKind.BattleEvent, lasting: true) with
        {
            Set = new SpeechSet("results"),
        });
        Speaking();
        policy.Announce(Line("Items, 2 of 6", SpeechKind.Navigation, interrupt: true));

        Assert.Equal(["Gained 119 experience", "Items, 2 of 6"], Said());
        Assert.True(speech.Said[^1].Interrupt);
    }

    [Theory]
    [InlineData(SpeechKind.Urgent)]
    [InlineData(SpeechKind.Dialogue)]
    public void AnUrgentOrDialogueLineStillCutsAKeptLine(SpeechKind kind)
    {
        policy.Announce(Results());
        Speaking();
        policy.Announce(Line("Ambushed", kind, interrupt: true));

        Assert.Equal(["Gained 119 experience", "Ambushed"], Said());
        Assert.True(speech.Said[^1].Interrupt);
    }

    [Fact]
    public void AMoveHeldBehindAKeptLineIsDroppedByTheNextMoveOnceTheKeptLineIsCut()
    {
        // Review of #1450: an urgent line cut the results while a move was held; the next move made the held one stale.
        policy.Announce(Results());
        Speaking();
        policy.Announce(Line("Items, 2 of 6", SpeechKind.Navigation, interrupt: true));
        policy.Announce(Line("Ambushed", SpeechKind.Urgent));
        policy.Announce(Line("Skills, 3 of 6", SpeechKind.Navigation, interrupt: true));
        SpeechEnds();
        SpeechEnds();

        Assert.Equal(["Gained 119 experience", "Ambushed", "Skills, 3 of 6"], Said());
    }

    [Fact]
    public void AMoveAfterTheKeptLineEndedCutsAsBefore()
    {
        policy.Announce(Results());
        SpeechEnds();
        policy.Announce(Line("Items, 2 of 6", SpeechKind.Navigation, interrupt: true));

        Assert.Equal(["Gained 119 experience", "Items, 2 of 6"], Said());
        Assert.True(speech.Said[^1].Interrupt);
    }

    private sealed class Progress : ISpeechProgress
    {
        public bool? Speaking { get; set; }

        public long Cuts => 0;

        public bool? IsSpeaking() => Speaking;
    }
}
