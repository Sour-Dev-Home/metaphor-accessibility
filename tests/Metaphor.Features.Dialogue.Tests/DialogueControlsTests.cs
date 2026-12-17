using Metaphor.Core.Announcements;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>The dialogue controls (#58): the repeat and reader on/off presses, seen through what the game is handed back
/// and what the player hears.</summary>
[Trait("Category", "Unit")]
public sealed class DialogueControlsTests
{
    private const int X = 0x8000;
    private const int A = 0x4000;
    private const int LeftBumper = 0x400;
    private const int RightBumper = 0x800;
    private const int R = 0x52;
    private const int T = 0x54;
    private const int Enter = 0x0D;

    // A message pointer the window held in session 5 (dialogue-window-flag-session5-2026-11-17.md); any non-zero value
    // means a message is on screen.
    private const long Message = 0x1315afe20;

    private readonly RecordingAnnouncer announcer = new();
    private readonly DialogueHistory history = new();
    private readonly DialogueReader reader;
    private readonly DialogueControls controls;

    public DialogueControlsTests()
    {
        reader = new DialogueReader(announcer);
        controls = new DialogueControls(DialogueBindings.Default, history, reader, announcer);
    }

    private static Announcement Said(string text) => new(text, Interrupt: true) { Kind = SpeechKind.Key };

    [Fact]
    public void PressingXDuringDialogueRepeatsTheLastLine()
    {
        history.Add("Ada: One.");
        history.Add("Ada: Two.");
        controls.WindowRead(Message);

        controls.Pad(0, 0);
        controls.Pad(0, X);

        Assert.Equal([Said("Ada: Two.")], announcer.Said);
    }

    // #526: a scene whose lines weren't read replayed the opening's last line, from the window before.
    [Fact]
    public void AfterTheWindowClosesRepeatDoesNotSpeakThePreviousWindowsLine()
    {
        history.Add("More: Last line of the opening.");
        controls.WindowRead(Message);
        controls.WindowRead(0);
        controls.WindowRead(Message + 0x10);

        controls.Pad(0, X);

        Assert.Equal([Said("No dialogue to repeat")], announcer.Said);
    }

    [Fact]
    public void AfterTheWindowClosesRepeatSpeaksTheNewWindowsLine()
    {
        history.Add("More: Last line of the opening.");
        controls.WindowRead(Message);
        controls.WindowRead(null);
        history.Add("Gallica: A new line.");
        controls.WindowRead(Message);

        controls.Pad(0, X);

        Assert.Equal([Said("Gallica: A new line.")], announcer.Said);
    }

    [Fact]
    public void HoldingXRepeatsOnce()
    {
        history.Add("Ada: One.");
        controls.WindowRead(Message);

        controls.Pad(0, X);
        controls.Pad(0, X);
        controls.Pad(0, X);

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void ReleasingAndPressingAgainRepeatsAgain()
    {
        history.Add("Ada: One.");
        controls.WindowRead(Message);

        controls.Pad(0, X);
        controls.Pad(0, 0);
        controls.Pad(0, X);

        Assert.Equal(2, announcer.Said.Count);
    }

    [Fact]
    public void XIsHiddenFromTheGameWhileTheWindowIsOpenAndOtherButtonsAreNot()
    {
        controls.WindowRead(Message);

        Assert.Equal(A, controls.Pad(0, X | A));
    }

    [Fact]
    public void AReadNotMadeIsHandedBackUnchangedAndRepeatsNothing()
    {
        history.Add("Ada: One.");
        controls.WindowRead(Message);

        Assert.Equal(X | A, controls.Pad(1, X | A, made: false));
        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void OutsideDialogueXKeepsItsJobAndRepeatsNothing()
    {
        history.Add("Ada: One.");

        Assert.Equal(X, controls.Pad(0, X));
        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void AfterTheWindowClosesXIsHandedToTheGameAgain()
    {
        controls.WindowRead(Message);
        controls.WindowRead(0);

        Assert.Equal(X, controls.Pad(0, X));
    }

    [Fact]
    public void AButtonAlreadyHeldWhenTheWindowOpensDoesNotRepeat()
    {
        history.Add("Ada: One.");
        controls.Pad(0, X);
        controls.WindowRead(Message);

        controls.Pad(0, X);

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void ASecondPadHoldingXWhileTheFirstAlreadyDoesNotRepeatAgain()
    {
        // Steam Input's virtual pad can report the same press as the physical one (spike-session-2-2026-11-16.md).
        history.Add("Ada: One.");
        controls.WindowRead(Message);

        controls.Pad(0, X);
        controls.Pad(1, X);
        controls.Pad(0, X);
        controls.Pad(1, X);

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void APadThatOnlyChangesItsSticksNeverRepeats()
    {
        // The game's mask holds buttons only (input-route-2026-11-16.md); a noisy pad repeats the same mask.
        history.Add("Ada: One.");
        controls.WindowRead(Message);

        for (var frame = 0; frame < 100; frame++)
        {
            controls.Pad(1, 0);
        }

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void RepeatingWithNoLineYetSaysSo()
    {
        controls.WindowRead(Message);

        controls.Pad(0, X);

        Assert.Equal([Said("No dialogue to repeat")], announcer.Said);
    }

    [Fact]
    public void RRepeatsTheLastLineAndIsHiddenFromTheGame()
    {
        history.Add("Ada: One.");
        controls.WindowRead(Message);

        var handed = controls.Keys([Enter, R]);

        Assert.Equal([Enter], handed);
        Assert.Equal([Said("Ada: One.")], announcer.Said);
    }

    [Fact]
    public void OutsideDialogueRIsHandedToTheGame()
    {
        Assert.Equal([R], controls.Keys([R]));
        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void HoldingRRepeatsOnce()
    {
        history.Add("Ada: One.");
        controls.WindowRead(Message);

        controls.Keys([R]);
        controls.Keys([R]);

        Assert.Single(announcer.Said);
    }

    // Characterization (#722): how a dialogue binding matches and when it's pressed, pinned before the shared key press.

    [Fact]
    public void XOnThePadAndROnTheKeyboardHeldTogetherAreOnePress()
    {
        history.Add("Ada: One.");
        controls.WindowRead(Message);

        controls.Pad(0, X);
        controls.Keys([R]);
        controls.Pad(0, 0);
        controls.Keys([R]);

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void BothBumpersWithAnotherButtonStillTurnTheReaderOff()
    {
        controls.WindowRead(Message);

        controls.Pad(0, LeftBumper | RightBumper | A);

        Assert.False(reader.On);
    }

    [Fact]
    public void AZeroSlotInTheKeysHoldsAnUnboundRepeatKey()
    {
        var unbound = new DialogueControls(DialogueBindings.Default with { RepeatKey = 0 }, history, reader, announcer);
        history.Add("Ada: One.");
        unbound.WindowRead(Message);

        var handed = unbound.Keys([0]);

        Assert.Equal([Said("Ada: One.")], announcer.Said);
        Assert.Empty(handed);
    }

    [Fact]
    public void BothBumpersTogetherTurnTheReaderOffAndSayIt()
    {
        controls.WindowRead(Message);

        controls.Pad(0, LeftBumper);
        controls.Pad(0, LeftBumper | RightBumper);

        Assert.False(reader.On);
        Assert.Equal([Said("Automatic speech off")], announcer.Said);
    }

    [Fact]
    public void BothBumpersAreHiddenFromTheGameDuringDialogue()
    {
        controls.WindowRead(Message);

        Assert.Equal(A, controls.Pad(0, LeftBumper | RightBumper | A));
    }

    [Fact]
    public void OneBumperAloneDoesNotTurnTheReaderOff()
    {
        controls.WindowRead(Message);

        controls.Pad(0, LeftBumper);

        Assert.True(reader.On);
    }

    [Fact]
    public void TTurnsTheReaderOffThenOn()
    {
        controls.WindowRead(Message);

        controls.Keys([T]);
        controls.Keys([]);
        controls.Keys([T]);

        Assert.True(reader.On);
        Assert.Equal([Said("Automatic speech off"), Said("Automatic speech on")], announcer.Said);
    }

    [Fact]
    public void TheRepeatIsSpokenWhileTheReaderIsOff()
    {
        history.Add("Ada: One.");
        controls.WindowRead(Message);
        controls.Keys([T]);

        controls.Keys([R]);

        Assert.Equal(Said("Ada: One."), announcer.Said[^1]);
    }

    // #206, #232: with no reading of the window, the keys do nothing and the game keeps them.

    [Fact]
    public void BeforeTheWindowIsReadTheKeysDoNothingAndTheGameKeepsThem()
    {
        history.Add("Ada: One.");

        Assert.Equal(X | A, controls.Pad(0, X | A));
        Assert.Equal([R, Enter], controls.Keys([R, Enter]));
        Assert.Equal(LeftBumper | RightBumper, controls.Pad(0, LeftBumper | RightBumper));
        Assert.True(reader.On);
        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void AnUnreadableWindowLeavesTheKeysToTheGame()
    {
        history.Add("Ada: One.");
        controls.WindowRead(Message);
        controls.WindowRead(null);

        Assert.Equal(X, controls.Pad(0, X));
        Assert.Equal([T], controls.Keys([T]));
        Assert.True(reader.On);
        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void AnUnreadableWindowThatBecomesReadableAgainActs()
    {
        history.Add("Ada: One.");
        controls.WindowRead(null);
        controls.WindowRead(Message);

        Assert.Equal(0, controls.Pad(0, X));
        Assert.Equal([Said("Ada: One.")], announcer.Said);
    }

    // #661: the settings file rebinds the dialogue keys, applied at the next read.
    [Fact]
    public void AKeyReboundInTheFileAppliesAtTheNextRead()
    {
        var bindings = DialogueBindings.Default;
        var rebound = new DialogueControls(() => bindings, history, reader, announcer);
        history.Add("Ada: One.");
        rebound.WindowRead(Message);
        bindings = DialogueBindings.From(ModSettings.Parse(
            """{ "keys": { "dialogue": { "repeatKey": "Q" } } }""", SettingCatalogue.Empty, _ => { }));

        Assert.Equal([R], rebound.Keys([R]));
        Assert.Empty(rebound.Keys([0x51]));
        Assert.Equal([Said("Ada: One.")], announcer.Said);
    }

    [Fact]
    public void TheFileNamesEveryDialogueBinding()
    {
        var settings = ModSettings.Parse(
            """
            { "keys": { "dialogue": { "repeatButtons": "Y", "readerButtons": "LT+RT", "repeatKey": "F3",
              "readerKey": "none" } } }
            """, SettingCatalogue.Empty, _ => { });

        Assert.Equal(new DialogueBindings(0x1000, 0x0300, 0x72, 0), DialogueBindings.From(settings));
        Assert.Equal(DialogueBindings.Default, DialogueBindings.From(ModSettings.Defaults));
    }

    // The by-ear finding of 2026-11-21: on a tutorial pop-up's page 2, X and R should say that page again.
    [Fact]
    public void WhileAPopUpIsOnScreenXRepeatsItsPageAndIsHidden()
    {
        var withPopUp = new DialogueControls(
            DialogueBindings.Default, history, reader, announcer, onScreen: () => "Page 2 of 3. Second.");
        history.Add("Ada: One.");

        Assert.Equal(A, withPopUp.Pad(0, X | A));

        Assert.Equal([Said("Page 2 of 3. Second.")], announcer.Said);
    }

    // #1092, by ear 2026-11-30: X on the battle results screen replayed nothing.
    [Fact]
    public void OnTheBattleResultsScreenXRepeatsTheResultsLineAndAPopUpComesFirst()
    {
        string? popUp = null;
        var results = (string?)"Gained 160 EXP, 60 archetype EXP, 125 money and 350 MAG";
        var withResults = new DialogueControls(
            DialogueBindings.Default, history, reader, announcer,
            onScreen: DialogueControls.OnScreen(
                new PopupOnScreen(() => popUp), new BattleResultsOnScreen(() => results)));

        Assert.Equal(A, withResults.Pad(0, X | A));
        withResults.Pad(0, 0);
        popUp = "Walking About, 1 page.";
        withResults.Pad(0, X);
        withResults.Pad(0, 0);
        popUp = null;
        results = null;

        Assert.Equal(X, withResults.Pad(0, X));
        Assert.Equal([Said("Gained 160 EXP, 60 archetype EXP, 125 money and 350 MAG"), Said("Walking About, 1 page.")],
            announcer.Said);
        Assert.Null(DialogueControls.OnScreen(null, null));
    }

    // #1305: the loot screen's description and a menu's focused row, said again with the key left to the game.
    [Fact]
    public void ALingeringLineIsRepeatedWithTheKeyStillHandedToTheGame()
    {
        var lingering = (string?)"A restorative herb.";
        var withLingering = new DialogueControls(DialogueBindings.Default, history, reader, announcer)
        {
            Lingering = () => lingering,
        };

        Assert.Equal(X, withLingering.Pad(0, X));
        withLingering.Pad(0, 0);
        Assert.Equal([R], withLingering.Keys([R]));
        withLingering.Keys([]);
        lingering = null;
        withLingering.Pad(0, X);

        Assert.Equal([Said("A restorative herb."), Said("A restorative herb.")], announcer.Said);
    }

    [Fact]
    public void ALingeringLineComesAfterAPopUpAndTheOpenDialogue()
    {
        var withBoth = new DialogueControls(
            DialogueBindings.Default, history, reader, announcer, onScreen: () => "Pop-up page.")
        {
            Lingering = () => "Focused row.",
        };
        history.Add("Ada: One.");

        withBoth.Pad(0, X);
        withBoth.Pad(0, 0);
        var dialogueOnly = new DialogueControls(DialogueBindings.Default, history, reader, announcer)
        {
            Lingering = () => "Focused row.",
        };
        dialogueOnly.WindowRead(Message);
        dialogueOnly.Pad(0, X);

        Assert.Equal([Said("Pop-up page."), Said("Ada: One.")], announcer.Said);
    }

    // #1753: the pop-up's page wins over a lingering line and, being the repeat's own, hides the pad button from the
    // game; the lingering line alone never does.
    [Fact]
    public void APopUpHidesThePadButtonEvenWithALingeringLine()
    {
        var popUp = (string?)"Pop-up page.";
        var over = new DialogueControls(DialogueBindings.Default, history, reader, announcer, onScreen: () => popUp)
        {
            Lingering = () => "Focused row.",
        };

        Assert.Equal(0, over.Pad(0, X));
        over.Pad(0, 0);
        popUp = null;
        Assert.Equal(X, over.Pad(0, X));

        Assert.Equal([Said("Pop-up page."), Said("Focused row.")], announcer.Said);
    }

    // #1756: Key Configuration hands every pad read to the game; the repeat binding still hears it.
    [Fact]
    public void AKeyConfigurationPadReadRepeatsTheLingeringLineAndOnlyThat()
    {
        var lingering = (string?)"Focused row.";
        var onPage = new DialogueControls(DialogueBindings.Default, history, reader, announcer)
        {
            Lingering = () => lingering,
        };
        history.Add("Ada: One.");

        onPage.KeyConfigPad(0, X);
        onPage.KeyConfigPad(0, 0);
        lingering = null;
        onPage.KeyConfigPad(0, X);
        onPage.KeyConfigPad(0, 0);
        onPage.KeyConfigPad(0, DialogueBindings.Default.ReaderButtons);

        Assert.Equal([Said("Focused row.")], announcer.Said);
    }

    // #1760: with no menu or window open, X (and R) is the game's own and repeats nothing, and what the closed screens
    // kept is forgotten, so it is not said when a screen opens before it speaks.
    [Fact]
    public void NoLingeringLineAnswersInFreeRoamOnPadOrKeyboardAndTheKeptLineIsForgotten()
    {
        var kept = (string?)"Kept row.";
        var roaming = false;
        var withRoam = new DialogueControls(DialogueBindings.Default, history, reader, announcer)
        {
            Lingering = DialogueControls.LingeringOffFreeRoam(() => roaming, () => kept = null, () => kept),
        };

        withRoam.Pad(0, X);
        withRoam.Pad(0, 0);
        roaming = true;
        Assert.Equal(X, withRoam.Pad(0, X));
        withRoam.Pad(0, 0);
        Assert.Equal([R], withRoam.Keys([R]));
        withRoam.Keys([]);
        roaming = false;
        withRoam.Pad(0, X);

        Assert.Equal([Said("Kept row.")], announcer.Said);
        Assert.Null(kept);
    }

    // #1761: a press the game acts on gets no lingering line, a kept loot description included; the key still reaches the
    // game, and the other device's binding still repeats.
    [Fact]
    public void APressTheGameActsOnGetsNoLingeringLine()
    {
        var asked = new List<RepeatPress>();
        var controls = new DialogueControls(DialogueBindings.Default, history, reader, announcer)
        {
            Lingering = () => "A restorative herb.",
            TakenByGame = press =>
            {
                asked.Add(press);
                return !press.Keyboard;
            },
        };

        Assert.Equal(X, controls.Pad(0, X));
        controls.Pad(0, 0);
        Assert.Equal([R], controls.Keys([R]));

        Assert.Equal([Said("A restorative herb.")], announcer.Said);
        Assert.Equal([new RepeatPress(false, X), new RepeatPress(true, R)], asked);
    }

    [Fact]
    public void WithNoFreeRoamReadTheLingeringLineIsUnchanged()
    {
        Assert.Equal("row", DialogueControls.LingeringOffFreeRoam(null, () => { }, () => "row")());
    }

    [Fact]
    public void LingeringSourcesAreAskedInOrderAndSilentOnesSkipped()
    {
        var order = DialogueControls.LingeringOf(() => null, () => "row", () => "later");

        Assert.Equal("row", order());
        Assert.Null(DialogueControls.LingeringOf(() => null)());
    }

    [Fact]
    public void WhileAPopUpIsOverDialogueRRepeatsThePopUp()
    {
        var withPopUp = new DialogueControls(
            DialogueBindings.Default, history, reader, announcer, onScreen: () => "Walking About, 3 pages. Press to walk.");
        history.Add("Ada: One.");
        withPopUp.WindowRead(Message);

        Assert.Equal([Enter], withPopUp.Keys([Enter, R]));

        Assert.Equal([Said("Walking About, 3 pages. Press to walk.")], announcer.Said);
    }

    [Fact]
    public void OnceThePopUpHasGoneXRepeatsTheLastLineAgain()
    {
        var onScreen = "Page 2 of 3. Second.";
        var withPopUp = new DialogueControls(DialogueBindings.Default, history, reader, announcer, onScreen: () => onScreen);
        history.Add("Ada: One.");
        withPopUp.WindowRead(Message);
        withPopUp.Pad(0, X);
        withPopUp.Pad(0, 0);

        onScreen = null;
        withPopUp.Pad(0, X);

        Assert.Equal([Said("Page 2 of 3. Second."), Said("Ada: One.")], announcer.Said);
    }

    // #769: with the reader off while a tutorial pop-up is open, the reader binding must turn it back on. Outside
    // dialogue the game keeps the binding.
    [Fact]
    public void APopUpOutsideDialogueLetsTheReaderBindingToggleAndStillHandsItToTheGame()
    {
        var withPopUp = new DialogueControls(DialogueBindings.Default, history, reader, announcer, onScreen: () => "Page 1 of 1.");

        Assert.Equal(LeftBumper | RightBumper, withPopUp.Pad(0, LeftBumper | RightBumper));
        withPopUp.Pad(0, 0);
        Assert.False(reader.On);
        Assert.Equal([T], withPopUp.Keys([T]));
        Assert.True(reader.On);
        Assert.Equal([Said("Automatic speech off"), Said("Automatic speech on")], announcer.Said);
    }

    // #769: the field, where the window reads closed, toggles too.
    [Fact]
    public void InTheFieldTheReaderBindingTogglesAndIsHandedToTheGame()
    {
        controls.WindowRead(0);

        Assert.Equal([T], controls.Keys([T]));

        Assert.False(reader.On);
        Assert.Equal([Said("Automatic speech off")], announcer.Said);
    }

    [Fact]
    public void InTheFieldTheRepeatBindingStillDoesNothing()
    {
        controls.WindowRead(0);
        history.Add("Ada: One.");

        Assert.Equal(X, controls.Pad(0, X));
        Assert.Empty(announcer.Said);
    }
}
