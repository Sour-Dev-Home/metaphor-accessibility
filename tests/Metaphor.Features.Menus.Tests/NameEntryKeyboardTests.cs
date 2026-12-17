using Metaphor.Core.Announcements;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The on-screen keyboard for name entry on a pad (#870, maintainer's decisions of 2026-12-04): a pad press on
/// the typing step opens it on the ready name, the D-pad walks a QWERTY grid without wrapping, A types, B deletes and
/// says "Empty" on nothing, Y toggles capitals, X or R3 reads back, Start finishes with Enter. A made-up box stands in for the game's: each posted character lands in it as the game's
/// handler would.</summary>
[Trait("Category", "Unit")]
public sealed class NameEntryKeyboardTests
{
    private const int Up = 0x0010;
    private const int Down = 0x0040;
    private const int Left = 0x0080;
    private const int Right = 0x0020;
    private const int A = 0x4000;
    private const int B = 0x2000;
    private const int X = 0x8000;
    private const int Y = 0x1000;
    private const int Start = 0x0008;
    private const int RightThumb = 0x0004;

    private readonly FakeScreen screen = new();
    private readonly RecordingAnnouncer announcer = new();
    private readonly List<char> posted = [];
    private readonly NameEntryKeyboard keyboard;
    private bool blocked;

    public NameEntryKeyboardTests()
    {
        keyboard = new NameEntryKeyboard(screen, Post, announcer, () => blocked);
    }

    private bool Post(char character)
    {
        if (!screen.Typing)
        {
            return false;
        }
        posted.Add(character);
        screen.Text = character switch
        {
            '\b' => screen.Text[..^1],
            '\r' => screen.Text,
            _ => screen.Text + character,
        };
        return true;
    }

    // One press: the button down on one read, let go on the next. Returns what the game got on the down read.
    private int Press(int button)
    {
        var handed = keyboard.Pad(0, button, made: true);
        keyboard.Pad(0, 0, made: true);
        return handed;
    }

    private void Open()
    {
        Press(A);
        seen = announcer.Said.Count;
    }

    private int seen;

    private string Last => announcer.Said[^1].Text;

    private void Moves(params int[] buttons)
    {
        foreach (var button in buttons)
        {
            Press(button);
        }
    }

    [Fact]
    public void APadPressOnTheTypingStepOpensItOnTheReadyNameAndDoesNothingElse()
    {
        var handed = Press(Down);

        Assert.Equal(0, handed);
        Assert.Equal([new Announcement(NameEntryKeyboard.OpeningFor(playerName: true), Interrupt: true)], announcer.Said);
        Assert.Contains("Ready name, Alex", NameEntryKeyboard.OpeningFor(playerName: true), StringComparison.Ordinal);
        Assert.Empty(posted);
    }

    [Fact]
    public void TheOpeningSaysEachKeyAsItsOwnSentenceAndNamesTheMenuButton()
    {
        Assert.Equal(
            "On-screen keyboard. Ready name, Alex. Press A to use it. " +
            "D-pad moves. A types. B deletes. Y capitals. X reads. Menu finishes.",
            NameEntryKeyboard.OpeningFor(playerName: true));
        Assert.DoesNotContain("Start", NameEntryKeyboard.OpeningFor(playerName: false), StringComparison.Ordinal);
    }

    [Fact]
    public void AtTheProtagonistsPromptTheOpeningNamesWill()
    {
        screen.Player = false;

        Press(Down);

        Assert.Contains("Ready name, Will", Last, StringComparison.Ordinal);
        Assert.DoesNotContain("Alex", Last, StringComparison.Ordinal);
    }

    [Fact]
    public void AtTheProtagonistsPromptTheReadyNameKeySaysWill()
    {
        screen.Player = false;
        Open();

        Moves(Left);
        Moves(Up, Up, Up);

        Assert.Equal("Ready name, Will", Last);
    }

    [Fact]
    public void AtTheProtagonistsPromptAOnTheReadyNameSendsWill()
    {
        screen.Player = false;
        Open();
        screen.Text = "Zz";

        Press(A);

        Assert.Equal(['\b', '\b', 'W', 'i', 'l', 'l', '\r'], posted);
        Assert.Equal(new Announcement("Will. " + screen.PadConfirmHint(), Interrupt: true, Private: true),
            announcer.Said[^1]);
    }

    [Fact]
    public void WhileOpenTheGameGetsNoPadButtons()
    {
        Open();

        Assert.Equal(0, keyboard.Pad(0, Left | Y, made: true));
    }

    [Fact]
    public void ItNeverOpensOffTheTypingStep()
    {
        screen.Typing = false;

        Assert.Equal(A, Press(A));
        Assert.Equal(Start, Press(Start));
        Assert.Empty(announcer.Said);
        Assert.Empty(posted);
    }

    [Fact]
    public void DownFromTheReadyNameSaysTheKeyAndItsRow()
    {
        Open();
        screen.Text = "Wi";

        Moves(Down, Down);

        Assert.Equal("q, row 2", Last);
        Moves(Down);
        Assert.Equal("a, row 3", Last);
    }

    [Fact]
    public void AcrossSaysTheKeyAndItsPlaceInTheRow()
    {
        Open();
        screen.Text = "Wi";

        Moves(Down, Down, Right);

        Assert.Equal("w, 2 of 10", Last);
    }

    [Fact]
    public void EdgesDontWrapAndSayTheSameKeyAgain()
    {
        Open();
        screen.Text = "Wi";
        Moves(Down, Down);

        Moves(Left);
        Assert.Equal("q, 1 of 10", Last);
        Moves(Up, Up, Up);
        Assert.Equal("Ready name, Alex", Last);
        Moves(Down, Down, Down, Down, Down, Down, Down);
        Assert.Equal("Space, row 5", Last);
        Moves(Right, Right, Right, Right);
        Assert.Equal("Done, 4 of 4", Last);
    }

    [Fact]
    public void UpAndDownKeepThePartOfTheRow()
    {
        Open();
        screen.Text = "Wi";
        Moves(Down, Down);
        for (var i = 0; i < 9; i++)
        {
            Press(Right);
        }

        Moves(Down);
        Assert.Equal("l, row 3", Last);
        Moves(Down, Down);
        Assert.Equal("Done, row 5", Last);
    }

    [Fact]
    public void ATypesTheKeyAndTheFirstLetterIsACapital()
    {
        Open();
        Moves(Down, Down, Right);

        Press(A);
        Press(Right);
        Press(A);

        Assert.Equal("We", screen.Text);
    }

    [Fact]
    public void ALetterAfterASpaceIsACapital()
    {
        Open();
        screen.Text = "Al ";
        Moves(Down, Down);

        Assert.Equal("capital Q, row 2", Last);
        Press(A);
        Assert.Equal("Al Q", screen.Text);
    }

    [Fact]
    public void YTogglesCapitals()
    {
        Open();
        screen.Text = "a";
        Moves(Down, Down);

        Press(Y);
        Assert.Equal(NameEntryKeyboard.CapitalsOn, Last);
        Press(A);
        Press(Y);
        Assert.Equal(NameEntryKeyboard.CapitalsOff, Last);
        Press(A);

        Assert.Equal("aQq", screen.Text);
    }

    [Fact]
    public void BDeletesTheLastCharacter()
    {
        Open();
        screen.Text = "Wil";

        Press(B);

        Assert.Equal(['\b'], posted);
        Assert.Equal("Wi", screen.Text);
    }

    [Fact]
    public void BOnNothingSaysEmptyAndStaysOpen()
    {
        Open();

        var handed = Press(B);

        Assert.Equal(0, handed);
        Assert.Equal(NameEntryKeyboard.Empty, Last);
        Assert.Empty(posted);
        Moves(Down);
        Assert.Equal("1, row 1", Last);
    }

    [Theory]
    [InlineData(X)]
    [InlineData(RightThumb)]
    public void XOrR3ReadsBackTheNamePrivately(int button)
    {
        Open();
        screen.Text = "Wil";

        Press(button);

        Assert.Equal(new Announcement("Wil", Interrupt: true, Private: true), announcer.Said[^1]);
    }

    [Fact]
    public void AOnTheReadyNameTypesItAndFinishes()
    {
        Open();
        screen.Text = "Zz";

        Press(A);

        Assert.Equal(['\b', '\b', 'A', 'l', 'e', 'x', '\r'], posted);
        Assert.Equal(new Announcement("Alex. " + screen.PadConfirmHint(), Interrupt: true, Private: true),
            announcer.Said[^1]);
        Assert.Equal(B, Press(B));
    }

    [Fact]
    public void StartFinishesWithEnterThenClosesSoTheNextStartReachesTheGame()
    {
        Open();
        screen.Text = "Wil";

        Assert.Equal(0, keyboard.Pad(0, Start, made: true));
        Assert.Equal(0, keyboard.Pad(0, Start, made: true));
        keyboard.Pad(0, 0, made: true);

        Assert.Equal(['\r'], posted);
        // #1566: the confirm step's hints, both buttons the screen draws, as bound now (#1506).
        Assert.Equal("Y to change the name, Menu to confirm.", Last);
        Assert.Equal(Start, Press(Start));
    }

    [Fact]
    public void FinishingSaysTheScreensHintForTheButtonsBoundNow()
    {
        // #1506: the hint comes from the screen, which reads the live pad bindings.
        Open();
        screen.Text = "Wil";
        screen.Hint = "X to change the name, RB to confirm.";

        keyboard.Pad(0, Start, made: true);
        keyboard.Pad(0, 0, made: true);

        Assert.Equal("X to change the name, RB to confirm.", Last);
    }

    [Fact]
    public void StartOnNothingSaysEmptyAndSendsNothing()
    {
        Open();

        Press(Start);

        Assert.Equal(NameEntryKeyboard.Empty, Last);
        Assert.Empty(posted);
    }

    [Fact]
    public void AfterFinishingItOpensAgainWhenTheGameGoesBackToTyping()
    {
        Open();
        screen.Text = "Wil";
        Press(Start);
        screen.Typing = false;
        Assert.Equal(A, Press(A));

        screen.Typing = true;
        Press(A);

        Assert.Equal(NameEntryKeyboard.OpeningFor(playerName: true), Last);
    }

    [Fact]
    public void WhileTheSettingsMenuBlocksThePadItDoesNothing()
    {
        Open();
        blocked = true;

        Moves(Down, A, Start);

        Assert.Equal(seen, announcer.Said.Count);
        Assert.Empty(posted);
    }

    [Fact]
    public void LinesWithTheNameNeverReachATranscript()
    {
        var folder = Directory.CreateTempSubdirectory("name-entry-keyboard-").FullName;
        try
        {
            var transcript = new TranscriptAnnouncer(new RecordingAnnouncer(), folder, () => 0);
            var recorded = new NameEntryKeyboard(screen, Post, transcript, () => false);
            screen.Text = "Wil";
            foreach (var button in new[] { A, X, Start })
            {
                recorded.Pad(0, button, made: true);
                recorded.Pad(0, 0, made: true);
            }

            var written = File.ReadAllText(Path.Combine(folder, TranscriptAnnouncer.FileName));
            Assert.Contains(TranscriptAnnouncer.PrivateLine("Wil".Length), written, StringComparison.Ordinal);
            Assert.DoesNotContain("Wil", written, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // Through the input frame, after the read-back as the module orders them: R3 is the read-back's, and an A the
    // keyboard keeps never becomes #1106's Enter on the keyboard reads.
    [Fact]
    public void InTheInputFrameTheGameGetsNothingAndAKeptAIsNoEnter()
    {
        var readBacks = new RecordingAnnouncer();
        var readBack = new NameReadBack(() => screen.ReadBack(), readBacks,
            () => MenuBindings.From(Core.Settings.ModSettings.Defaults, 0, 0));
        var enter = new Core.Input.NameEntryEnter(() => true, () => true, () => 0);
        var frame = new Core.Input.InputFrame(new NoGame(), new Core.Menus.MenuScreens([]), [readBack, keyboard], null,
            null, null, typing: () => true, enter: enter);
        screen.Text = "Wil";

        Assert.Equal(0, frame.Pad(0, A, made: true).Buttons);
        frame.Pad(0, 0, made: true);
        Assert.Equal(0, frame.Pad(0, A, made: true).Buttons);
        Assert.False(frame.Keys([]).Enter);
        frame.Pad(0, 0, made: true);
        frame.Pad(0, RightThumb, made: true);

        Assert.Single(readBacks.Said);
        Assert.DoesNotContain(announcer.Said, line => line.Text == "Wil");
    }

    private sealed class NoGame : Core.Input.IGameInputState
    {
        public long? DialogueWindow() => null;

        public bool MenusOpen() => false;
    }

    private sealed class FakeScreen : INameEntryScreen
    {
        public bool OnScreenNow { get; set; } = true;

        public bool Typing { get; set; } = true;

        public string Text { get; set; } = "";

        public bool Player { get; set; } = true;

        bool INameEntryScreen.PlayerName() => Player;

        public bool OnScreen() => OnScreenNow;

        bool INameEntryScreen.Typing() => Typing;

        public string? LastName() => Text.Length == 0 ? null : Text;

        public string? ReadBack() => Text.Length == 0 ? NameEntrySpeech.EmptyName : Text;

        public string Hint { get; set; } = "Y to change the name, Menu to confirm.";

        public string PadConfirmHint() => Hint;
    }
}
