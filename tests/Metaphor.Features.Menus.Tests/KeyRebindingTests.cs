using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>Changing a mod key in F2 (#1166, the maintainer's decisions of 2026-11-30): Enter or A asks for the new
/// key, the next press binds it and saves at once, Escape or B or 10 s cancel, a clash in the same place asks to swap,
/// and Delete or X, or "Reset all keys", put the defaults back.</summary>
[Trait("Category", "Unit")]
public sealed class KeyRebindingTests
{
    private const int F2 = 0x71;
    private const int F1 = 0x70;
    private const int Enter = 0x0D;
    private const int Escape = 0x1B;
    private const int Down = 0x28;
    private const int Up = 0x26;
    private const int Right = 0x27;
    private const int Delete = 0x2E;
    private const int Shift = 0xA0;
    private const int KeyJ = 0x4A;
    private const int KeyK = 0x4B;
    private const int KeyL = 0x4C;
    private const int KeyN = 0x4E;
    private const int KeyY = 0x59;
    private const int PadA = 0x4000;
    private const int PadB = 0x2000;
    private const int PadX = 0x8000;
    private const int PadView = 0x0001;
    private const int L3 = 0x0002;
    private const int R3 = 0x0004;

    private static readonly BoundKey OpenKey = new("menus", "settingsMenuKey", F2);

    private static readonly IReadOnlyList<KeyEntry> Entries =
    [
        new(KeyPlaces.Battle, MenusFeature.Menus, new("Next enemy", new("battle", "enemyNextKey", KeyK))),
        new(KeyPlaces.Field, MenusFeature.Menus, new("Next thing nearby", new("field", "nextKey", KeyK))),
        new(KeyPlaces.Battle, MenusFeature.Menus, new("Enemy before", new("battle", "enemyPreviousKey", KeyJ))),
        new(KeyPlaces.Anywhere | KeyPlaces.SettingsMenu, MenusFeature.KeyHelp, new(
            "Say the keys", new("menus", "helpKey", F1), new("menus", "helpButton", 0x1000),
            new("menus", "chordButtons", 0x0300))),
        new(KeyPlaces.Anywhere, MenusFeature.SettingsMenu, new("Open the mod's settings", OpenKey)),
        new(KeyPlaces.Menu, MenusFeature.Menus, new(
            "Read the details", new("menus", "detailsKey", 0x46), new("menus", "detailsButtons", R3))
        {
            ButtonRebindable = true,
        }),
        new(KeyPlaces.Battle, MenusFeature.Menus, new(
            "Every enemy's HP", Button: new("battle", "enemyHpButton", 0x1000),
            Hold: new("battle", "enemyHoldButtons", 0x0400))),
        new(KeyPlaces.Menu, MenusFeature.Menus, new(
            "Bookmark", Button: new("menus", "bookmarkButtons", PadView), Hold: new("menus", "bookmarkHoldButtons", 0x0100))),
        new(KeyPlaces.Menu, MenusFeature.Menus, new("Read back the name",new("menus", "nameReadBackKey", 0x52))
        {
            WithCtrl = true,
        }),
        new(KeyPlaces.Menu, MenusFeature.Menus, new("Turn automatic speech on or off", new("dialogue", "readerKey", 0x51))),
        new(KeyPlaces.Dialogue, MenusFeature.Menus, new("Turn automatic speech on or off", new("dialogue", "readerKey", 0x51))),
        new(KeyPlaces.SettingsMenu, MenusFeature.SettingsMenu, new(
            "Say what the setting does", new("menus", "detailsKey", 0x46), new("menus", "detailsButtons", R3))),
    ];

    private readonly RecordingAnnouncer said = new();
    private readonly SettingsReloader settings =
        new(new SilentAnnouncer(), SettingCatalogue.Of<MenusFeature>(), _ => { });
    private readonly TextStore store = new();
    private long now = 1_000;
    private SettingsMenu? built;

    private KeyRebinding Rebinding { get; } = new(Entries, [OpenKey], _ => null);

    private SettingsMenu Menu => built ??= new SettingsMenu(
        () => Rebinding.Rows, () => settings.Current, new SettingsEditor(store, settings).Set, said,
        () => SettingsMenuBindings.Default, () => MenuBindings.Default, () => true, _ => false)
    {
        SaveAll = new SettingsEditor(store, settings).SetAll,
        MillisecondsNow = () => now,
    };

    private string Last => said.Said[^1].Text;

    private void Press(params int[] keys)
    {
        Menu.Keys(keys);
        Menu.Keys([]);
    }

    private void Button(int button)
    {
        Menu.Pad(0, button, made: true);
        Menu.Pad(0, 0, made: true);
    }

    // The binding in force: the file's, else its default.
    private int Bound(string group, string name) => Entries.SelectMany(entry => entry.Key.Bindings)
        .First(binding => binding.Group == group && binding.Name == name).From(settings.Current);

    // Opens F2 and moves down to the row at <paramref name="row"/>.
    private void Focus(int row)
    {
        Press(F2);
        for (var i = 0; i < row; i++)
        {
            Press(Down);
        }
    }

    [Fact]
    public void EachKeyAndSinglePadButtonHasARowSayingItsPlace()
    {
        // The pad chord rows (#1188) are PadChordRebindingTests'.
        var lines = Rebinding.Rows.Where(row => row is not PadChordRow)
            .Select(row => $"{row.Spoken}, {row.Value(settings.Current)}").ToList();

        Assert.Equal(
            [
                "Next enemy, K, in battle",
                "Next thing nearby, K, in the field",
                "Enemy before, J, in battle",
                "Say the keys, F1, anywhere",
                "Read the details, F, in menus and the settings menu",
                "Read the details on the pad, R3, in menus and the settings menu",
                "Turn automatic speech on or off, Q, in menus and dialogue",
                "Reset all keys, press Enter or A",
            ],
            lines);
    }

    [Fact]
    public void RowsSitInSubGroupsByWhereTheyWork() =>
        Assert.Equal(
            ["keyRows.battle", "keyRows.field", "keyRows.battle", "keyRows.menus", "keyRows.menus", "keyRows.menus",
                "keyRows.menus", SettingsLayout.ResetAllKeysKey],
            Rebinding.Rows.Where(row => row is not PadChordRow).Select(row => row.Key));

    [Fact]
    public void EnterAsksForTheKeyAndTheNextPressBindsAndSavesIt()
    {
        Focus(0);

        Press(Enter);
        Assert.Equal("Press the new key for Next enemy.", Last);
        Press(KeyL);

        Assert.Equal("Next enemy, L, saved.", Last);
        Assert.Equal(KeyL, Bound("battle", "enemyNextKey"));
        Assert.Contains("\"enemyNextKey\": \"L\"", store.Text, StringComparison.Ordinal);
        Assert.True(Menu.IsOpen);
    }

    [Fact]
    public void AModifierAloneIsNotBoundAndTheCaptureWaits()
    {
        Focus(0);
        Press(Enter);

        Press(Shift);
        Press(KeyL);

        Assert.Equal(KeyL, Bound("battle", "enemyNextKey"));
    }

    [Fact]
    public void EscapeCancelsWithoutClosingTheMenu()
    {
        Focus(0);
        Press(Enter);

        Press(Escape);

        Assert.Equal("Nothing changed.", Last);
        Assert.True(Menu.IsOpen);
        Assert.Equal(KeyK, Bound("battle", "enemyNextKey"));
        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public void TenSecondsWithoutAPressCancel()
    {
        Focus(0);
        Press(Enter);

        now += 9_999;
        Menu.Keys([]);
        Assert.Equal("Press the new key for Next enemy.", Last);
        now += 1;
        Menu.Keys([]);

        Assert.Equal("Nothing changed.", Last);
        Press(KeyL);
        Assert.Equal(KeyK, Bound("battle", "enemyNextKey"));
    }

    [Fact]
    public void TheSameKeyInAnotherPlaceIsFine()
    {
        Focus(1);
        Press(Enter);

        Press(KeyJ);

        Assert.Equal("Next thing nearby, J, saved.", Last);
        Assert.Equal(KeyJ, Bound("field", "nextKey"));
    }

    [Fact]
    public void AClashInTheSamePlaceAsksAndYesSwapsInOneWrite()
    {
        Focus(2);
        Press(Enter);

        Press(KeyK);
        Assert.Equal("K is Next enemy. Swap them? Yes or no. Y or N, or A or B on a pad.", Last);
        Press(KeyY);

        Assert.Equal("Enemy before, K, and Next enemy, J, saved.", Last);
        Assert.Equal(KeyK, Bound("battle", "enemyPreviousKey"));
        Assert.Equal(KeyJ, Bound("battle", "enemyNextKey"));
        Assert.Equal(1, store.Writes);
    }

    [Fact]
    public void NoToTheSwapChangesNothing()
    {
        Focus(2);
        Press(Enter);
        Press(KeyK);

        Press(KeyN);

        Assert.Equal("Nothing changed.", Last);
        Assert.Equal(KeyJ, Bound("battle", "enemyPreviousKey"));
        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public void AKeyThatWorksAnywhereClashesWithEveryPlace()
    {
        Focus(2);
        Press(Enter);

        Press(F1);

        Assert.Equal("F1 is Say the keys. Swap them? Yes or no. Y or N, or A or B on a pad.", Last);
    }

    // Review of #1166: one key, two actions in its places: no single swap fixes both, so nothing changes.
    [Fact]
    public void AKeyTwoActionsUseWhereItWorksChangesNothing()
    {
        Focus(3);
        Press(Enter);

        Press(KeyK);

        Assert.Equal("K is Next enemy and Next thing nearby. Nothing changed.", Last);
        Assert.Equal(F1, Bound("menus", "helpKey"));
    }

    // Review of #1166: the swap would give Say the keys K, which Next thing nearby uses in the field.
    [Fact]
    public void ASwapThatWouldClashAgainChangesNothing()
    {
        Focus(0);
        Press(Enter);

        Press(F1);

        Assert.Equal("F1 is Say the keys, and K is Next thing nearby, so they can't swap. Nothing changed.", Last);
        Assert.Equal(0, store.Writes);
    }

    // Review of #1166: a key that works in F2 can't take the menu's own keys, directly or by a swap.
    [Fact]
    public void AKeyThatWorksInTheMenuCantTakeItsOwnKeys()
    {
        Focus(3);
        Press(Enter);
        Press(Down);
        Assert.Equal("Down is one of the settings menu's own keys. Nothing changed.", Last);
        Assert.Equal(F1, Bound("menus", "helpKey"));

        Press(Down);
        Press(Down);
        Button(PadA);
        Button(PadA);
        Assert.Equal("A is one of the settings menu's own keys. Nothing changed.", Last);
    }

    [Fact]
    public void ASwapCantGiveAMenuKeyToAKeyThatWorksInTheMenu()
    {
        Focus(2);
        Press(Enter);
        Press(Down);
        Assert.Equal("Enemy before, Down, saved.", Last);

        Press(Enter);
        Press(F1);

        Assert.Equal("F1 is Say the keys, which can't take Down, one of the settings menu's own keys. Nothing changed.",
            Last);
    }

    [Fact]
    public void AKeyPressedWithTheEnterThatStartsTheWaitIsNotBound()
    {
        Focus(0);

        Press(Enter, KeyL);

        Assert.Equal("Press the new key for Next enemy.", Last);
        Assert.Equal(KeyK, Bound("battle", "enemyNextKey"));
    }

    // A Ctrl key and a key whose feature is off claim nothing, as at load.
    [Fact]
    public void ACtrlKeyOrAnOffFeaturesKeyIsNoClash()
    {
        const string HelpOff = """{ "speech": { "keyHelp": false } }""";
        store.Write(HelpOff);
        settings.Load(HelpOff);
        Focus(6);
        Press(Enter);
        Press(0x52);
        Assert.Equal("Turn automatic speech on or off, R, saved.", Last);

        for (var i = 0; i < 6; i++)
        {
            Press(Up);
        }
        Press(Enter);
        Press(F1);
        Assert.Equal("Next enemy, F1, saved.", Last);
    }

    [Fact]
    public void WhileTheMenuWaitsTheControlsAheadOfItLeaveTheReadAndTheHeldKeyAfter()
    {
        var help = new CountingControls();
        var pause = new RebindingPause(help, () => Menu.TakesEveryKey);
        Focus(0);
        Press(Enter);

        Assert.Equal([F1], pause.Keys([F1]));
        Menu.Keys([F1]);
        Assert.Equal(0, help.Reads);
        Assert.False(Menu.TakesEveryKey);
        Assert.Equal([F1], pause.Keys([F1]));
        Assert.Equal(1, help.Reads);
        Assert.Empty(help.Last);
        pause.Keys([]);
        pause.Keys([F1]);
        Assert.Equal([F1], help.Last);
    }

    private sealed class CountingControls : Metaphor.Core.Input.IInputControls
    {
        public int Reads { get; private set; }

        public IReadOnlyList<int> Last { get; private set; } = [];

        public int Pad(int pad, int buttons, bool made) => buttons;

        public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
        {
            Reads++;
            Last = keys;
            return keys;
        }
    }

    [Fact]
    public void AClashWithAKeyThatCantMoveChangesNothing()
    {
        Focus(0);
        Press(Enter);

        Press(F2);

        Assert.Equal("F2 is Open the mod's settings, which can't be changed here. Nothing changed.", Last);
        Assert.True(Menu.IsOpen);
        Assert.Equal(KeyK, Bound("battle", "enemyNextKey"));
    }

    [Fact]
    public void APadRowTakesTheNextButtonAndBCancels()
    {
        Focus(5);
        Button(PadA);
        Assert.Equal("Press the new button for Read the details.", Last);

        Press(KeyL);
        Button(PadB);
        Assert.Equal("Nothing changed.", Last);

        Button(PadA);
        Button(L3);
        Assert.Equal("Read the details, L3, saved.", Last);
        Assert.Equal(L3, Bound("menus", "detailsButtons"));
        Assert.Contains("\"detailsButtons\": \"LS\"", store.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void DeleteOrXPutsARowBackToItsDefault()
    {
        Focus(0);
        Press(Enter);
        Press(KeyL);

        Press(Delete);
        Assert.Equal("Next enemy, back to K.", Last);
        Assert.Equal(KeyK, Bound("battle", "enemyNextKey"));

        Press(Enter);
        Press(KeyL);
        Button(PadX);
        Assert.Equal("Next enemy, back to K.", Last);
        Assert.Equal(KeyK, Bound("battle", "enemyNextKey"));
    }

    [Fact]
    public void ResetAllAsksFirstThenPutsEveryKeyBackInOneWrite()
    {
        Focus(0);
        Press(Enter);
        Press(KeyL);
        var writes = store.Writes;
        // "Reset all keys" is the last row, after the pad chord rows (#1188).
        for (var i = 0; i < Rebinding.Rows.Count - 1; i++)
        {
            Press(Down);
        }

        Press(Enter);
        Assert.Equal("Put every key back to its default? Yes or no. Y or N, or A or B on a pad.", Last);
        Press(KeyY);

        Assert.Equal("Every key back to its default, saved.", Last);
        Assert.Equal(KeyK, Bound("battle", "enemyNextKey"));
        Assert.Equal(R3, Bound("menus", "detailsButtons"));
        Assert.Equal(writes + 1, store.Writes);
    }

    // Review of #1213: a default another action has since taken must not leave two actions on one key in one place.
    [Fact]
    public void ResetAllUnbindsTheKeyWhoseDefaultTheOpenKeyNowHas()
    {
        Focus(0);
        Press(Enter);
        Press(KeyL);
        Assert.True(new SettingsEditor(store, settings).Set(["keys", "menus", "settingsMenuKey"], "\"K\""));
        for (var i = 0; i < Rebinding.Rows.Count - 1; i++)
        {
            Press(Down);
        }

        Press(Enter);
        Press(KeyY);

        Assert.Equal("Reset all keys. Next enemy is unbound: K is used by Open the mod's settings.", Last);
        Assert.Equal(0, Bound("battle", "enemyNextKey"));
        Assert.Equal(KeyK, Bound("menus", "settingsMenuKey"));
        Assert.Equal(KeyJ, Bound("battle", "enemyPreviousKey"));
    }

    // Review of #1213: R3 alone would also fire the bookmark chord's first press, so it is a clash in the same place.
    [Fact]
    public void ASingleButtonInsideAChordInTheSamePlaceClashes()
    {
        Focus(5);
        Button(PadA);

        Button(PadView);

        Assert.Equal("View is Bookmark, which can't be changed here. Nothing changed.", Last);
        Assert.Equal(R3, Bound("menus", "detailsButtons"));
    }

    [Fact]
    public void LeftAndRightOnAKeyRowSayItAndWriteNothing()
    {
        Focus(0);

        Press(Right);

        Assert.Equal("K, in battle", Last);
        Assert.Equal(0, store.Writes);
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
