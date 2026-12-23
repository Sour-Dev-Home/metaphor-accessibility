using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>#1207: a mod key rebound onto a key a game action holds, where the mod key and the game action are live
/// together, says so and asks to keep it; a key the game holds only elsewhere is saved as before. Also said once when
/// the game's bindings are first read, for a saved key the game has since taken. The game's actions and where each is
/// live are <see cref="GamePrompts"/>' (Melee F in battle, Map M in the field, Confirm Space in menus and dialogue).
/// </summary>
[Trait("Category", "Unit")]
public sealed class GameKeyClashRebindingTests
{
    private const int F2 = 0x71;
    private const int Enter = 0x0D;
    private const int Down = 0x28;
    private const int KeyF = 0x46;
    private const int KeyJ = 0x4A;
    private const int KeyM = 0x4D;
    private const int KeyN = 0x4E;
    private const int KeyZ = 0x5A;
    private const int KeyY = 0x59;
    private const int Space = 0x20;

    private static readonly BoundKey OpenKey = new("menus", "settingsMenuKey", F2);
    private static readonly BoundKey BattleBinding = new("battle", "pickKey", KeyJ);
    private static readonly BoundKey FieldBinding = new("field", "pickKey", KeyJ);

    private static readonly IReadOnlyList<KeyEntry> Entries =
    [
        new(KeyPlaces.Battle, MenusFeature.Menus, new("Pick a target", BattleBinding)),
        new(KeyPlaces.Field, MenusFeature.Menus, new("Pick a thing", FieldBinding)),
        new(KeyPlaces.Anywhere, MenusFeature.SettingsMenu, new("Open the mod's settings", OpenKey)),
    ];

    private readonly RecordingAnnouncer said = new();
    private readonly SettingsReloader settings =
        new(new SilentAnnouncer(), SettingCatalogue.Of<MenusFeature>(), _ => { });
    private readonly TextStore store = new();
    private Dictionary<int, ActionBinding> game = [];
    private SettingsMenu? built;
    private InputDevice? device;
    private KeyRebinding? rebinding;

    private BoundKeys Keys => new(() => game, _ => null);

    private KeyRebinding Rebinding => rebinding ??= new(Entries, [OpenKey], _ => null, Keys);

    private SettingsMenu Menu => built ??= new SettingsMenu(
        () => Rebinding.Rows, () => settings.Current, new SettingsEditor(store, settings).Set, said,
        () => SettingsMenuBindings.Default, () => MenuBindings.Default, () => true, _ => false)
    {
        MillisecondsNow = () => Environment.TickCount64,
        SaveAll = new SettingsEditor(store, settings).SetAll,
        Device = () => device,
    };

    private string Last => said.Said[^1].Text;

    private void Press(params int[] keys)
    {
        Menu.Keys(keys);
        Menu.Keys([]);
    }

    private int Bound(BoundKey binding) => binding.From(settings.Current);

    private int at = -1;

    // Opens F2 once, moves down to the row (0 battle, 1 field; never back up) and presses code on it.
    private void Rebind(int row, int code)
    {
        if (at < 0)
        {
            Press(F2);
            at = 0;
        }
        for (; at < row; at++)
        {
            Press(Down);
        }
        Press(Enter);
        Press(code);
    }

    [Fact]
    public void AKeyTheGameHoldsInTheSameContextWarnsAndNamesTheActionAndPlace()
    {
        Rebind(0, KeyF);

        Assert.Equal("F is also the game's Melee in a battle. Keep it? Yes or no. Y or N, or A or B on a pad.", Last);
        Assert.Equal(KeyJ, Bound(BattleBinding));
        Assert.Equal(0, store.Writes);
    }

    [Theory]
    [InlineData(InputDevice.Keyboard, "Y or N.")]
    [InlineData(InputDevice.Controller, "A or B.")]
    public void TheQuestionNamesTheAnswerKeysOfTheDeviceInUseAndAsksAgainWithThem(InputDevice used, string keys)
    {
        device = used;
        Rebind(0, KeyF);

        Assert.EndsWith($"Keep it? Yes or no. {keys}", Last, StringComparison.Ordinal);
        Press(KeyJ);
        Assert.EndsWith($"Keep it? Yes or no. {keys}", Last, StringComparison.Ordinal);
    }

    [Fact]
    public void YesKeepsTheKeyAndNoLeavesTheOldOne()
    {
        Rebind(0, KeyF);
        Press(KeyY);

        Assert.Equal("Pick a target, F, saved.", Last);
        Assert.Equal(KeyF, Bound(BattleBinding));

        Press(Enter);
        Press(KeyJ);
        Press(Enter);
        Press(KeyF);
        Press(KeyN);

        Assert.Equal("Nothing changed.", Last);
        Assert.Equal(KeyJ, Bound(BattleBinding));
    }

    [Fact]
    public void NoLetsThePlayerPickAgainWithNothingWritten()
    {
        Rebind(0, KeyF);
        Press(KeyN);

        Assert.Equal("Nothing changed.", Last);
        Assert.Equal(0, store.Writes);

        Press(Enter);
        Press(KeyZ);

        Assert.Equal("Pick a target, Z, saved.", Last);
        Assert.Equal(KeyZ, Bound(BattleBinding));
    }

