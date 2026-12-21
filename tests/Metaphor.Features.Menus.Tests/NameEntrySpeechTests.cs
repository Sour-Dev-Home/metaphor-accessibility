using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>A name entry screen (#585) speaks its title on arrival, then each character typed or deleted, privately; and
/// the game's refusal of a name when its window line shows (docs/findings/name-entry-static.md). Updates and compiled
/// files in, announcements out; made-up message text and names only.</summary>
[Trait("Category", "Unit")]
public sealed class NameEntrySpeechTests
{
    private const string SystemFile = "EN/message/system/System_Message.msg";
    private const string SystemSource =
        "@System_NameEntry_Error\n{\nNot that one.\n<WAIT>\n}\n\n" +
        "@System_NameEntry_01\n{\nName the <COLOR 0>hero<COLOR -1>.\n<WAIT>\n}\n\n" +
        "@System_NameEntry_07\n{\nName yourself.\n<WAIT>\n}";
    private const long Entry = 0x5000;

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly NameEntrySpeech speech;
    private long now = 1000;

    public NameEntrySpeechTests()
    {
        var library = new MessageLibrary();
        messages.ObserveFiles(library);
        speech = new NameEntrySpeech(library, announcer, new TextCleaner(TextCleanerRules.None), () => now);
        messages.ObserveShownLines(speech);
    }

    private void SystemFileCompiled() => messages.Compiled(new MessageFileCompiled(SystemFile, 6, SystemSource));

    private void Frame(string text, bool player = false, long entry = Entry, long after = 16)
    {
        now += after;
        speech.Observe(new NameEntryFrame(entry, player, text));
    }

    [Fact]
    public void TheTitleIsSpokenOnceOnArrival()
    {
        SystemFileCompiled();

        Frame("");
        Frame("");
        Frame("");

        Assert.Equal([new Announcement("Name the hero.", Interrupt: true)], announcer.Said);
    }

    [Fact]
    public void ThePlayersOwnNameEntryHasItsOwnTitle()
    {
        SystemFileCompiled();

        Frame("", player: true);

        Assert.Equal([new Announcement("Name yourself.", Interrupt: true)], announcer.Said);
    }

    [Fact]
    public void ANameTheGameFilledInIsSpokenAfterTheTitlePrivately()
    {
        SystemFileCompiled();

        Frame("Ada");

        Assert.Equal(
            [new Announcement("Name the hero.", Interrupt: true), new Announcement("Ada", Interrupt: false, Private: true)],
            announcer.Said);
    }

    [Fact]
    public void EachTypedCharacterAndDeletionIsSpokenPrivately()
    {
        SystemFileCompiled();
        Frame("");

        Frame("A");
        Frame("Al");
        Frame("Al ");
        Frame("Al");
        Frame("A");

        Assert.Equal(
            [
                new Announcement("A", Interrupt: true, Private: true),
                new Announcement("l", Interrupt: true, Private: true),
                new Announcement("space", Interrupt: true, Private: true),
                new Announcement("deleted space", Interrupt: true, Private: true),
                new Announcement("deleted l", Interrupt: true, Private: true),
            ],
            announcer.Said.Skip(1));
    }

    // #593, by ear: Backspace was silent. The game's array always holds 10 characters, the name padded with zeros, so a
    // deletion turns the last letter into a zero (dev log: chars=10 throughout).
    [Fact]
    public void ADeletionInTheZeroPaddedArrayIsSpoken()
    {
        SystemFileCompiled();
        Frame(new string('\0', 10));

        Frame("K" + new string('\0', 9));
        Frame(new string('\0', 10));

        Assert.Equal(
            [
                new Announcement("K", Interrupt: true, Private: true),
                new Announcement("deleted K", Interrupt: true, Private: true),
            ],
            announcer.Said.Skip(1));
    }

    [Theory]
    [InlineData("Ann", "Ann", null)]
    [InlineData("An", "Ann", "n")]
    [InlineData("Ann", "An", "deleted n")]
    [InlineData("Bob", "Bxob", "x")]
    [InlineData("Bxob", "Bob", "deleted x")]
    [InlineData("Bob", "Bab", "a")]
    [InlineData("", "Eve", "Eve")]
    [InlineData("Eve", "", "deleted Eve")]
    // #593, by ear: a lone "/" was silent, since the screen reader drops lone punctuation; symbols are said by name.
    [InlineData("Al", "Al/", "slash")]
    [InlineData("Al/", "Al", "deleted slash")]
    [InlineData("O", "O'", "apostrophe")]
    [InlineData("Jo", "Jo-", "hyphen")]
    [InlineData("A", "A.", "period")]
    [InlineData("", "R2-D2", "R2 hyphen D2")]
    [InlineData("A", "A☃", NameEntrySpeech.UnknownSymbol)]
    [InlineData("A", "Aé", "é")]
    public void AChangeIsWhatWasAddedOrElseWhatWasDeleted(string before, string after, string? said) =>
        Assert.Equal(said, NameEntrySpeech.Change(before, after));

    [Fact]
    public void ANewScreenOrALongPauseSpeaksTheTitleAgain()
    {
        SystemFileCompiled();

        Frame("");
        Frame("", player: true, entry: 0x6000);
        Frame("", player: true, entry: 0x6000, after: NameEntrySpeech.VisitGapMilliseconds);

        Assert.Equal(
            ["Name the hero.", "Name yourself.", "Name yourself."], announcer.Said.Select(said => said.Text));
    }

    [Fact]
    public void WithoutTheMessageTheScreenIsStillNamed()
    {
        Frame("");

        Assert.Equal([new Announcement(NameEntrySpeech.FallbackTitle, Interrupt: true)], announcer.Said);
    }

    [Fact]
    public void TheRefusalIsSpokenWhenItsWindowLineShows()
    {
        SystemFileCompiled();

        messages.Shown(new LineShown(1, MessageLibrary.LabelHash(NameEntrySpeech.ErrorLabel)));
        messages.Shown(new LineShown(0, MessageLibrary.LabelHash(NameEntrySpeech.ErrorLabel)));
        messages.Shown(new LineShown(1, MessageLibrary.LabelHash(NameEntrySpeech.ProtagonistTitleLabel)));

        Assert.Equal([new Announcement("Not that one.", Interrupt: true)], announcer.Said);
    }

    // #593, by ear: Enter ends typing; the confirm step then takes Tab to confirm and, #1566, F to change the name.
    [Fact]
    public void EnterOnTheScreenSaysTheConfirmStepsKeysOncePerPress()
    {
        SystemFileCompiled();
        Frame("Ada");
        var before = announcer.Said.Count;

        speech.Keys([0x0D]);
        speech.Keys([0x0D]);
        speech.Keys([]);
        now += 16;
        speech.Keys([0x41, 0x0D]);

        const string Hint = "F to change the name, Tab to confirm.";
        Assert.Equal(
            [new Announcement(Hint, Interrupt: true), new Announcement(Hint, Interrupt: true)],
            announcer.Said.Skip(before));
    }

    // #1566: the keys are the ones bound now (#1506); a cleared one leaves the hint without keys.
    [Fact]
    public void TheConfirmStepsKeysAreTheBoundOnes()
    {
        var remapped = new NameEntrySpeech(new MessageLibrary(), announcer, new TextCleaner(TextCleanerRules.None), () => now)
        {
            KeyNames = new BoundKeys(() => Live((11, 0x47), (6, 0x4D)), _ => null),
        };
        var cleared = new NameEntrySpeech(new MessageLibrary(), announcer, new TextCleaner(TextCleanerRules.None), () => now)
        {
            KeyNames = new BoundKeys(() => Live((11, 0x47), (6, ActionBindings.Unbound)), _ => null),
        };

        Assert.Equal("G to change the name, M to confirm.", remapped.KeyboardConfirmHint());
        Assert.Equal(NameEntrySpeech.NeutralConfirmHint, cleared.KeyboardConfirmHint());
    }

    // #1506: on a pad the hint names the buttons the two actions are bound to now; Y and Menu by default.
    [Fact]
    public void TheConfirmStepsPadButtonsAreTheBoundOnes()
    {
        NameEntrySpeech With(Dictionary<int, ActionBinding>? live) =>
            new(new MessageLibrary(), announcer, new TextCleaner(TextCleanerRules.None), () => now)
            {
                KeyNames = new BoundKeys(() => live, _ => null),
            };
        var swapped = new Dictionary<int, ActionBinding> { [11] = new(0x8000, 0, 0x46), [6] = new(0x0800, 0, 0x09) };
        var cleared = new Dictionary<int, ActionBinding> { [11] = new(0, 0, 0x46), [6] = new(0x0008, 0, 0x09) };

        Assert.Equal("Y to change the name, Menu to confirm.", With(null).PadConfirmHint());
        Assert.Equal("X to change the name, RB to confirm.", With(swapped).PadConfirmHint());
        Assert.Equal(NameEntrySpeech.NeutralConfirmHint, With(cleared).PadConfirmHint());
    }

    private static Dictionary<int, ActionBinding> Live(params (int Action, int Key)[] keys) =>
        keys.ToDictionary(pair => pair.Action, pair => new ActionBinding(0, 0, pair.Key));

    // The keyboard's dev log listed the typed name's key codes (#593's review); it hides them while the screen is up.
    [Fact]
    public void TheScreenIsUpOnlyWhileItUpdates()
    {
        Assert.False(speech.OnScreen());
        Frame("");
        Assert.True(speech.OnScreen());
        now += NameEntrySpeech.OnScreenMilliseconds + 1;
        Assert.False(speech.OnScreen());
    }

    [Fact]
    public void EnterAwayFromTheScreenSaysNothing()
    {
        speech.Keys([0x0D]);
        Frame("");
        speech.Keys([]);
        now += NameEntrySpeech.OnScreenMilliseconds + 1;
        speech.Keys([0x0D]);

        Assert.DoesNotContain(announcer.Said, said => said.Text == speech.KeyboardConfirmHint());
    }

    // #585: the read-back key says the name typed so far (maintainer's decision, 2026-11-21: the details binding, R3).
    [Fact]
    public void TheReadBackIsTheNameSoFarOnlyWhileTheScreenIsUp()
    {
        Assert.Null(speech.ReadBack());
        Frame("");
        Assert.Equal(NameEntrySpeech.EmptyName, speech.ReadBack());
        Frame("Al/");
        Assert.Equal("Al slash", speech.ReadBack());
        now += NameEntrySpeech.OnScreenMilliseconds + 1;
        Assert.Null(speech.ReadBack());
    }

    [Fact]
    public void R3OnTheScreenReadsTheNameBackPrivatelyOncePerPressAndIsHiddenFromTheGame()
    {
        var said = new RecordingAnnouncer();
        var readBack = new NameReadBack(speech.ReadBack, said, () => MenuBindings.Default);
        Frame("Ada");
        const int r3 = 0x0004;

        Assert.Equal(0x4000, readBack.Pad(0, r3 | 0x4000, made: true));
        Assert.Equal(0, readBack.Pad(0, r3, made: true));
        Assert.Equal(0, readBack.Pad(0, 0, made: true));
        Assert.Equal(0, readBack.Pad(0, r3, made: true));

        Assert.Equal(
            [new Announcement("Ada", Interrupt: true, Private: true), new Announcement("Ada", Interrupt: true, Private: true)],
            said.Said);
    }

    [Fact]
    public void AwayFromTheScreenTheBindingReachesTheGameAndSaysNothing()
    {
        var said = new RecordingAnnouncer();
        var readBack = new NameReadBack(speech.ReadBack, said, () => MenuBindings.Default);

        Assert.Equal(0x0004, readBack.Pad(0, 0x0004, made: true));
        Assert.Equal([0x46], readBack.Keys([0x46]));
        Assert.Empty(said.Said);
    }

    [Fact]
    public void FFourReadsTheNameBackWithoutCtrlAndIsHiddenFromTheGame()
    {
        var said = new RecordingAnnouncer();
        var readBack = new NameReadBack(speech.ReadBack, said, () => MenuBindings.Default);
        Frame("Ada");

        // #1575: no Ctrl, which the screen reader takes as its stop key.
        Assert.Empty(readBack.Keys([0x73]));
        Assert.Equal([new Announcement("Ada", Interrupt: true, Private: true)], said.Said);
    }

    [Theory]
    [InlineData(0xA2)]
    [InlineData(0xA3)]
    [InlineData(0x11)]
    public void ASavedLetterKeyStillNeedsEitherCtrl(int ctrl)
    {
        var said = new RecordingAnnouncer();
        var readBack = new NameReadBack(speech.ReadBack, said, () => MenuBindings.Default with { NameReadBackKey = 0x52 });
        Frame("Ada");

        Assert.Equal([0x52], readBack.Keys([0x52]));
        Assert.Empty(said.Said);
        Assert.Equal([ctrl], readBack.Keys([ctrl, 0x52]));
        Assert.Single(said.Said);
    }

    [Fact]
    public void LettersAloneAreTypingAndReadNothingBack()
    {
        var said = new RecordingAnnouncer();
        var readBack = new NameReadBack(speech.ReadBack, said, () => MenuBindings.Default);
        Frame("Ada");

        Assert.Equal([0x52], readBack.Keys([0x52]));
        Assert.Equal([0x46], readBack.Keys([0x46]));
        Assert.Empty(said.Said);
    }

    [Fact]
    public void FFourAwayFromTheScreenReachesTheGame()
    {
        var said = new RecordingAnnouncer();
        var readBack = new NameReadBack(speech.ReadBack, said, () => MenuBindings.Default);

        Assert.Equal([0x73], readBack.Keys([0x73]));
        Assert.Empty(said.Said);
    }

    [Fact]
    public void TheReadBackKeyIsReboundInTheFile()
    {
        var settings = ModSettings.Parse(
            """{ "keys": { "menus": { "nameReadBackKey": "N" } } }""", SettingCatalogue.Empty, _ => { });

        Assert.Equal(0x73, MenuBindings.From(ModSettings.Defaults, 0, 0).NameReadBackKey);
        Assert.Equal(0x4E, MenuBindings.From(settings, 0, 0).NameReadBackKey);
    }

    [Fact]
    public void ALastNameIsKeptAfterTheScreenStopsUpdating()
    {
        Frame("Ada");
        now += NameEntrySpeech.OnScreenMilliseconds * 10;

        Assert.Null(speech.ReadBack());
        Assert.Equal("Ada", speech.LastName());
    }

    // #1789: the second name prompt's confirmation said the name typed at the first prompt. Each prompt's name is the
    // one its own box holds: a later prompt read with a different name gives that one, and a later prompt the mod
    // never read gives none, never the earlier prompt's.
    [Fact]
    public void ASecondNameEntryGivesItsOwnNameNotTheFirstOnes()
    {
        Frame("Ada", player: true);
        now += NameEntrySpeech.NameKeptMilliseconds * 5;
        Frame("Bo", entry: Entry + 0x1000);

        Assert.Equal("Bo", speech.LastName());
    }

    [Fact]
    public void AnEarlierNameEntrysNameIsNotGivenForALaterOne()
    {
        Frame("Ada", player: true);
        now += NameEntrySpeech.NameKeptMilliseconds + 1;

        Assert.Null(speech.LastName());
    }

    [Fact]
    public void ThePromptUpIsThePlayersOrTheProtagonistsByTheFramesFlag()
    {
        Frame("", player: true);
        Assert.True(speech.PlayerName());

        Frame("", player: false, entry: Entry + 1);
        Assert.False(speech.PlayerName());
    }

    [Fact]
    public void AFramesTextNeverShowsInItsDescription() =>
        Assert.Equal("player=1 chars=3", new NameEntryFrame(Entry, playerName: true, "Ada").ToString());

    // #1542: typing on the keyboard no longer keeps the pad's on-screen keyboard (#870) shut on this screen, so the
    // player can type a letter, then go back to the pad.
    [Fact]
    public void AfterKeyboardTypingAPadPressStillOpensThePadsKeyboard()
    {
        var keyboard = new NameEntryKeyboard(speech, _ => true, announcer, () => false);
        Frame("");
        speech.Keys([0x41]);
        speech.Keys([]);
        Frame("A");
        var before = announcer.Said.Count;

        Assert.Equal(0, keyboard.Pad(0, 0x4000, made: true));
        Assert.Equal([new Announcement(NameEntryKeyboard.OpeningFor(playerName: false), Interrupt: true)], announcer.Said.Skip(before));
    }

    [Fact]
    public void TheTypingStepIsUpOnlyWhileTheScreenKeepsUpdating()
    {
        Assert.False(speech.Typing());
        Frame("");
        Assert.True(speech.Typing());

        now += NameEntrySpeech.TypingMilliseconds + 1;

        Assert.False(speech.Typing());
        Assert.True(speech.OnScreen());
    }

    // #2407: Delete, which types nothing, is the read-back's second key.
    [Fact]
    public void DeleteReadsTheNameBack()
    {
        var said = new RecordingAnnouncer();
        var readBack = new NameReadBack(speech.ReadBack, said, () => MenuBindings.Default);
        Frame("Ada");

        Assert.Empty(readBack.Keys([0x2E]));

        Assert.Equal("Ada", Assert.Single(said.Said).Text);
    }

    // #2407: Delete, which types nothing, is the read-back's second key.
    [Fact]
    public void DeleteReadsTheNameBack()
    {
        var said = new RecordingAnnouncer();
        var readBack = new NameReadBack(speech.ReadBack, said, () => MenuBindings.Default);
        Frame("Ada");

        Assert.Empty(readBack.Keys([0x2E]));

        Assert.Equal("Ada", Assert.Single(said.Said).Text);
    }
}
