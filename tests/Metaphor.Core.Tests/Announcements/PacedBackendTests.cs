using Metaphor.Core.Announcements;

namespace Metaphor.Core.Tests.Announcements;

/// <summary>Holding queued lines for a backend that replaces what it is saying, OneCore (#1327). The fake plays one line
/// at a time, as OneCore's single media player does: each line it is handed replaces the one playing.</summary>
[Trait("Category", "Unit")]
public sealed class PacedBackendTests : IDisposable
{
    private readonly ManualClock clock = new();
    private readonly OneLinePlayer player = new();
    private readonly PacedBackend paced;

    public PacedBackendTests() => paced = new PacedBackend(player, clock);

    public void Dispose() => paced.Dispose();

    /// <summary>The line playing ends, and the poll after it runs.</summary>
    private void FinishLine()
    {
        clock.Advance(PacedBackend.Settle);
        player.Speaking = false;
        clock.Tick();
    }

    [Fact]
    public void ABurstOfFiveQueuedLinesIsHeardAsFiveLinesInOrder()
    {
        string[] burst = ["Gained 1067 experience", "Strohl", "Heismay", "Eupha", "Basilio"];
        foreach (var line in burst)
        {
            Assert.Equal(0, paced.Output(line, interrupt: false));
            clock.Advance(TimeSpan.FromMilliseconds(15));
        }
        Assert.Equal(["Gained 1067 experience"], player.Heard);

        for (var i = 1; i < burst.Length; i++)
        {
            FinishLine();
        }

        Assert.Equal(burst, player.Heard);
        Assert.Equal(burst, player.Played);
        Assert.All(player.Calls, call => Assert.False(call.Interrupt));
    }

    [Fact]
    public void AnInterruptingLineThenAQueuedLineFourMillisecondsLaterAreBothHeard()
    {
        paced.Output("Normal, 3 of 5", interrupt: true);
        clock.Advance(TimeSpan.FromMilliseconds(4));
        paced.Output("The standard difficulty", interrupt: false);
        Assert.Equal(["Normal, 3 of 5"], player.Heard);

        FinishLine();

        Assert.Equal(["Normal, 3 of 5", "The standard difficulty"], player.Heard);
        Assert.Equal(["Normal, 3 of 5", "The standard difficulty"], player.Played);
    }

    [Fact]
    public void AnInterruptingLineStillCutsTheLinePlayingAndDropsTheLinesHeldBeforeIt()
    {
        paced.Output("first", interrupt: false);
        paced.Output("held", interrupt: false);

        paced.Output("cut in", interrupt: true);
        FinishLine();
        FinishLine();

        Assert.Equal(["first", "cut in"], player.Heard);
        Assert.Equal(("cut in", true), player.Calls[^1]);
        Assert.Equal(["cut in"], player.Played);
    }

    [Fact]
    public void ANotSpeakingAnswerRightAfterALineStartsDoesNotReleaseTheNext()
    {
        paced.Output("first", interrupt: false);
        paced.Output("second", interrupt: false);

        player.Speaking = false; // a transient state as the player opens its source
        clock.Advance(PacedBackend.Settle - TimeSpan.FromMilliseconds(1));
        clock.Tick();
        Assert.Equal(["first"], player.Heard);

        clock.Advance(TimeSpan.FromMilliseconds(1));
        clock.Tick();
        Assert.Equal(["first", "second"], player.Heard);
    }

    [Fact]
    public void AHeldLineGoesOutOnceTheLineBeforeItHasHadItsLongestTimeEvenIfTheBackendStillSaysSpeaking()
    {
        paced.Output("first", interrupt: false);
        paced.Output("second", interrupt: false);

        clock.Advance(PacedBackend.LongestTime("first") - TimeSpan.FromMilliseconds(1));
        clock.Tick();
        Assert.Equal(["first"], player.Heard);

        clock.Advance(TimeSpan.FromMilliseconds(1));
        clock.Tick();
        Assert.Equal(["first", "second"], player.Heard);
    }

    [Fact]
    public void AStopCutsTheLineAndDropsTheHeldOnes()
    {
        paced.Output("first", interrupt: false);
        paced.Output("held", interrupt: false);

        paced.StopSpeaking();
        FinishLine();

        Assert.Equal(1, player.Stops);
        Assert.Equal(["first"], player.Heard);
        Assert.False(clock.AnyRunning);
    }

    [Fact]
    public void ItIsSpeakingWhileALineIsHeldAndTheBackendsAnswerOtherwise()
    {
        Assert.False(paced.IsSpeaking());
        paced.Output("first", interrupt: false);
        paced.Output("held", interrupt: false);
        player.Speaking = false;
        Assert.True(paced.IsSpeaking());

        FinishLine();
        player.Speaking = false;
        Assert.False(paced.IsSpeaking());
        Assert.Null(new PacedBackend(new OneLinePlayer { CanTell = false }, clock).IsSpeaking());
    }

    [Fact]
    public void ABackendThatCannotTellIsNotHeld()
    {
        var blind = new OneLinePlayer { CanTell = false };
        using var unpaced = new PacedBackend(blind, clock);

        unpaced.Output("one", interrupt: false);
        unpaced.Output("two", interrupt: false);

        Assert.Equal(["one", "two"], blind.Heard);
    }

