using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>Setting an action's own pad chords in F2, from the pad (#1188, the maintainer's conditions on the issue):
/// A on the row, hold the buttons and let go; up to two, a third replaces the older; B alone cancels, B with others is
/// part of the chord; a single button is refused; a clash with another mod key where both work is refused, one with the
/// game's pad bindings asks to keep it; X clears them, and so does "Reset all keys"; they persist in the file.</summary>
[Trait("Category", "Unit")]
public sealed class PadChordRebindingTests
{
    private const int F2 = 0x71;
    private const int Down = 0x28;
    private const int Up = 0x26;
    private const int Escape = 0x1B;
    private const int Enter = 0x0D;
    private const int KeyK = 0x4B;
    private const int KeyN = 0x4E;
    private const int KeyP = 0x50;
    private const int KeyY = 0x59;
    private const int PadA = 0x4000;
    private const int PadB = 0x2000;
    private const int PadX = 0x8000;
    private const int PadY = 0x1000;
    private const int LB = 0x0400;
    private const int RB = 0x0800;
    private const int LT = 0x0100;
    private const int DpadUp = 0x0010;
    private const int RT = 0x0200;
    private const int View = 0x0001;
    private const int L3 = 0x0002;
    private long now = 1_000;

    private static readonly BoundKey OpenKey = new("menus", "settingsMenuKey", F2);

    private static readonly IReadOnlyList<KeyEntry> Entries =
    [
        new(KeyPlaces.Battle, MenusFeature.Menus, new(
            "Next enemy", new("battle", "nextKey", KeyK), new("battle", "nextButton", DpadUp), new("battle", "holdButtons", LT))),
        new(KeyPlaces.Battle, MenusFeature.Menus, new("Pick a target", null, new("battle", "pickButtons", LB | RB))),
        new(KeyPlaces.Field, MenusFeature.Menus, new("Say where you are", new("field", "placeKey", KeyP))),
        new(KeyPlaces.Anywhere, MenusFeature.SettingsMenu, new(
            "Open the mod's settings", OpenKey, new("menus", "settingsMenuButton", View), new("menus", "chordButtons", LT | RT))),
        new(KeyPlaces.Battle, MenusFeature.Menus, new("Battle status", null, new("battle", "statusButtons", L3))
        {
            ButtonRebindable = true,
        }),
    ];

    private static readonly BoundKey NextChord1 = new("battle", "nextButtonChord1Buttons", 0);
    private static readonly BoundKey NextChord2 = new("battle", "nextButtonChord2Buttons", 0);

    private readonly RecordingAnnouncer said = new();
    private readonly SettingsReloader settings =
        new(new SilentAnnouncer(), SettingCatalogue.Of<MenusFeature>(), _ => { });
    private readonly TextStore store = new();
    private SettingsMenu? built;
    private KeyRebinding? rebinding;

    private KeyRebinding Rebinding => rebinding ??= new(Entries, [OpenKey], _ => null, BoundKeys.Defaults);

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

    private void Pad(params int[] reads)
    {
        foreach (var buttons in reads)
        {
            Menu.Pad(0, buttons, made: true);
        }
    }

    private int at;

    // Opens F2 unless open, and moves to the chord row of the action that does what is given.
    private void Focus(string does) =>
        FocusRow(Rebinding.Rows.ToList().FindIndex(each => each is PadChordRow chord && chord.Does == does));

    private void FocusRow(int row)
    {
        Assert.True(row >= 0);
        if (!Menu.IsOpen)
        {
            Press(F2);
        }
        for (; at < row; at++)
        {
            Press(Down);
        }
        for (; at > row; at--)
        {
            Press(Up);
        }
    }

    // A on the focused row, then the chord pressed one button at a time and let go together; a question about the
    // game's own use of its buttons (nearly every button is one of the game's somewhere) answered Yes with A.
    private void Capture(int first, int second, bool keep = true)
    {
        Pad(PadA, 0, first, first | second, 0);
        if (keep && Last.EndsWith("Keep it? Yes or no. Y or N, or A or B on a pad.", StringComparison.Ordinal))
        {
            Pad(PadA, 0);
        }
    }

