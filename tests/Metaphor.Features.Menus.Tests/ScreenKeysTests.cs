using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The screen keys key (#1029): F11 says the game's keys for the screen the player is on, with the player's
/// bindings, then the mod's keys for that screen; a menu screen can say the same line as it opens.</summary>
[Trait("Category", "Unit")]
public sealed class ScreenKeysTests
{
    private const int F11 = 0x7A;

    private static readonly Screen Main = new("Main menu", "RootMenuChoice@ope@ui@app");
    private static readonly Screen Items = new("Item", "ItemChoice@ope@ui@app");

    private readonly RecordingAnnouncer said = new();
    private readonly List<KeyEntry> keys =
    [
        new(KeyPlaces.Menu, MenusFeature.Menus, new("Details", new BoundKey("menus", "detailsKey", 0x72))),
        new(KeyPlaces.Field, MenusFeature.Menus, new("Nearby", new BoundKey("field", "nearbyKey", 0x4E))),
        new(KeyPlaces.Battle, MenusFeature.Menus, new("Status", new BoundKey("battle", "statusKey", 0x42))),
        new(KeyPlaces.SettingsMenu, MenusFeature.SettingsMenu, new("Move") { Fixed = "Up and Down" }),
        new(KeyPlaces.Anywhere, MenusFeature.MarkKey, new("Mark", new BoundKey("report", "markKey", 0x77))),
    ];

    private KeyPlaces places = KeyPlaces.None;
    private bool onMainMenu;
    private bool open = true;
    private BoundKeys bound = BoundKeys.Defaults;

    private KeyHelp Help() => new(
        keys, () => ModSettings.Defaults.WithTesting(true), new RecordingAnnouncer(), () => SettingsMenuBindings.Default,
        () => places);

    private ScreenKeys Build() => new(
        Help(),
        [
            new(KeyPlaces.Menu, GamePrompts.MainMenu, () => onMainMenu),
            new(KeyPlaces.Field, GamePrompts.Field),
            new(KeyPlaces.Battle, GamePrompts.Battle),
            new(KeyPlaces.Menu, GamePrompts.Menu),
        ],
        bound, said, () => F11);

    [Fact]
    public void InTheFieldTheKeySaysTheGamesKeysThenTheMods()
    {
        var screenKeys = Build();

        Assert.Empty(screenKeys.Keys([F11]));

        Assert.Equal(
            GamePrompts.Field.Line(BoundKeys.Defaults) + " Keys in the field. Nearby: N.",
            Assert.Single(said.Said).Text);
        Assert.StartsWith("Game keys in the field. Move: W, A, S and D. Talk or check: E. Map: M.", said.Said[0].Text);
    }

    // #1787: LT and RT held, then B, says the same; B is hidden while held, and alone reaches the game.
    [Fact]
    public void TheTriggersWithBSayTheScreensKeys()
    {
        const int triggers = 0x0100 | 0x0200;
        const int b = 0x2000;
        var screenKeys = new ScreenKeys(
            Help(), [new(KeyPlaces.Field, GamePrompts.Field)], bound, said, () => F11,
            () => MenuKeys.ChordButtons.Default, () => MenuKeys.ScreenKeysButton.Default);

        Assert.Equal(b, screenKeys.Pad(0, b, made: true));
        screenKeys.Pad(0, triggers, made: true);
        Assert.Equal(triggers, screenKeys.Pad(0, triggers | b, made: true));

        Assert.StartsWith("Game keys in the field.", Assert.Single(said.Said).Text);

        // In the mod's settings menu B is the menu's own close button: the chord does nothing and hides nothing.
        places = KeyPlaces.SettingsMenu;
        var inMenu = new ScreenKeys(
            Help(), [new(KeyPlaces.Field, GamePrompts.Field)], bound, said, () => F11,
            () => MenuKeys.ChordButtons.Default, () => MenuKeys.ScreenKeysButton.Default);
        inMenu.Pad(0, triggers, made: true);
        Assert.Equal(triggers | b, inMenu.Pad(0, triggers | b, made: true));
        Assert.Single(said.Said);
    }

    [Fact]
    public void AScreenOfItsOwnComesBeforeItsPlace()
    {
        places = KeyPlaces.Menu;
        onMainMenu = true;

        Assert.Equal(
            "Game keys on the main menu. Choose: Space. Close the menu: C. Archetype Tree: F. Keys in menus. Details: F3.",
            Build().Line());
    }

    [Fact]
    public void AnyOtherMenuSaysTheMenusKeys()
    {
        places = KeyPlaces.Menu;

        Assert.StartsWith("Game keys in menus. Choose: Space. Back: C. Keys in menus.", Build().Line());
    }

    [Fact]
    public void TheGameKeysFollowThePlayersBindings()
    {
        places = KeyPlaces.Menu;
        bound = new BoundKeys(
            () => new Dictionary<int, ActionBinding> { [4] = new(0, 0, 0x0D) }, code => code == 0x0D ? "Enter" : null);

        Assert.StartsWith("Game keys in menus. Choose: Enter. Back: C.", Build().Line());
    }

    [Fact]
    public void InABattleItSaysTheWheelsKeys()
    {
        places = KeyPlaces.Battle;

        Assert.StartsWith("Game keys in a battle. Archetype: E.", Build().Line());
        Assert.EndsWith("Keys in battle. Status: B.", Build().Line());
    }

    [Fact]
    public void ABattlesListJustClosedStillSaysTheWheelsKeys()
    {
        places = KeyPlaces.Battle | KeyPlaces.Menu;

        Assert.StartsWith("Game keys in a battle.", Build().Line());
    }

    [Fact]
    public void ChapterOnesScreensComeBeforeTheirPlaces()
    {
        var entries = ScreenKeys.ChapterOne(() => null, () => null, () => null);

        Assert.Equal(
            ["NameEntryTyping", "NameEntryConfirm", "TravelMap", "ArchetypeDetails", "ArchetypeTree", "Settings", "MainMenu",
                "Points", "ShopSell", "ShopBuy", "Party", "Status", "EquipmentMembers", "EquipmentSlots",
                "EquipmentArchetypes", "ItemArchetypes", "Calendar", "QuestDetail", "ShopQuantity", "Followers",
                "Dialogue", "Battle", "Menu", "Field"],
            entries.Select(entry => entry.Prompts.Id));
        Assert.All(entries.Take(20), entry => Assert.NotNull(entry.Here));
        Assert.All(entries.Skip(20), entry => Assert.Null(entry.Here));
    }

    [Theory]
    [InlineData(0, "Game keys in the settings.")]
    [InlineData(1, "Game keys on the main menu.")]
    [InlineData(2, "Game keys in menus.")]
    [InlineData(3, "Game keys on the points screen.")]
    [InlineData(4, "Game keys on the points screen.")]
    public void ChapterOneTellsTheGamesSettingsAndMainMenuByTheirScreen(int which, string expected)
    {
        places = KeyPlaces.Menu;
        string?[] classes = [SettingsFocus.Screens[0].ScreenClass, MainMenuFocus.Screen.ScreenClass, Items.ScreenClass,
            LevelUpFocus.Screen.ScreenClass, StatusPointsFocus.Screen.ScreenClass];
        var screenKeys = new ScreenKeys(
            Help(), ScreenKeys.ChapterOne(() => null, () => null, () => classes[which]), bound, said, () => F11);

        Assert.StartsWith(expected, screenKeys.Line());
    }

    // #1029: each camp and shop screen, told by its class, says its own set's keys, not the menus' Choose and Back.
    [Theory]
    [InlineData("StatusCharaSelChoice@ope@ui@app", "Game keys on the Party screen. Details: F.")]
    [InlineData("StatusMenuChoice@ope@ui@app", "Game keys on the Status page.")]
    [InlineData("EquipCharaSelChoice@ope@ui@app", "Game keys on the Equipment screen.")]
    [InlineData("EquipPartsChoice@ope@ui@app", "Game keys on the equipment slots.")]
    [InlineData("EquipMenuClassChange@ope@ui@app", "Game keys on the equipment archetypes.")]
    [InlineData("ItemMenuClassSelectChoice@ope@ui@app", "Game keys on the item's archetype list.")]
    [InlineData("CalendarChoice@ope@ui@app", "Game keys on the Calendar.")]
    [InlineData("CampQuestDetailChoice@ope@ui@app", "Game keys on an opened quest.")]
    [InlineData("PurchaseNumSelectChoice@ope@ui@app", "Game keys on the shop's quantity box.")]
    [InlineData("CooperationMenuChoice@ope@ui@app", "Game keys on the Followers screen.")]
    [InlineData("ItemShopMenuChoice@ope@ui@app", "Game keys in menus.")]
    public void ChapterOneTellsEachCampScreenByItsClass(string screenClass, string expected)
    {
        places = KeyPlaces.Menu;
        var screenKeys = new ScreenKeys(
            Help(), ScreenKeys.ChapterOne(() => null, () => null, () => screenClass), bound, said, () => F11);

        Assert.StartsWith(expected, screenKeys.Line());
    }

    // The shop's list says Select only while it sells (set 102 to sell, 103 to buy).
    [Theory]
    [InlineData(true, "Game keys on the shop's Sell list. Choose: Space. Back: C. Switch Tabs: 1 and 3. Select: H.")]
    [InlineData(false, "Game keys on the shop's list. Choose: Space. Back: C. Switch Tabs: 1 and 3. Available")]
    public void TheShopsListSaysSelectOnlyWhileItSells(bool selling, string expected)
    {
        places = KeyPlaces.Menu;
        var screenKeys = new ScreenKeys(
            Help(),
            ScreenKeys.ChapterOne(() => null, () => null, () => "ItemShopChoice@ope@ui@app", selling: () => selling),
            bound, said, () => F11);

        Assert.StartsWith(expected, screenKeys.Line());
    }

    private bool treeTakesInput;
    private string? currentClass;

    private ScreenKeys WithTree() => new(
        Help(),
        ScreenKeys.ChapterOne(() => null, () => null, () => currentClass, onTree: () => treeTakesInput), bound, said,
        () => F11);

    // #1029: the tree has no cursor, so the class stays the details page's after Back; the tree taking input tells it.
    [Fact]
    public void BackFromTheDetailsPageTheTreeSaysItsOwnKeysAgain()
    {
        places = KeyPlaces.Menu;
        var screenKeys = WithTree();
        currentClass = CursorScreens.AcademiaDetailsClass;

        Assert.StartsWith("Game keys on the archetype details page. Archetype Explanation: F.", screenKeys.Line());
        treeTakesInput = true;
        Assert.StartsWith(
            "Game keys on the Archetype Tree. Study Archetype, or Channel Archetype once studied: Space.",
            screenKeys.Line());
        treeTakesInput = false;
        currentClass = Items.ScreenClass;
        Assert.StartsWith("Game keys in menus.", screenKeys.Line());
    }

    // The study confirm and the class change have cursors of their own, and the tree may read as taking input behind.
    [Theory]
    [InlineData("AcademiaClassDetailLearnChoice@ope@ui@app")]
    [InlineData("AcademiaClassChangeConfirm@ope@ui@app")]
    public void TheTreesOverlaysNeverGetTheTreesKeys(string overlay)
    {
        places = KeyPlaces.Menu;
        treeTakesInput = true;
        currentClass = overlay;

        Assert.StartsWith("Game keys in menus.", WithTree().Line());
    }

    // The tip says each screen's keys as it opens: the page's own, and never the tree's from its last frame.
    [Fact]
    public void OnOpenThePageSaysItsOwnKeysAndNoOverlayTheTrees()
    {
        places = KeyPlaces.Menu;
        treeTakesInput = true;
        bound = new BoundKeys(
            () => new Dictionary<int, ActionBinding>
            {
                [GameActions.Confirm.Id] = new(0x4000, 0, 0x20),
                [GameActions.Cancel.Id] = new(0x2000, 0, 0x43),
                [GameActions.Details.Id] = new(0x1000, 0, 0x46),
            },
            _ => null);
        var screenKeys = WithTree();
        var onOpen = new ScreenKeysOnOpen(
            () => screenKeys.GameTip(InputDevice.Keyboard), said, () => open, TitleMenuFocus.Screen, Tips(), _ => true);

        currentClass = CursorScreens.AcademiaDetailsClass;
        onOpen.Observe(new ScreenEvent(
            ScreenChange.Entered, new("Archetype details", currentClass), currentClass, Index: 0));
        currentClass = "AcademiaClassDetailLearnChoice@ope@ui@app";
        onOpen.Observe(new ScreenEvent(ScreenChange.Entered, new("Study", currentClass), currentClass, Index: 0));
        currentClass = "AcademiaClassChangeConfirm@ope@ui@app";
        onOpen.Observe(new ScreenEvent(ScreenChange.Entered, new("Change", currentClass), currentClass, Index: 0));

        Assert.Equal(
            ["Game keys on the archetype details page. Archetype Explanation: F. Back: C.",
                "Game keys in menus. Choose: Space. Back: C."],
            said.Said.Select(line => line.Text));
    }

    [Fact]
    public void TheModsSettingsMenuSaysOnlyItsOwnKeys()
    {
        places = KeyPlaces.SettingsMenu;

        Assert.Equal("Keys in the settings menu. Move: Up and Down.", Build().Line());
    }

    [Fact]
    public void AnotherKeyReachesTheGame()
    {
        var screenKeys = Build();

        Assert.Equal([0x57], screenKeys.Keys([0x57]));
        Assert.Empty(said.Said);
    }

    [Fact]
    public void HeldDownItSaysTheLineOnce()
    {
        var screenKeys = Build();

        screenKeys.Keys([F11]);
        screenKeys.Keys([F11]);
        screenKeys.Keys([]);

        Assert.Single(said.Said);
        Assert.True(said.Said[0].Interrupt);
    }

    // The tips' file in memory, and the speech's progress as the test sets it.
    private string? file = "{}";
    private readonly Progress progress = new();
    private InputDevice? device = InputDevice.Controller;

    private ModSettings Current => ModSettings.Parse(file, SettingCatalogue.Empty, _ => { });

    private TipStore Tips(bool listening = false) => new(
        () => Current,
        (path, value) =>
        {
            file = Metaphor.Core.Settings.SettingsText.Set(file, path, value);
            return file is not null;
        },
        listening ? progress : null);

    private static BoundKeys Pads(int confirm, int cancel) => new(
        () => new Dictionary<int, ActionBinding>
        {
            [GameActions.Confirm.Id] = new(confirm, 0, 0x20),
            [GameActions.Cancel.Id] = new(cancel, 0, 0x43),
        },
        _ => null);

    private string? up;

    private ScreenKeysOnOpen OnOpen(TipStore tips)
    {
        var screenKeys = Build();
        return new ScreenKeysOnOpen(() => screenKeys.GameTip(device), said, () => open, TitleMenuFocus.Screen, tips, shown => shown.ScreenClass == up);
    }

    // #2490: a tip held back is asked whether its own screen is still up.
    [Fact]
    public void ATipFitsOnlyWhileItsOwnScreenIsUp()
    {
        places = KeyPlaces.Menu;
        bound = Pads(0x4000, 0x2000);
        open = true;
        OnOpen(Tips()).Observe(Event(Items));
        var tip = Assert.Single(said.Said).Tip!;

        up = Items.ScreenClass;
        Assert.True(tip.Fits());
        up = "CommonTalkChoice@ope@ui@app";
        Assert.False(tip.Fits());
    }

    // #2101: the level-up points follow a battle, where the menus read closed.
    [Fact]
    public void TheLevelUpPointsSayTheirKeysWithTheMenusClosed()
    {
        places = KeyPlaces.Menu;
        bound = Pads(0x4000, 0x2000);
        open = false;
        var onOpen = OnOpen(Tips());

        onOpen.Observe(Event(Items));
        Assert.Empty(said.Said);
        onOpen.Observe(Event(LevelUpFocus.Screen) with { LevelUp = Points(distributing: false) });
        Assert.Empty(said.Said);
        onOpen.Observe(Event(LevelUpFocus.Screen, ScreenChange.ValueChanged) with { LevelUp = Points(distributing: true) });

        Assert.Single(said.Said);
    }

    private static LevelUpPoints Points(bool distributing)
    {
        var bytes = new byte[LevelUpPoints.Length];
        bytes[0x45] = distributing ? (byte)1 : (byte)0;
        bytes[0x50] = bytes[0x78] = LevelUpPoints.Stats;
        return LevelUpPoints.Of(bytes)!;
    }

    // Nothing leaves the level-up points, so back in the field they are still the menus' last screen.
    [Fact]
    public void ThePointsKeysAreNotSaidOnceTheScreenIsGone()
    {
        places = KeyPlaces.Field;
        var shown = true;
        var screenKeys = new ScreenKeys(
            Help(), ScreenKeys.ChapterOne(() => null, () => null, () => LevelUpFocus.Screen.ScreenClass, _ => shown), bound,
            said, () => F11);

        Assert.StartsWith("Game keys on the points screen.", screenKeys.Line());
        shown = false;
        Assert.StartsWith("Game keys in the field.", screenKeys.Line());
    }

    [Fact]
    public void OnOpenEachMenuScreenSaysItsLineOnceQueuedInThePadsNames()
    {
        places = KeyPlaces.Menu;
        bound = Pads(0x4000, 0x2000);
        var onOpen = OnOpen(Tips());

        onMainMenu = true;
        onOpen.Observe(Event(Main));
        onMainMenu = false;
        onOpen.Observe(Event(Items));
        onMainMenu = true;
        onOpen.Observe(Event(Main));

        Assert.Equal(
            ["Game keys on the main menu. Choose: A. Close the menu: B.", "Game keys in menus. Choose: A. Back: B."],
            said.Said.Select(line => line.Text));
        Assert.All(said.Said, line => Assert.False(line.Interrupt));
    }

    [Fact]
    public void AfterAKeyPressItNamesKeyboardKeysAndASwapIsFollowed()
    {
        places = KeyPlaces.Menu;
        bound = Pads(0x2000, 0x4000);
        var onOpen = OnOpen(Tips());

        device = InputDevice.Controller;
        onOpen.Observe(Event(Items));
        device = InputDevice.Keyboard;
        onOpen.Observe(Event(Items));

        Assert.Equal(
            ["Game keys in menus. Choose: B. Back: A.", "Game keys in menus. Choose: Space. Back: C."],
            said.Said.Select(line => line.Text));
        Assert.Contains("screen-keys:Menu:keys", Current.HeardTips);
    }

    [Fact]
    public void OnOpenSaysTheGameKeysOnlyNotTheModsWhichAreATip()
    {
        places = KeyPlaces.Menu;
        bound = Pads(0x4000, 0x2000);
        var onOpen = OnOpen(Tips());

        onOpen.Observe(Event(Items));

        var line = Assert.Single(said.Said).Text;
        Assert.StartsWith("Game keys in menus.", line, StringComparison.Ordinal);
        Assert.DoesNotContain("Details", line, StringComparison.Ordinal);
    }

    // A test fails without each: first opening only.
    [Fact]
    public void ANewOpeningDoesNotSayTheHeardLineAgainUntilTheTipsAreReplayed()
    {
        places = KeyPlaces.Menu;
        bound = Pads(0x4000, 0x2000);
        var tips = Tips();
        var onOpen = OnOpen(tips);

        onOpen.Observe(Event(Items));
        open = false;
        onOpen.Observe(Event(Items, ScreenChange.Left));
        open = true;
        onOpen.Observe(Event(Items));
        Assert.Single(said.Said);

        tips.Replay();
        onOpen.Observe(Event(Items));

        Assert.Equal(2, said.Said.Count);
    }

    // A test fails without it: marked heard only once spoken in full.
    [Fact]
    public void ALineCutBeforeItWasSpokenIsNotMarkedHeardAndIsSaidAgainNextLaunch()
    {
        places = KeyPlaces.Menu;
        bound = Pads(0x4000, 0x2000);
        progress.Speaking = true;
        var tips = Tips(listening: true);
        OnOpen(tips).Observe(Event(Items));

        progress.CutNow();
        tips.Tick();

        Assert.Empty(Current.HeardTips);
        OnOpen(Tips()).Observe(Event(Items));
        Assert.Equal(2, said.Said.Count);
        Assert.Contains("screen-keys:Menu:pad", Current.HeardTips);
    }

    [Fact]
    public void WithoutALiveMapOrADeviceItSaysNothingAndKeepsTheTipForLater()
    {
        places = KeyPlaces.Menu;
        var onOpen = OnOpen(Tips());

        onOpen.Observe(Event(Items)); // the map is unread: a default would be a guess
        bound = Pads(0x4000, 0x2000);
        device = null;
        OnOpen(Tips()).Observe(Event(Items));

        Assert.Empty(said.Said);
        Assert.Empty(Current.HeardTips);
    }

    [Fact]
    public void OnOpenSaysNothingOnTheTitleScreenOrForAFocusMove()
    {
        places = KeyPlaces.Menu;
        var onOpen = OnOpen(Tips());

        onOpen.Observe(Event(TitleMenuFocus.Screen));
        onOpen.Observe(Event(Items, ScreenChange.FocusMoved));

        Assert.Empty(said.Said);
    }

    private sealed class Progress : ISpeechProgress
    {
        public bool? Speaking { get; set; }

        public long Cuts { get; private set; }

        public void CutNow() => Cuts++;

        public bool? IsSpeaking() => Speaking;
    }

    private static ScreenEvent Event(Screen screen, ScreenChange change = ScreenChange.Entered) =>
        new(change, screen, screen.ScreenClass, Index: 0);

    // #2407: Backspace, the screen keys' second key.
    [Fact]
    public void BackspaceSaysTheScreensKeys()
    {
        var screenKeys = new ScreenKeys(
            Help(), [new(KeyPlaces.Field, GamePrompts.Field)], bound, said, () => F11,
            second: () => MenuKeys.ScreenKeysSecondKey.Default);

        Assert.Empty(screenKeys.Keys([0x08]));

        Assert.StartsWith("Game keys in the field.", Assert.Single(said.Said).Text);
    }
}