    [Fact]
    public void ADifferentContextDoesNotWarn()
    {
        // F is Melee in battle, not in the field; M is Map in the field, not in battle.
        Rebind(0, KeyM);
        Assert.Equal("Pick a target, M, saved.", Last);

        Rebind(1, KeyF);
        Assert.Equal("Pick a thing, F, saved.", Last);
    }

    [Fact]
    public void ARemappedGameActionWarnsAtItsNewKeyAndNotItsOld()
    {
        game = new() { [GameActions.Melee.Id] = new ActionBinding(0, 0, KeyZ) };

        Rebind(0, KeyF);
        Assert.Equal("Pick a target, F, saved.", Last);

        Press(Enter);
        Press(KeyZ);
        Assert.Equal("Z is also the game's Melee in a battle. Keep it? Yes or no. Y or N, or A or B on a pad.", Last);
    }

    [Fact]
    public void WithoutTheGameBindingsNothingIsChecked()
    {
        rebinding = new(Entries, [OpenKey], _ => null);

        Rebind(0, KeyF);

        Assert.Equal("Pick a target, F, saved.", Last);
    }

    [Fact]
    public void ASavedKeyTheGameHasTakenIsSaidOnceWhenTheBindingsAreFirstRead()
    {
        var live = false;
        game = new() { [GameActions.Melee.Id] = new ActionBinding(0, 0, KeyJ) };
        var load = new GameKeyClashOnLoad(
            () => Entries, () => settings.Current, new(() => live ? game : null, _ => null), _ => null, said, TitleMenuFocus.Screen);
        var screen = new Screen("Main menu", "RootMenuChoice@ope@ui@app");
        var entered = new ScreenEvent(ScreenChange.Entered, screen, screen.ScreenClass, Index: 0);

        load.Observe(entered);
        Assert.Empty(said.Said);

        live = true;
        load.Observe(entered);
        load.Observe(entered);

        var line = Assert.Single(said.Said);
        Assert.Equal("Pick a target is saved as J. That is also the game's Melee in a battle.", line.Text);
        Assert.False(line.Interrupt);
    }

    // #2490: said together, the lines replaced each other in the speech policy, and a dropped one never came back.
    [Fact]
    public void SeveralTakenKeysAreOneSetAndOneDroppedUnsaidIsSaidAtTheNextScreen()
    {
        game = new()
        {
            [GameActions.Melee.Id] = new ActionBinding(0, 0, KeyJ),
            [GameActions.FieldMap.Id] = new ActionBinding(0, 0, KeyJ),
        };
        var load = new GameKeyClashOnLoad(
            () => Entries, () => settings.Current, new(() => game, _ => null), _ => null, said, TitleMenuFocus.Screen);
        var screen = new Screen("Main menu", "RootMenuChoice@ope@ui@app");
        var entered = new ScreenEvent(ScreenChange.Entered, screen, screen.ScreenClass, Index: 0);

        load.Observe(entered);
        Assert.Equal(2, said.Said.Count);
        Assert.NotNull(said.Said[0].Set);
        Assert.Same(said.Said[0].Set, said.Said[1].Set);

        said.Said[1].OnDropped!();
        load.Observe(entered);
        load.Observe(entered);

        Assert.Equal(3, said.Said.Count);
        Assert.Equal(said.Said[1].Text, said.Said[2].Text);
    }

    [Fact]
    public void TheTitleScreenSaysNothingAndTheNextScreenSaysIt()
    {
        game = new() { [GameActions.Melee.Id] = new ActionBinding(0, 0, KeyJ) };
        var load = new GameKeyClashOnLoad(
            () => Entries, () => settings.Current, new(() => game, _ => null), _ => null, said, TitleMenuFocus.Screen);
        var title = TitleMenuFocus.Screen;
        var menu = new Screen("Main menu", "RootMenuChoice@ope@ui@app");

        load.Observe(new ScreenEvent(ScreenChange.Entered, title, title.ScreenClass, Index: 0));
        Assert.Empty(said.Said);

        load.Observe(new ScreenEvent(ScreenChange.Entered, menu, menu.ScreenClass, Index: 0));
        Assert.Single(said.Said);
    }

    [Fact]
    public void ALoadWithNoClashSaysNothing()
    {
        var load = new GameKeyClashOnLoad(
            () => Entries, () => settings.Current, new(() => game, _ => null), _ => null, said, TitleMenuFocus.Screen);
        var screen = new Screen("Main menu", "RootMenuChoice@ope@ui@app");

        load.Observe(new ScreenEvent(ScreenChange.Entered, screen, screen.ScreenClass, Index: 0));

        Assert.Empty(said.Said);
        Assert.Equal(Space, GameActions.Confirm.DefaultKey);
    }

    private sealed class TextStore : ISettingsStore
    {
        public string? Text { get; private set; }

        public int Writes { get; private set; }

        public string? Read() => Text;

        public void Write(string text)
        {
            Writes++;
            Text = text;
        }
    }
}
