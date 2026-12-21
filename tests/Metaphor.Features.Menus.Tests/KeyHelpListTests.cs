using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The key list (#2074) behind the real input frame, with the help key after it and the shoulder taps in front of
/// the game, as the mod wires them: stepping, and above all what the game gets while it is open, as it closes and
/// after.</summary>
[Trait("Category", "Unit")]
public sealed class KeyHelpListTests : IGameInputState
{
    private const int F1 = 0x70;
    private const int Escape = 0x1B;
    private const int Up = 0x26;
    private const int Down = 0x28;
    private const int W = 0x57;
    private const int PadUp = 0x0010;
    private const int PadDown = 0x0040;
    private const int A = 0x4000;
    private const int B = 0x2000;
    private const int Y = 0x1000;
    private const int LB = 0x0400;
    private const int LT = 0x0100;
    private const int RT = 0x0200;
    private const uint KillFocus = 0x0008;
    private const string Closed = KeyHelpList.ClosedText;

    private readonly RecordingAnnouncer said = new();
    private readonly List<KeyEntry> keys =
    [
        new(KeyPlaces.Anywhere, MenusFeature.MarkKey, new("Mark", new BoundKey("report", "markKey", 0x77))),
        new(KeyPlaces.Field, MenusFeature.Menus, new(
            "Next thing", new BoundKey("field", "nextKey", 0x4B), new BoundKey("field", "nextButton", PadDown),
            new BoundKey("field", "holdButtons", LB))),
        new(KeyPlaces.Field, MenusFeature.Menus, new(
            "Guide me", new BoundKey("field", "objectiveKey", 0x4F), new BoundKey("field", "objectiveButton", 0x0008),
            new BoundKey("field", "holdButtons", LB))),
        new(KeyPlaces.Field, MenusFeature.Menus, new("Cursor", new BoundKey("field", "cursorKey", 0x56))),
        new(KeyPlaces.Field, MenusFeature.Menus, new("Reload", new BoundKey("field", "reloadKey", 0x74)) { ForDevelopers = true }),
        new(KeyPlaces.Battle, MenusFeature.Menus, new("Party", new BoundKey("battle", "hpMpKey", 0x4D))),
    ];

    private readonly SettingsReloader settings = new(
        new RecordingAnnouncer(), SettingCatalogue.Of<MenusFeature>(), _ => { }, testingOn: true);

    private readonly MenuScreens screens = new([]);
    private readonly InputFrame frame;
    private readonly KeyHelpList list;
    private KeyListMoment now = new(KeyPlaces.Field, null, InControl: true, Map: 100, TimedRun: false);
    private int cancel = B;
    private InputDevice device = InputDevice.Keyboard;
    private int[] ownChords = [];
    private bool momentFails;
    private bool pagesFail;

    public KeyHelpListTests()
    {
        KeyHelp help = new(keys, () => settings.Current, said, () => SettingsMenuBindings.Default, () => KeyPlaces.None);
        var pages = new KeyListPages(keys, () => settings.Current, help, () => null, () => false);
        list = new KeyHelpList(
            device => pagesFail ? throw new InvalidOperationException() : pages.Page(device),
            () => momentFails ? throw new InvalidOperationException() : now,
            said, () => SettingsMenuBindings.Default,
            () => settings.Current.IsOn(MenusFeature.KeyHelpList) && settings.Current.IsOn(MenusFeature.KeyHelp))
        {
            MillisecondsNow = () => clock,
            Device = () => device,
            Cancel = () => cancel,
            OwnChords = () => ownChords,
        };
        var taps = new ShoulderTaps([() => LT | RT | LB], () => clock);
        frame = new InputFrame(
            this, screens,
            [
                settings.Input(MenusFeature.KeyHelpList, new RebindingPause(list, () => false)),
                settings.Input(MenusFeature.KeyHelp, help),
            ],
            null, null, null, taps: taps, block: new EitherInputBlock(list));
    }

    private long clock;

    public long? DialogueWindow() => null;

    public bool MenusOpen() => false;

    private string Last => said.Said[^1].Text;

    private int Pad(int buttons, int pad = 0, bool made = true)
    {
        clock += 16;
        return frame.Pad(pad, buttons, made).Buttons;
    }

    private IReadOnlyList<int> Keys(params int[] held) => frame.Keys(held).Keys;

    private void OpenByKey()
    {
        Assert.Empty(Keys(F1));
        Assert.Empty(Keys());
        Assert.True(list.IsOpen);
    }

    private void OpenByPad()
    {
        Assert.Equal(0, Pad(LT | RT));
        Assert.Equal(0, Pad(LT | RT | Y));
        Assert.Equal(0, Pad(0));
        Assert.True(list.IsOpen);
    }

    // Everything the game can get, it gets: a button, a trigger as a tap, a key, the fixed keys and the stick.
    private void TheGameHasItsControls()
    {
        Assert.False(list.IsOpen);
        Pad(0);
        Keys();
        Assert.Equal(A, Pad(A));
        Assert.Equal(0, Pad(0));
        Assert.Equal(PadDown, Pad(PadDown));
        Assert.Equal(0, Pad(0));
        var key = frame.Keys([Down, W]);
        Assert.Equal([Down, W], key.Keys);
        Assert.False(key.Blocked);
        Keys();
        var pushed = new PadSticks(128, 128, 128, 0);
        Assert.Equal(pushed, frame.Sticks(0, 0, pushed, made: true));
        Assert.True(frame.PassesWindowMessage(0x0102));
    }

    [Fact]
    public void ItOpensOnTheMostUsefulActionAndStepsRoundWithThePosition()
    {
        OpenByKey();
        Keys(Down);
        Keys();
        Keys(Down);
        Keys();
        Keys(Down);
        Keys();
        Keys(Down);
        Keys();
        Keys(Up);

        Assert.Equal(
            ["Keys in the field. Guide me: O, 1 of 4", "Next thing: K, 2 of 4", "Cursor: V, 3 of 4", "Mark: F8, 4 of 4",
                "Guide me: O, 1 of 4", "Mark: F8, 4 of 4"],
            said.Said.Select(line => line.Text));
    }

    [Fact]
    public void OnThePadItNamesOnlyThePadsButtons()
    {
        OpenByPad();
        Pad(PadDown);
        Pad(0);
        Pad(PadUp);

        Assert.Equal(
            ["Keys in the field. Guide me: LB with Menu, 1 of 2", "Next thing: LB with D-pad down, 2 of 2",
                "Guide me: LB with Menu, 1 of 2"],
            said.Said.Select(line => line.Text));
    }

    [Fact]
    public void AStepOnTheOtherDeviceGoesOnFromTheSameActionInItsNames()
    {
        OpenByPad();

        Keys(Down);

        Assert.Equal("Next thing: K, 2 of 4", Last);
    }

    [Fact]
    public void ItFollowsChangedBindings()
    {
        settings.Load("""{ "keys": { "field": { "objectiveKey": "Q" } } }""");

        OpenByKey();

        Assert.Equal("Keys in the field. Guide me: Q, 1 of 4", Last);
    }

    [Fact]
    public void WhileOpenTheGameGetsNothing()
    {
        OpenByKey();

        var keyboard = frame.Keys([W, Down]);
        Assert.Empty(keyboard.Keys);
        Assert.True(keyboard.Blocked);
        Assert.Equal(0, Pad(A | PadDown));
        Assert.Equal(PadSticks.Rest, frame.Sticks(0, 0, new PadSticks(128, 128, 128, 0), made: true));
        Assert.False(frame.PassesWindowMessage(0x0102));
    }

    [Theory]
    [InlineData(B)]
    [InlineData(A)]
    public void ThePlayersOwnCancelButtonClosesIt(int own)
    {
        cancel = own;
        OpenByPad();
        Pad(own == A ? B : A);
        Assert.True(list.IsOpen);
        Pad(0);

        Assert.Equal(0, Pad(own));

        Assert.Equal(Closed, Last);
        Assert.Equal(0, Pad(own)); // still held: no press of the game's
        Assert.Equal(0, Pad(0));
        TheGameHasItsControls();
    }

    [Fact]
    public void WithNoCancelButtonBClosesIt()
    {
        cancel = 0;
        OpenByPad();

        Pad(B);

        TheGameHasItsControls();
    }

    [Theory]
    [InlineData(Escape)]
    [InlineData(F1)]
    public void EscapeOrTheSameKeyClosesIt(int key)
    {
        OpenByKey();

        Assert.Empty(Keys(key));

        Assert.Equal(Closed, Last);
        Assert.True(frame.Keys([key]).Blocked); // still held
        Assert.Equal(2, said.Said.Count); // and F1 held doesn't reach the help key behind it
        TheGameHasItsControls();
    }

    [Fact]
    public void TheSameChordClosesItAndNoneOfItsButtonsReachTheGame()
    {
        OpenByPad();

        Assert.Equal(0, Pad(LT));
        Assert.Equal(0, Pad(LT | RT));
        Assert.Equal(0, Pad(LT | RT | Y));
        Assert.Equal(Closed, Last);
        Assert.Equal(0, Pad(LT | RT));
        for (var read = 0; read < 10; read++)
        {
            Assert.Equal(0, Pad(0));
        }
        Assert.Equal(2, said.Said.Count);
        TheGameHasItsControls();
    }

    // #1188: a chord of the player's own reaches the list as the help chord on the read that opens it, then raw.
    [Fact]
    public void AChordOfThePlayersOwnOpensItAndClosesItWhateverItsButtons()
    {
        ownChords = [LB | B];
        Pad(LT | RT | Y);
        Assert.Equal(0, Pad(LB | B));
        Assert.True(list.IsOpen);
        Pad(0);

        Pad(LB);
        Assert.Equal(0, Pad(LB | B));

        Assert.Equal(0, Pad(0));
        TheGameHasItsControls();
    }

    public static TheoryData<string> Changes =>
        ["battle", "dialogue", "control lost", "map", "screen", "timed run", "settings menu"];

    [Theory]
    [MemberData(nameof(Changes))]
    public void ItClosesByItselfWhenWhatIsUnderItChanges(string change)
    {
        OpenByPad();
        now = change switch
        {
            "battle" => now with { Where = KeyPlaces.Battle, InControl = false },
            "dialogue" => now with { Where = KeyPlaces.Dialogue },
            "control lost" => now with { InControl = false },
            "map" => now with { Map = 101 },
            "screen" => now with { Screen = "ShopMenu" },
            "timed run" => now with { TimedRun = true },
            _ => now with { Where = KeyPlaces.SettingsMenu },
        };

        // The very next read is the game's: the press that answers a prompt isn't lost.
        Assert.Equal(A, Pad(A));

        Assert.Equal(Closed, Last);
        Assert.False(said.Said[^1].Interrupt); // it cuts off nothing the battle or the scene says
        TheGameHasItsControls();
    }

    [Fact]
    public void AMapThatCantBeReadForAMomentIsNoChange()
    {
        OpenByKey();
        now = now with { Map = null };

        Keys(Down);

        Assert.True(list.IsOpen);
    }

    [Fact]
    public void AButtonAndAKeyHeldAsItClosesByItselfAreNoNewPress()
    {
        OpenByPad();
        Pad(PadDown);
        Keys(W);
        now = now with { InControl = false };

        Assert.Equal(0, Pad(PadDown));
        Assert.Empty(Keys(W));
        Assert.Equal(0, Pad(PadDown));

        TheGameHasItsControls();
    }

    // The shoulder taps replay a trigger pressed and let go alone (#811): not one pressed for the list.
    [Theory]
    [InlineData(LT)]
    [InlineData(LB)]
    public void AShoulderHeldAsItClosesIsNoTapWhenLetGo(int shoulder)
    {
        OpenByPad();
        Pad(shoulder);
        now = now with { InControl = false };
        Pad(shoulder);
        Assert.False(list.IsOpen);

        for (var read = 0; read < 10; read++)
        {
            Assert.Equal(0, Pad(0));
        }
        TheGameHasItsControls();
    }

    [Fact]
    public void WhatWasHeldAsItOpensIsLetGoForTheGame()
    {
        Assert.Equal([W], Keys(W));
        Assert.Equal(A, Pad(A));

        Assert.Empty(Keys(W, F1));

        Assert.Equal(0, Pad(A));
        Assert.Empty(Keys(W));
        Keys(W, Escape);
        Assert.Empty(Keys(W)); // still held from before: no new press
        TheGameHasItsControls();
    }

    [Fact]
    public void LosingTheWindowsFocusClosesIt()
    {
        OpenByKey();

        Assert.True(frame.PassesWindowMessage(KillFocus));
        Keys();

        Assert.Equal(Closed, Last);
        TheGameHasItsControls();
    }

    [Fact]
    public void AFocusLostWhileClosedDoesNotCloseTheNextOne()
    {
        frame.PassesWindowMessage(KillFocus);

        OpenByKey();
        Keys();

        Assert.True(list.IsOpen);
    }

    [Fact]
    public void ThePadThatDrivesItGoingAwayClosesItAndKeepsNothing()
    {
        OpenByPad();
        Pad(PadDown);

        Pad(0, made: false);
        Assert.True(list.IsOpen);
        clock += HeldInput.GoneAfter;
        Pad(0, made: false);

        Assert.Equal(Closed, Last);
        Assert.False(list.BlocksPad); // the button it held is not waited for
        Assert.Equal(A, Pad(A, pad: 1));
        Pad(0, pad: 1);
        TheGameHasItsControls();
    }

    // The game's own gaps of about 200 ms, on the pad and the keyboard at once
    // (docs/raw-sources/pad-read-return-session5-2026-11-17.md).
    private void Gap()
    {
        for (var read = 0; read < 12; read++)
        {
            Pad(0, made: false);
            frame.Keys([], made: false);
        }
    }

    [Fact]
    public void AGapInTheGamesReadsNeitherClosesNorReopensItAndIsNoNewPress()
    {
        Pad(LT | RT);
        Pad(LT | RT | Y);
        Gap();
        Assert.Equal(0, Pad(LT | RT | Y));
        Assert.True(list.IsOpen);
        Pad(0);
        Pad(B);
        Gap();
        Assert.Equal(0, Pad(B));
        Assert.Equal(2, said.Said.Count);
        TheGameHasItsControls();
    }

    [Fact]
    public void AKeyHeldThroughAGapIsNoNewPress()
    {
        Keys(F1);
        Gap();
        Keys(F1);
        Assert.True(list.IsOpen);
        Keys();
        Keys(Escape);
        Gap();
        Assert.Empty(Keys(Escape));
        Assert.Equal(2, said.Said.Count);
        TheGameHasItsControls();
    }

    // With no pad binding for the help key, PadChordAliases sends its key, and the raw chord only once the list is open.
    [Fact]
    public void AnOwnChordThatComesAsTheKeyOpensItForThePadAndDoesNotCloseIt()
    {
        ownChords = [LB | Y];
        device = InputDevice.Controller;
        Keys(F1);

        Assert.Equal(0, Pad(LB | Y));

        Assert.True(list.IsOpen);
        Assert.Equal("Keys in the field. Guide me: LB with Menu, 1 of 2", Last);
        Pad(0);
        Pad(LB | Y);
        Assert.Equal(Closed, Last);
    }

    [Fact]
    public void GettingTheControlsBackIsNoChange()
    {
        now = now with { InControl = false };
        OpenByKey();
        now = now with { InControl = true };

        Keys(Down);

        Assert.True(list.IsOpen);
    }

    // Steam Input's second pad reads as not made all the time (#225).
    [Fact]
    public void AnotherPadThatIsNotThereChangesNothing()
    {
        OpenByPad();

        Pad(0, pad: 1, made: false);

        Assert.True(list.IsOpen);
    }

    [Theory]
    [InlineData("""{ "speech": { "keyHelpList": false } }""")]
    [InlineData("""{ "speech": { "keyHelp": false } }""")]
    public void TurnedOffItGivesTheControlsBackAndStaysClosedWhenTurnedOnAgain(string off)
    {
        OpenByPad();

        settings.Load(off);

        Assert.Equal(A, Pad(A));
        Pad(0);
        TheGameHasItsControls();
        settings.Load("{}");
        Pad(0);
        TheGameHasItsControls();
    }

    [Theory]
    [InlineData("moment")]
    [InlineData("pages")]
    [InlineData("speech")]
    public void AFailureInItGivesTheControlsBack(string where)
    {
        OpenByPad();
        momentFails = where == "moment";
        pagesFail = where == "pages";
        said.Fails = where == "speech";

        // The other device's step makes the page again; each read asks the moment; each step speaks.
        Keys(Down);

        momentFails = pagesFail = said.Fails = false;
        TheGameHasItsControls();
    }

    [Fact]
    public void AFailureAsItOpensGivesTheControlsBack()
    {
        said.Fails = true;
        Pad(LT | RT);
        Pad(LT | RT | Y);

        said.Fails = false;
        Pad(0);
        TheGameHasItsControls();
    }

    [Fact]
    public void InTheTimedRunTheOldLineAnswersAndTheGameKeepsTheControls()
    {
        now = now with { TimedRun = true };

        Assert.Equal([W], Keys(W, F1));

        Assert.StartsWith("Keys in the field. Next thing: K, or LB with D-pad down on the pad.", Last);
        TheGameHasItsControls();
    }

    [Fact]
    public void WithTheListOffTheOldLineAnswers()
    {
        settings.Load("""{ "speech": { "keyHelpList": false } }""");

        Assert.Equal([W], Keys(W, F1));

        Assert.StartsWith("Keys in the field. Next thing: K", Last);
        TheGameHasItsControls();
    }

    private sealed class RecordingAnnouncer : IAnnouncer
    {
        public List<Announcement> Said { get; } = [];

        public bool Fails { get; set; }

        public void Announce(Announcement announcement)
        {
            if (Fails)
            {
                throw new InvalidOperationException();
            }
            Said.Add(announcement);
        }
    }

    // #2407: slash, the help's second key, opens and closes the list as F1 does.
    [Fact]
    public void SlashOpensAndClosesTheList()
    {
        settings.Load("""{ "speech": { "keyHelpList": true } }""");

        Assert.Empty(Keys(0xBF));
        Assert.True(list.BlocksKeys);
        Keys();
        Keys(0xBF);
        Keys();

        Assert.False(list.BlocksKeys);
    }

    // #2407: slash, the help's second key, opens and closes the list as F1 does.
    [Fact]
    public void SlashOpensAndClosesTheList()
    {
        settings.Load("""{ "speech": { "keyHelpList": true } }""");

        Assert.Empty(Keys(0xBF));
        Assert.True(list.BlocksKeys);
        Keys();
        Keys(0xBF);

        Assert.False(list.BlocksKeys);
    }
}