    [Fact]
    public void HoldingTheButtonsThenLettingGoSavesTheChordAndSaysItsButtons()
    {
        Focus("Next enemy");
        Pad(PadA, 0);
        Assert.Equal("Hold the buttons for Next enemy, then let go. B alone cancels.", Last);

        Pad(LB, LB | PadY, PadY);
        Assert.Equal(0, NextChord1.From(settings.Current));
        Pad(0);
        Assert.StartsWith("LB and Y is also the game's ", Last, StringComparison.Ordinal);
        Pad(PadA, 0);

        Assert.Equal("Next enemy, LB and Y, saved.", Last);
        Assert.Equal(LB | PadY, NextChord1.From(settings.Current));
        Assert.Contains("\"nextButtonChord1Buttons\"", store.Text, StringComparison.Ordinal);
        Assert.Contains("\"LB+Y\"", store.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ASecondChordTakesTheSecondSlotAndAThirdReplacesTheOlder()
    {
        Focus("Next enemy");
        Capture(LB, PadY);
        Capture(RB, PadY);

        Assert.Equal(LB | PadY, NextChord1.From(settings.Current));
        Assert.Equal(RB | PadY, NextChord2.From(settings.Current));
        var row = Rebinding.Rows.OfType<PadChordRow>().First(each => each.Does == "Next enemy");
        Assert.Equal("LB and Y, and RB and Y", row.Value(settings.Current));

        Capture(LT, PadA);

        Assert.Equal("Next enemy, LT and A, saved, in place of LB and Y.", Last);
        Assert.Equal(RB | PadY, NextChord1.From(settings.Current));
        Assert.Equal(LT | PadA, NextChord2.From(settings.Current));
    }

    [Fact]
    public void BAloneCancelsAndBWithOthersIsPartOfTheChord()
    {
        Focus("Next enemy");
        Pad(PadA, 0, PadB, 0);

        Assert.Equal("Nothing changed.", Last);
        Assert.Equal(0, NextChord1.From(settings.Current));
        Assert.True(Menu.IsOpen);

        Capture(PadB, PadY);

        Assert.Equal("Next enemy, B and Y, saved.", Last);
        Assert.Equal(PadB | PadY, NextChord1.From(settings.Current));
    }

    [Fact]
    public void EscapeCancelsAndOneButtonIsRefused()
    {
        Focus("Next enemy");
        Pad(PadA, 0);
        Press(Escape);
        Assert.Equal("Nothing changed.", Last);

        Pad(PadA, 0, PadY, 0);

        Assert.Equal("Y is one button; a chord needs two or more. Nothing changed.", Last);
        Assert.Equal(0, NextChord1.From(settings.Current));
    }

    [Fact]
    public void AChordAnotherModKeyUsesWhereBothWorkIsRefusedButElsewhereIsFine()
    {
        Focus("Next enemy");
        Capture(LB, RB);

        Assert.Equal("LB and RB is Pick a target. Nothing changed.", Last);
        Assert.Equal(0, NextChord1.From(settings.Current));

        // Say where you are works in the field, where Pick a target doesn't.
        Focus("Say where you are");
        Capture(LB, RB);
        Assert.Equal("Say where you are, LB and RB, saved.", Last);

        // And a chord of the player's own claims it where its action works: opening the settings works anywhere.
        Focus("Next enemy");
        Capture(LB, PadY);
        Focus("Open the mod's settings");
        Capture(LB, PadY);
        Assert.Equal("LB and Y is Next enemy. Nothing changed.", Last);
    }

    // #1739: the D-pad steps the battle's Formation cursor, which the game repeats, and a chord with no held-back button
    // hands its first button to the game, so it is refused rather than asked about.
    [Fact]
    public void AChordWithAButtonTheGameRepeatsIsRefused()
    {
        Focus("Next enemy");
        Capture(DpadUp, PadY, keep: false);

        Assert.Contains("the game's Formation in a battle, which the game holds or repeats", Last,
            StringComparison.Ordinal);
        Assert.EndsWith("Nothing changed.", Last, StringComparison.Ordinal);
        Assert.Equal(0, NextChord1.From(settings.Current));
    }

    [Fact]
    public void AChordHoldingAGamePadButtonWhereTheActionWorksAsksToKeepIt()
    {
        Focus("Next enemy");
        Capture(PadX, PadY, keep: false);

        Assert.StartsWith("X and Y is also the game's ", Last, StringComparison.Ordinal);
        Assert.Contains("the game's Melee in a battle", Last, StringComparison.Ordinal);
        Assert.EndsWith("Keep it? Yes or no. Y or N, or A or B on a pad.", Last, StringComparison.Ordinal);
        Assert.Equal(0, NextChord1.From(settings.Current));

        Press(KeyN);
        Assert.Equal("Nothing changed.", Last);
        Assert.Equal(0, NextChord1.From(settings.Current));

        Capture(PadX, PadY, keep: false);
        Pad(PadA, 0);
        Assert.Equal("Next enemy, X and Y, saved.", Last);
        Assert.Equal(PadX | PadY, NextChord1.From(settings.Current));
    }

    [Fact]
    public void XClearsTheChordsAndResetAllKeysDoesToo()
    {
        Focus("Next enemy");
        Capture(LB, PadY);
        Pad(PadX, 0);

        Assert.Equal("Next enemy, your pad chords cleared; its own keys still work.", Last);
        Assert.Equal(0, NextChord1.From(settings.Current));

        Pad(PadX, 0);
        Assert.Equal("Next enemy has no pad chords of yours. Nothing changed.", Last);

        Capture(LB, PadY);
        FocusRow(Rebinding.Rows.Count - 1);
        Press(Enter);
        Press(KeyY);
        Assert.Equal(0, NextChord1.From(settings.Current));
    }

    [Fact]
    public void ChordsPersistInTheSettingsFile()
    {
        Focus("Next enemy");
        Capture(LB, PadY);
        Capture(RB, PadY);

        var reloaded = new SettingsReloader(new SilentAnnouncer(), SettingCatalogue.Of<MenusFeature>(), _ => { });
        reloaded.Load(store.Text);

        Assert.Equal(LB | PadY, NextChord1.From(reloaded.Current));
        Assert.Equal(RB | PadY, NextChord2.From(reloaded.Current));
    }

    // Review: a chord inside another mod chord would take it whole, so LT and RT anywhere would shut the way into F2.
    [Fact]
    public void AChordInsideAnotherModChordIsRefused()
    {
        Focus("Say where you are");
        Capture(LT, RT);

        Assert.Equal("LT and RT is Open the mod's settings. Nothing changed.", Last);
        Assert.Equal(0, new BoundKey("field", "placeKeyChord1Buttons", 0).From(settings.Current));
    }

    // Review: a single-button key row can't take a button inside the player's own chord where both work.
    [Fact]
    public void AKeyRowsButtonInsideAPlayerChordIsRefused()
    {
        Focus("Next enemy");
        Capture(LB, PadY);
        FocusRow(Rebinding.Rows.ToList().FindIndex(row => row is KeyBindingRow { Binding.Name: "statusButtons" }));
        Pad(PadA, 0, PadY, 0);

        Assert.Equal("Y is in your pad chord for Next enemy. Nothing changed.", Last);
        Assert.Equal(L3, new BoundKey("battle", "statusButtons", L3).From(settings.Current));
    }

    // Review: a second pad's idle read is no letting go of the first pad's chord.
    [Fact]
    public void ASecondPadsIdleReadsDoNotEndTheChord()
    {
        Focus("Next enemy");
        Pad(PadA, 0);
        Menu.Pad(0, LB, made: true);
        Menu.Pad(1, 0, made: true);
        Menu.Pad(0, LB | PadY, made: true);
        Menu.Pad(1, 0, made: true);
        Menu.Pad(0, 0, made: true);
        Pad(PadA, 0);

        Assert.Equal("Next enemy, LB and Y, saved.", Last);
        Assert.Equal(LB | PadY, NextChord1.From(settings.Current));
    }

    [Fact]
    public void TheWaitDoesNotRunOutWhileAChordIsHeldButDoesWhenNothingIs()
    {
        Focus("Next enemy");
        Pad(PadA, 0, LB);
        now += SettingsMenu.CaptureMilliseconds + 1;
        Pad(LB | PadY, 0, PadA, 0);
        Assert.Equal("Next enemy, LB and Y, saved.", Last);

        Pad(PadA, 0);
        now += SettingsMenu.CaptureMilliseconds + 1;
        Pad(0);
        Assert.Equal("Nothing changed.", Last);
        Assert.Equal(0, NextChord2.From(settings.Current));
    }

    private sealed class TextStore : ISettingsStore
    {
        public string? Text { get; private set; }

        public string? Read() => Text;

        public void Write(string text) => Text = text;
    }
}
