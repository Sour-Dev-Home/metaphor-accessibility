using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>#1739: F2 against the game's keys marked tap-only or held. A key that shares by hold or tap
/// (<see cref="ModKey.HoldOrTap"/>) takes a tap-only game key without asking and says how it shares; no key takes one
/// the game holds or repeats (the battle cursor's W, <see cref="GameKeyUses"/>); the load warns a shared key only of a
/// held one. The game's keys are its defaults (Melee F and the cursor's W in a battle).</summary>
[Trait("Category", "Unit")]
public sealed class SharedKeyRebindingTests
{
    private const int F2 = 0x71;
    private const int Enter = 0x0D;
    private const int Down = 0x28;
    private const int KeyF = 0x46;
    private const int KeyJ = 0x4A;
    private const int KeyK = 0x4B;
    private const int KeyW = 0x57;

    private static readonly BoundKey OpenKey = new("menus", "settingsMenuKey", F2);
    private static readonly BoundKey SharedBinding = new("battle", "memberKey", KeyJ);
    private static readonly BoundKey PlainBinding = new("battle", "pickKey", KeyK);

    private static readonly IReadOnlyList<KeyEntry> Entries =
    [
        new(KeyPlaces.Battle, MenusFeature.Menus, new("Say a member", SharedBinding) { HoldOrTap = true }),
        new(KeyPlaces.Battle, MenusFeature.Menus, new("Pick a target", PlainBinding)),
        new(KeyPlaces.Anywhere, MenusFeature.SettingsMenu, new("Open the mod's settings", OpenKey)),
    ];

    private readonly RecordingAnnouncer said = new();
    private readonly SettingsReloader settings =
        new(new SilentAnnouncer(), SettingCatalogue.Of<MenusFeature>(), _ => { });
    private readonly TextStore store = new();
    private SettingsMenu? built;
    private int at = -1;

    private SettingsMenu Menu => built ??= new SettingsMenu(
        () => new KeyRebinding(Entries, [OpenKey], _ => null, BoundKeys.Defaults).Rows, () => settings.Current,
        new SettingsEditor(store, settings).Set, said, () => SettingsMenuBindings.Default, () => MenuBindings.Default,
        () => true, _ => false)
    {
        MillisecondsNow = () => Environment.TickCount64,
        SaveAll = new SettingsEditor(store, settings).SetAll,
    };

    private string Last => said.Said[^1].Text;

    private void Press(int key)
    {
        Menu.Keys([key]);
        Menu.Keys([]);
    }

    // Opens F2 once, moves down to the row (0 shared, 1 plain; never back up) and presses code on it.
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
    public void ASharedKeyTakesATapOnlyGameKeyWithoutAskingAndSaysHowItShares()
    {
        Rebind(0, KeyF);

        Assert.Equal("Say a member, F, saved. Hold it; a tap is the game's Melee in a battle.", Last);
        Assert.Equal(KeyF, SharedBinding.From(settings.Current));
    }

    [Fact]
    public void ASharedKeyOnAFreeKeyIsSavedAsAnyOther()
    {
        Rebind(0, 0x5A);

        Assert.Equal("Say a member, Z, saved.", Last);
    }

    [Fact]
    public void ASharedKeyNeverTakesAKeyTheGameHoldsOrRepeats()
    {
        Rebind(0, KeyW);

        Assert.Equal(
            "W is the game's Move the cursor in a battle, which the game holds or repeats, so it can't be shared. " +
            "Nothing changed.", Last);
        Assert.Equal(KeyJ, SharedBinding.From(settings.Current));
        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public void APlainKeyNeverTakesAKeyTheGameHoldsOrRepeats()
    {
        Rebind(1, KeyW);

        Assert.StartsWith("W is the game's Move the cursor in a battle, which", Last, StringComparison.Ordinal);
        Assert.Equal(KeyK, PlainBinding.From(settings.Current));
        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public void APlainKeyOnATapOnlyGameKeyStillAsks()
    {
        Rebind(1, KeyF);

        Assert.StartsWith("F is also the game's Melee in a battle. Keep it? Yes or no.", Last, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLoadWarnsASharedKeyOnlyOfAKeyTheGameHolds()
    {
        settings.Load("""{ "keys": { "battle": { "memberKey": "F", "pickKey": "F" } } }""");
        var load = new GameKeyClashOnLoad(() => Entries, () => settings.Current, Live(), _ => null, said, TitleMenuFocus.Screen);
        var screen = new Screen("Main menu", "RootMenuChoice@ope@ui@app");

        load.Observe(new ScreenEvent(ScreenChange.Entered, screen, screen.ScreenClass, Index: 0));

        Assert.Equal(["Pick a target is saved as F. That is also the game's Melee in a battle."], said.Said.Select(line => line.Text));
    }

    // The game's bindings as read live, all at their defaults.
    private static BoundKeys Live() => new(() => new Dictionary<int, ActionBinding>(), _ => null);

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
