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
            "Game keys on the main menu. Choose: Space. Close the menu: C. Keys in menus. Details: F3.",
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
            ["NameEntryTyping", "NameEntryConfirm", "TravelMap", "Settings", "MainMenu", "Dialogue", "Battle", "Menu",
                "Field"],
            entries.Select(entry => entry.Prompts.Id));
        Assert.All(entries.Take(5), entry => Assert.NotNull(entry.Here));
        Assert.All(entries.Skip(5), entry => Assert.Null(entry.Here));
    }

    [Theory]
    [InlineData(0, "Game keys in the settings.")]
    [InlineData(1, "Game keys on the main menu.")]
    [InlineData(2, "Game keys in menus.")]
    public void ChapterOneTellsTheGamesSettingsAndMainMenuByTheirScreen(int which, string expected)
    {
        places = KeyPlaces.Menu;
        string?[] classes = [SettingsFocus.Screens[0].ScreenClass, MainMenuFocus.Screen.ScreenClass, Items.ScreenClass];
        var screenKeys = new ScreenKeys(
            Help(), ScreenKeys.ChapterOne(() => null, () => null, () => classes[which]), bound, said, () => F11);

        Assert.StartsWith(expected, screenKeys.Line());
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

    [Fact]
    public void OnOpenEachMenuScreenSaysItsLineOncePerOpeningQueued()
    {
        places = KeyPlaces.Menu;
        var screenKeys = Build();
        var onOpen = new ScreenKeysOnOpen(screenKeys.GameLine, said, () => open, TitleMenuFocus.Screen);

        onMainMenu = true;
        onOpen.Observe(Event(Main));
        onMainMenu = false;
        onOpen.Observe(Event(Items));
        onMainMenu = true;
        onOpen.Observe(Event(Main));

        Assert.Equal(2, said.Said.Count);
        Assert.StartsWith("Game keys on the main menu.", said.Said[0].Text);
        Assert.StartsWith("Game keys in menus.", said.Said[1].Text);
        Assert.All(said.Said, line => Assert.False(line.Interrupt));
    }

    [Fact]
    public void OnOpenSaysTheGameKeysOnlyNotTheModsWhichAreATip()
    {
        places = KeyPlaces.Menu;
        var onOpen = new ScreenKeysOnOpen(Build().GameLine, said, () => open, TitleMenuFocus.Screen);

        onOpen.Observe(Event(Items));

        var line = Assert.Single(said.Said).Text;
        Assert.StartsWith("Game keys in menus.", line, StringComparison.Ordinal);
        Assert.DoesNotContain("Details", line, StringComparison.Ordinal);
    }

    [Fact]
    public void OnOpenANewOpeningSaysTheLinesAgain()
    {
        places = KeyPlaces.Menu;
        var onOpen = new ScreenKeysOnOpen(Build().GameLine, said, () => open, TitleMenuFocus.Screen);

        onOpen.Observe(Event(Items));
        open = false;
        onOpen.Observe(Event(Items, ScreenChange.Left));
        open = true;
        onOpen.Observe(Event(Items));

        Assert.Equal(2, said.Said.Count);
    }

    [Fact]
    public void OnOpenSaysNothingOnTheTitleScreenOrForAFocusMove()
    {
        places = KeyPlaces.Menu;
        var onOpen = new ScreenKeysOnOpen(Build().GameLine, said, () => open, TitleMenuFocus.Screen);

        onOpen.Observe(Event(TitleMenuFocus.Screen));
        onOpen.Observe(Event(Items, ScreenChange.FocusMoved));

        Assert.Empty(said.Said);
    }

    private static ScreenEvent Event(Screen screen, ScreenChange change = ScreenChange.Entered) =>
        new(change, screen, screen.ScreenClass, Index: 0);
}