    [Fact]
    public void SpeakIsHeldLikeOutputAndDroppingTheHeldLinesLeavesTheLinePlaying()
    {
        paced.Speak("first", interrupt: false);
        paced.Speak("held", interrupt: false);

        paced.DropHeld();
        FinishLine();

        Assert.Equal(["first"], player.Heard);
        Assert.Equal(0, player.Stops);
        Assert.Equal(["first"], player.Played);
    }

    // #1331: the move's notice was cut by the failed line said after it, and by the player's next press.
    [Fact]
    public void AKeptLineIsHeardWholeThroughInterruptsAndStopsAndOnlyTheLatestLineFollowsIt()
    {
        paced.Output("Speech moved to the Windows voice", interrupt: false);
        paced.KeepPlaying();

        paced.Output("Menu, Equipment, 3 of 9", interrupt: true);
        paced.StopSpeaking();
        paced.Output("Party, 4 of 9", interrupt: true);
        paced.Output("Follower, 5 of 9", interrupt: true);
        FinishLine();
        paced.Output("Skills, 6 of 9", interrupt: true);

        Assert.Equal(0, player.Stops);
        Assert.Equal(["Speech moved to the Windows voice", "Follower, 5 of 9", "Skills, 6 of 9"], player.Heard);
        Assert.Equal(["Speech moved to the Windows voice", "Skills, 6 of 9"], player.Played);
    }

    [Fact]
    public void AKeptLineIsStoppedByDroppingTheHeldLinesThenStopping()
    {
        paced.Output("Speech moved to the Windows voice", interrupt: false);
        paced.KeepPlaying();

        paced.DropHeld();
        paced.StopSpeaking();

        Assert.Equal(1, player.Stops);
    }

    [Fact]
    public void AHeldOutputTheBackendDoesNotImplementIsSpokenInstead()
    {
        paced.Output("first", interrupt: false);
        paced.Output("second", interrupt: false);
        player.OutputStatus = OutputRoute.NotImplemented;

        FinishLine();

        Assert.Equal(["first", "second"], player.Played);
    }

    [Fact]
    public void OnlyOneCoreIsPaced()
    {
        using var oneCore = new OneLinePlayer();
        using var sapi = new OneLinePlayer { Name = "SAPI" };

        Assert.IsType<PacedBackend>(PacedBackend.ForReplacing(oneCore, clock));
        Assert.Same(sapi, PacedBackend.ForReplacing(sapi, clock));
        Assert.Null(PacedBackend.ForReplacing(null, clock));
    }

    [Fact]
    public void DisposingStopsThePollAndReleasesTheBackend()
    {
        paced.Output("first", interrupt: false);
        paced.Output("held", interrupt: false);

        paced.Dispose();
        FinishLine();

        Assert.True(player.Disposed);
        Assert.False(clock.AnyRunning);
        Assert.Equal(["first"], player.Heard);
    }

    [Fact]
    public void AHeldLineThatCouldNotTakeItsTurnGoesOutOnTheNextPoll()
    {
        paced.Output("first", interrupt: false);
        paced.Output("second", interrupt: false);
        paced.Output("third", interrupt: false);

        player.OutputStatus = OneCallAtATime.Busy; // A probe is in the library (#1334).
        FinishLine();
        player.OutputStatus = null;
        FinishLine();
        FinishLine();

        Assert.Equal(["first", "second", "third"], player.Heard);
    }

    /// <summary>OneCore as Prism drives it: one line at a time, each new line replacing the one playing.</summary>
    private sealed class OneLinePlayer : ISpeechBackend
    {
        public string Name { get; init; } = "OneCore";
        public bool CanTell { get; init; } = true;
        public bool Speaking { get; set; }
        public int? OutputStatus { get; set; }
        public int Stops { get; private set; }
        public bool Disposed { get; private set; }

        /// <summary>Every line handed over, in order.</summary>
        public List<string> Heard { get; } = [];

        /// <summary>Every call, with its interrupt flag.</summary>
        public List<(string Text, bool Interrupt)> Calls { get; } = [];

        /// <summary>Lines that played to their end: each line handed over while another plays cuts that one.</summary>
        public List<string> Played
        {
            get
            {
                var played = new List<string>();
                for (var i = 0; i < Heard.Count; i++)
                {
                    if (i == Heard.Count - 1 || finished.Contains(i))
                    {
                        played.Add(Heard[i]);
                    }
                }
                return played;
            }
        }

        private readonly HashSet<int> finished = [];
        private bool playing;

        public int Output(string text, bool interrupt) => OutputStatus ?? Speak(text, interrupt);

        public int Speak(string text, bool interrupt)
        {
            if (playing && Speaking == false && Heard.Count > 0)
            {
                finished.Add(Heard.Count - 1);
            }
            Heard.Add(text);
            Calls.Add((text, interrupt));
            playing = true;
            Speaking = true;
            return 0;
        }

        public int StopSpeaking()
        {
            Stops++;
            playing = false;
            Speaking = false;
            return 0;
        }

        public bool? IsSpeaking() => CanTell ? Speaking : null;

        public void Dispose() => Disposed = true;
    }
}
