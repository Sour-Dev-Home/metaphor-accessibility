using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The mod's spoken settings menu (#754, the maintainer's decisions of 2026-11-23): F2 or the chord opens it,
/// focus says the row, Left and Right change and save at once, F reads more, Escape or B closes, and while it is open
/// the game gets nothing.</summary>
[Trait("Category", "Unit")]
public sealed class SettingsMenuTests
{
    private const int F2 = 0x71;
    private const int F = 0x72;
    private const int Escape = 0x1B;
    private const int Up = 0x26;
    private const int Down = 0x28;
    private const int Right = 0x27;
    private const int Left = 0x25;
    private const int Shift = 0xA0;
    private const int PageDown = 0x22;
    private const int W = 0x57;
    private const int LT = 0x0100;
    private const int RT = 0x0200;
    private const int View = 0x0001;
    private const int PadB = 0x2000;
    private const int PadDown = 0x0040;
    private const int PadA = 0x4000;
    private const int Enter = 0x0D;

    private readonly RecordingAnnouncer said = new();
    private readonly SettingsReloader settings =
        new(new SilentAnnouncer(), SettingCatalogue.Of<MenusFeature>(), _ => { });
    private readonly TextStore store = new();
    private bool positions = true;
    private bool firstFocusOnly;
    private SettingsMenu? built;

    private SettingsMenu Menu => built ??= new SettingsMenu(
        () => [
            .. PlayerSettings.GeneralSettings,
            new ToggleSetting("Speech", "Menus", "The `title` menu.", ["speech", "menus"],
                now => now.IsOn(MenusFeature.Menus)),
            new ToggleSetting("Speech", "Equipment menu", "Gear.", ["speech", "equipmentMenu"],
                now => now.IsOn(CampMenusFeature.EquipmentMenu)) { Testing = true },
            new KeySetting(PlayerSettings.Keys, "Repeat the last line", _ => "R"),
        ],
        () => settings.Current, new SettingsEditor(store, settings).Set, said,
        () => SettingsMenuBindings.Default, () => MenuBindings.Default, () => true,
        firstFocus => positions || (firstFocusOnly && firstFocus))
    {
        MillisecondsNow = () => Environment.TickCount64,
        SayIntro = () => sayIntro,
        QuietGame = () => quietGame,
        Volume = volume,
    };

    private bool sayIntro;
    private bool quietGame;
    private readonly CountingDuck volume = new();

    private string Last => said.Said[^1].Text;

    // Each key pressed and let go, as the game reads it.
    private IReadOnlyList<int> Press(params int[] keys)
    {
        var handed = Menu.Keys(keys);
        Menu.Keys([]);
        return handed;
    }

    // The game's own input gaps (docs/raw-sources/pad-read-return-session5-2026-11-17.md): a B or an Escape held through
    // one as the menu closed is no new press for the game (#2074).
    [Fact]
    public void AButtonOrKeyHeldThroughAGapStaysKept()
    {
        Press(F2);
        Menu.Pad(0, PadB, made: true);
        Menu.Pad(0, 0, made: false);
        Assert.Equal(0, Menu.Pad(0, PadB, made: true));
        Menu.Pad(0, 0, made: true);

        Press(F2);
        Menu.Keys([Escape]);
        Menu.KeysUnread();
        Menu.Keys([]);
        Assert.Empty(Menu.Keys([Escape]));
        Assert.False(Menu.IsOpen);
    }

    [Fact]
    public void F2OpensItAndSaysItsNameTheSectionAndTheRow()
    {
        Assert.Empty(Menu.Keys([F2]));

        Assert.True(Menu.IsOpen);
        Assert.Equal("Mod settings. General. Voiced lines, auto, 1 of 3", Last);
        Assert.True(said.Said[^1].Interrupt);
        Assert.True(Menu.BlocksKeys);
        Assert.True(Menu.BlocksPad);
    }

    [Fact]
    public void ClosedItHandsEveryReadOnAndBlocksNothing()
    {
        Assert.Equal([W], Menu.Keys([W]));
        Assert.Equal(PadDown, Menu.Pad(0, PadDown, made: true));
        Assert.False(Menu.BlocksKeys);
        Assert.False(Menu.BlocksPad);
        Assert.Empty(said.Said);
    }

    [Fact]
    public void WithPositionsOnFirstFocusTheOpeningRowSaysItsPositionAndTheNextDoesNot()
    {
        positions = false;
        firstFocusOnly = true;

        Press(F2);
        Assert.Equal("Mod settings. General. Voiced lines, auto, 1 of 3", Last);

        Press(Down);
        Assert.Equal("Update check, on", Last);
    }

    [Fact]
    public void WithPositionsOffARowIsItsNameAndValue()
    {
        positions = false;

        Press(F2);

        Assert.Equal("Mod settings. General. Voiced lines, auto", Last);
    }

    [Fact]
    public void UpAndDownMoveAndASectionIsNamedWhenCrossed()
    {
        Press(F2);

        Press(Down);
        Assert.Equal("Update check, on, 2 of 3", Last);
        Press(Down);
        Press(Down);
        Assert.Equal("Speech. Menus, on, 1 of 2", Last);
        Press(Down);
        Assert.Equal("Equipment menu, on, testing, 2 of 2", Last);
        Press(Up);
        Assert.Equal("Menus, on, 1 of 2", Last);
    }

    [Fact]
    public void PageDownJumpsToTheNextSection()
    {
        Press(F2);

        Press(PageDown);
        Assert.Equal("Speech. Menus, on, 1 of 2", Last);
        Press(PageDown);
        Assert.Equal("Keys. Repeat the last line, R, 1 of 1", Last);
    }

    // #1098: a long section's rows in sub-groups. Page Down and RT step through the sub-groups, saying the section on
    // entering it and the sub-group on entering that; Shift with Page Down and RB still jump a whole section; the
    // position counts within the sub-group.
    private SettingsMenu Grouped() => new(
        () => [
            .. PlayerSettings.GeneralSettings,
            Speech("Dialogue", "Dialogue"),
            Speech("Narration", "Dialogue"),
            Speech("Battle hits", "Battle"),
            new KeySetting(PlayerSettings.Keys, "Repeat the last line", _ => "R"),
        ],
        () => settings.Current, new SettingsEditor(store, settings).Set, said,
        () => SettingsMenuBindings.Default, () => MenuBindings.Default, () => true,
        firstFocus => positions || (firstFocusOnly && firstFocus))
    {
        MillisecondsNow = () => Environment.TickCount64,
    };

    private static ToggleSetting Speech(string spoken, string group) =>
        new("Speech", spoken, "", ["speech", spoken], _ => true) { SubGroup = group };

    private static void Tap(SettingsMenu menu, params int[] keys)
    {
        menu.Keys(keys);
        menu.Keys([]);
    }

    [Fact]
    public void PageDownStepsThroughTheSubGroupsAndSaysEachOnEntering()
    {
        var menu = Grouped();
        Tap(menu, F2);

        Tap(menu, PageDown);
        Assert.Equal("Speech, Dialogue. Dialogue, on, 1 of 2", Last);
        Tap(menu, PageDown);
        Assert.Equal("Battle. Battle hits, on, 1 of 1", Last);
        Tap(menu, PageDown);
        Assert.Equal("Keys. Repeat the last line, R, 1 of 1", Last);
        Tap(menu, 0x21);
        Assert.Equal("Speech, Battle. Battle hits, on, 1 of 1", Last);
    }

    [Fact]
    public void ShiftWithPageDownStillJumpsAWholeSection()
    {
        var menu = Grouped();
        Tap(menu, F2);

        Tap(menu, Shift, PageDown);
        Assert.Equal("Speech, Dialogue. Dialogue, on, 1 of 2", Last);
        Tap(menu, Shift, PageDown);
        Assert.Equal("Keys. Repeat the last line, R, 1 of 1", Last);
    }

    [Fact]
    public void DownIntoTheNextSubGroupSaysItsName()
    {
        var menu = Grouped();
        Tap(menu, F2);
        Tap(menu, PageDown);

        Tap(menu, Down);
        Assert.Equal("Narration, on, 2 of 2", Last);
        Tap(menu, Down);
        Assert.Equal("Battle. Battle hits, on, 1 of 1", Last);
    }

    [Fact]
    public void RtAndLtStepThroughTheSubGroupsAndRbStillJumpsASection()
    {
        var menu = Grouped();
        Tap(menu, F2);

        menu.Pad(0, RT, made: true);
        menu.Pad(0, 0, made: true);
        Assert.Equal("Speech, Dialogue. Dialogue, on, 1 of 2", Last);
        menu.Pad(0, RT, made: true);
        menu.Pad(0, 0, made: true);
        Assert.Equal("Battle. Battle hits, on, 1 of 1", Last);
        menu.Pad(0, LT, made: true);
        menu.Pad(0, 0, made: true);
        Assert.Equal("Dialogue. Dialogue, on, 1 of 2", Last);
        menu.Pad(0, 0x0800, made: true);
        menu.Pad(0, 0, made: true);
        Assert.Equal("Keys. Repeat the last line, R, 1 of 1", Last);
    }

    [Fact]
    public void LeftTurnsAToggleOffSavesItAndSaysSo()
    {
        Press(F2);
        Press(PageDown);

        Press(Left);

        Assert.Equal("off, saved.", Last);
        Assert.False(settings.Current.IsOn(MenusFeature.Menus));
        Assert.Equal("{ \"speech\": { \"menus\": false } }" + Environment.NewLine, store.Text);
    }

    // #959: Off on the left, On on the right; at its end a toggle says its value and saves nothing.
    [Fact]
    public void RightOnAToggleAlreadyOnSaysOnAndSavesNothing()
    {
        Press(F2);
        Press(PageDown);

        Press(Right);

        Assert.Equal("on", Last);
        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public void EnterOrATurnsAToggleOver()
    {
        Press(F2);
        Press(PageDown);

        Press(Enter);
        Assert.Equal("off, saved.", Last);
        Menu.Pad(0, PadA, made: true);
        Menu.Pad(0, 0, made: true);
        Assert.Equal("on, saved.", Last);
        Assert.True(settings.Current.IsOn(MenusFeature.Menus));
    }

    [Fact]
    public void AChoiceStepsAndStopsAtItsEnds()
    {
        Press(F2);

        Press(Left);
        Assert.Equal("auto", Last);
        Press(Right);
        Assert.Equal("name only, saved.", Last);
        Press(Right);
        Press(Right);
        Assert.Equal("nothing, saved.", Last);
        Press(Right);
        Assert.Equal("nothing", Last);
        Assert.Equal(VoicedLinesMode.Nothing, settings.Current.VoicedLines);
    }

    // #959: Escape, or B, goes back out of the menu from every row of every section.
    [Fact]
    public void EscapeOrBClosesItFromEveryRow()
    {
        for (var row = 0; row < 7; row++)
        {
            Press(F2);
            for (var down = 0; down < row; down++)
            {
                Press(Down);
            }
            Press(Escape);
            Assert.False(Menu.IsOpen);
            Assert.Equal("Settings closed.", Last);

            Press(F2);
            Menu.Pad(0, PadB, made: true);
            Menu.Pad(0, 0, made: true);
            Assert.False(Menu.IsOpen);
        }
    }

    // #927: the game is quieter while the menu is open, by every way of closing it.
    [Fact]
    public void OpeningQuietsTheGameAndEveryCloseBringsItBack()
    {
        quietGame = true;

        Press(F2);
        Assert.Equal((1, 0), (volume.Ducks, volume.Restores));
        Press(Escape);
        Assert.Equal((1, 1), (volume.Ducks, volume.Restores));

        Press(F2);
        Menu.Pad(0, PadB, made: true);
        Menu.Pad(0, 0, made: true);
        Assert.Equal((2, 2), (volume.Ducks, volume.Restores));

        Press(F2);
        Press(F2);
        Assert.Equal((3, 3), (volume.Ducks, volume.Restores));
    }

    [Fact]
    public void WithItsSettingOffOpeningLeavesTheVolume()
    {
        Press(F2);

        Assert.Equal(0, volume.Ducks);
    }

    [Fact]
    public void ClosingRestoresTheVolumeEvenIfTheSettingWentOffWhileOpen()
    {
        quietGame = true;
        Press(F2);
        quietGame = false;

        Press(Escape);

        Assert.Equal(1, volume.Restores);
    }

    private sealed class CountingDuck : Metaphor.Core.Audio.IVolumeDuck
    {
        public int Ducks { get; private set; }

        public int Restores { get; private set; }

        public void Duck() => Ducks++;

        public void Restore() => Restores++;
    }

    // #927: the layout line, while its setting is on.
    [Fact]
    public void WithTheLayoutOnOpeningSaysTheSectionsAndTheirKeys()
    {
        sayIntro = true;

        Press(F2);

        Assert.Equal(
            "Mod settings. 3 sections: General, Speech, Keys. Shift with Page Down and Page Up, or RB and LB, move " +
            "between them. Long sections have groups: Page Down and Page Up, or RT and LT, move between groups. Up " +
            "and Down move, Left is off or less, Right is on or more, Delete or X puts a setting back to its default, " +
            "Escape or B closes. General. Voiced lines, " +
            "auto, 1 of 3",
            Last);
    }

    [Fact]
    public void ANumberMovesByItsStepAndByFiveStepsWithShift()
    {
        Press(F2);
        Press(Down);
        Press(Down);

        Press(Right);
        Assert.Equal("65, saved.", Last);
        Press(Shift, Left);
        Assert.Equal("40, saved.", Last);
        Assert.Equal(40, settings.Current.SoundCueVolume);
    }

    [Fact]
    public void RaisingTheVolumeOfAnOlderFileWithSoundCuesOffWritesBothKeys()
    {
        store.Text = """{ "soundCues": false, "soundCueVolume": 40 }""";
        settings.Load(store.Text);
        Press(F2);
        Press(Down);
        Press(Down);
        Assert.Equal("Sound cue volume, 0, 3 of 3", Last);

        Press(Right);

        Assert.Equal("5, saved.", Last);
        Assert.True(settings.Current.SoundCues);
        Assert.Equal(5, settings.Current.SoundCueVolume);
    }

    [Fact]
    public void AtItsEndANumberSaysItsValueAndSavesNothing()
    {
        store.Text = """{ "soundCueVolume": 100 }""";
        settings.Load(store.Text);
        Press(F2);
        // Up from the first row wraps to the last, the key list, then climbs back into the general settings.
        Press(Up);
        Press(Up);
        Press(Up);
        Press(Up);
        Assert.Equal("General. Sound cue volume, 100, 3 of 3", Last);

        Press(Right);

        Assert.Equal("100", Last);
        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public void ReadMoreSaysWhatTheRowDoesAndThatATestingOneIsBeingTested()
    {
        Press(F2);
        Press(PageDown);

        Press(F);
        Assert.Equal("The title menu.", Last);
        Press(Down);
        Press(F);
        Assert.Equal("Gear. Still being tested.", Last);
    }

    [Fact]
    public void AKeyIsReadOnly()
    {
        Press(F2);
        Press(Up);

        Press(Right);

        Assert.Equal("This key can be changed in Controls and keys.", Last);
        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public void AFailedSaveSaysSo()
    {
        store.Fails = true;
        Press(F2);

        Press(Right);

        Assert.Equal("Not saved.", Last);
        Assert.Equal(VoicedLinesMode.Auto, settings.Current.VoicedLines);
    }

    [Fact]
    public void WhileOpenNoKeyIsHandedOn()
    {
        Press(F2);

        Assert.Empty(Menu.Keys([W, Down]));
        Assert.Equal(0, Menu.Pad(0, PadDown, made: true));
    }

    // The Escape that closed it is kept from the game until it is let go, so the game never sees half a press.
    [Fact]
    public void EscapeClosesItAndStaysKeptUntilLetGo()
    {
        Press(F2);

        Assert.Empty(Menu.Keys([Escape]));
        Assert.Equal("Settings closed.", Last);
        Assert.Equal(SpeechKind.Key, said.Said[^1].Kind); // #1326
        Assert.All(said.Said, line => Assert.True(line.FromSettingsMenu)); // #1462
        Assert.False(Menu.IsOpen);
        Assert.True(Menu.BlocksKeys);
        Assert.Empty(Menu.Keys([Escape]));
        Assert.Equal([W], Menu.Keys([W]));
        Assert.False(Menu.BlocksKeys);
    }

    [Fact]
    public void TheChordOpensItAndBClosesIt()
    {
        Assert.Equal(LT | RT, Menu.Pad(0, LT | RT, made: true));
        Assert.Equal(0, Menu.Pad(0, LT | RT | View, made: true));
        Assert.True(Menu.IsOpen);
        Menu.Pad(0, 0, made: true);

        Assert.Equal(0, Menu.Pad(0, PadB, made: true));
        Assert.False(Menu.IsOpen);
        Assert.True(Menu.BlocksPad);
        Menu.Pad(0, 0, made: true);
        Assert.False(Menu.BlocksPad);
    }

    [Fact]
    public void ViewAloneOrWithOneTriggerDoesNotOpenIt()
    {
        Assert.Equal(View, Menu.Pad(0, View, made: true));
        Menu.Pad(0, 0, made: true);
        Assert.Equal(LT | View, Menu.Pad(0, LT | View, made: true));

        Assert.False(Menu.IsOpen);
    }

    // Opened while a dialogue line is up, the menu's first line queues behind it rather than cutting it off.
    [Fact]
    public void OpenedDuringALineItWaitsForTheLine()
    {
        Menu.WindowRead(0x1234);

        Press(F2);

        Assert.False(said.Said[^1].Interrupt);
        Press(Down);
        Assert.True(said.Said[^1].Interrupt);
    }

    // The Preset row (#1174) over one real toggle: with the Menus speech off and the sound cues on, no preset matches.
    private SettingsMenu PresetMenu()
    {
        IReadOnlyList<PlayerSetting> menus =
            [new ToggleSetting("Speech", "Menus", "", ["speech", "menus"], now => now.IsOn(MenusFeature.Menus))];
        store.Text = """{ "speech": { "menus": false } }""";
        settings.Load(store.Text);
        var menu = new SettingsMenu(
            () => [new PresetRow(menus), .. menus], () => settings.Current, new SettingsEditor(store, settings).Set, said,
            () => SettingsMenuBindings.Default, () => MenuBindings.Default, () => true, _ => false)
        {
            MillisecondsNow = () => Environment.TickCount64,
        };
        Tap(menu, F2);
        return menu;
    }

    [Fact]
    public void ChoosingAPresetOverCustomChangesAsksFirstAndYesWritesIt()
    {
        var menu = PresetMenu();
        Assert.Contains("Preset, Custom", said.Said[^1].Text);
        var before = store.Text;

        Tap(menu, Enter);
        Assert.Contains("Yes or no?", Last);
        Assert.Equal(before, store.Text);
        Tap(menu, Down);
        Assert.Contains("Yes or no?", Last);
        Assert.Equal(before, store.Text);

        Tap(menu, Enter);
        Assert.Equal("Full, saved.", Last);
        Assert.True(settings.Current.IsOn(MenusFeature.Menus));
    }

    [Fact]
    public void NoLeavesEverythingAsItWasAndTheMenuOpen()
    {
        var menu = PresetMenu();
        var before = store.Text;
        Tap(menu, Enter);

        Tap(menu, Escape);

        Assert.True(menu.IsOpen);
        Assert.Equal("Nothing changed.", Last);
        Assert.Equal(before, store.Text);
        Assert.False(settings.Current.IsOn(MenusFeature.Menus));
    }

    [Fact]
    public void APadAnswersYesWithAAndNoWithB()
    {
        var menu = PresetMenu();
        menu.Pad(0, PadA, made: true);
        menu.Pad(0, 0, made: true);
        Assert.Contains("Yes or no?", Last);

        menu.Pad(0, PadB, made: true);
        menu.Pad(0, 0, made: true);
        Assert.Equal("Nothing changed.", Last);
        Assert.True(menu.IsOpen);
        menu.Pad(0, PadA, made: true);
        menu.Pad(0, 0, made: true);
        menu.Pad(0, PadA, made: true);
        Assert.Equal("Full, saved.", Last);
    }

    // #1199: a row that closes F2 on A keeps the button from the game until it is let go.
    [Fact]
    public void ARowThatClosesTheMenuKeepsTheHeldAButtonFromTheGameUntilItIsLetGo()
    {
        var menu = new SettingsMenu(
            () => [new ReplayTipsRow(new TipStore(() => settings.Current, (_, _) => true), said)], () => settings.Current,
            new SettingsEditor(store, settings).Set, said,
            () => SettingsMenuBindings.Default, () => MenuBindings.Default, () => true, _ => false)
        {
            MillisecondsNow = () => Environment.TickCount64,
        };
        Tap(menu, F2);

        Assert.Equal(0, menu.Pad(0, PadA, made: true));
        Assert.False(menu.IsOpen);
        Assert.Equal(0, menu.Pad(0, PadA, made: true));
        Assert.True(menu.BlocksPad);
        Assert.Equal(0, menu.Pad(0, 0, made: true));
        Assert.False(menu.BlocksPad);
        Assert.Equal(PadA, menu.Pad(0, PadA, made: true));
    }

    [Fact]
    public void ARowThatClosesTheMenuKeepsTheHeldEnterFromTheGameUntilItIsLetGo()
    {
        var menu = new SettingsMenu(
            () => [new ReplayTipsRow(new TipStore(() => settings.Current, (_, _) => true), said)], () => settings.Current,
            new SettingsEditor(store, settings).Set, said,
            () => SettingsMenuBindings.Default, () => MenuBindings.Default, () => true, _ => false)
        {
            MillisecondsNow = () => Environment.TickCount64,
        };
        Tap(menu, F2);

        menu.Keys([Enter]);
        Assert.False(menu.IsOpen);
        Assert.Empty(menu.Keys([Enter]));
        Assert.Empty(menu.Keys([]));
        Assert.Equal([Enter], menu.Keys([Enter]));
    }

    // #1199, the maintainer's decision: the key list is read with F2 open, so nothing closes under the held A.
    [Fact]
    public void TheKeyListIsReadWithTheMenuStillOpen()
    {
        var menu = new SettingsMenu(
            () => [new KeyListRow([new KeySetting(PlayerSettings.Keys, "Repeat the last line", _ => "R")], () => settings.Current, said)],
            () => settings.Current, new SettingsEditor(store, settings).Set, said,
            () => SettingsMenuBindings.Default, () => MenuBindings.Default, () => true, _ => false)
        {
            MillisecondsNow = () => Environment.TickCount64,
        };
        Tap(menu, F2);

        Assert.Equal(0, menu.Pad(0, PadA, made: true));

        Assert.True(menu.IsOpen);
        Assert.Equal("Repeat the last line, R.", Last);
        Assert.True(said.Said[^1].Interrupt);
    }

    private sealed class TextStore : ISettingsStore
    {
        public string? Text { get; set; }

        public bool Fails { get; set; }

        public int Writes { get; private set; }

        public string? Read() => Text;

        public void Write(string text)
        {
            if (Fails)
            {
                throw new IOException("denied");
            }
            Writes++;
            Text = text;
        }
    }
    private const int Delete = 0x2E;
    private const int PadX = 0x8000;

    // #2068: Delete or X puts any row with a value back to the mod's default, says it, and saves.
    [Fact]
    public void DeleteResetsAChoiceRowSavesAndSaysDefault()
    {
        store.Text = """{ "voicedLines": "fullLine" }""";
        settings.Load(store.Text);
        Press(F2);

        Assert.Empty(Press(Delete));

        Assert.Equal("auto, default, saved.", Last);
        Assert.Contains("\"auto\"", store.Text);
        Assert.Equal(VoicedLinesMode.Auto, settings.Current.VoicedLines);
    }

    [Fact]
    public void XOnAPadResetsTooAndTheGameGetsNothing()
    {
        store.Text = """{ "checkForUpdates": false }""";
        settings.Load(store.Text);
        Press(F2);
        Press(Down);

        Assert.Equal(0, Menu.Pad(0, PadX, made: true));

        Assert.Equal("on, default, saved.", Last);
        Assert.True(settings.Current.CheckForUpdates);
    }

    [Fact]
    public void ResettingTheVolumeAlsoTurnsASilencedFlagBackOn()
    {
        store.Text = """{ "soundCues": false, "soundCueVolume": 40 }""";
        settings.Load(store.Text);
        Press(F2);
        Press(Down);
        Press(Down);

        Press(Delete);

        Assert.Equal($"{ModSettings.Defaults.SoundCueVolume}, default, saved.", Last);
        Assert.True(settings.Current.SoundCues);
        Assert.Equal(ModSettings.Defaults.SoundCueVolume, settings.Current.SoundCueVolume);
    }

    [Fact]
    public void ARowAlreadyAtItsDefaultSaysSoAndWritesNothing()
    {
        Press(F2);

        Press(Delete);

        Assert.Equal("Voiced lines, auto, already the default.", Last);
        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public void AResetKeepsTheFilesHandWrittenComments()
    {
        store.Text = "{\n  // my note\n  \"checkForUpdates\": false\n}";
        settings.Load(store.Text);
        Press(F2);
        Press(Down);

        Press(Delete);

        Assert.Contains("// my note", store.Text);
    }

    [Fact]
    public void ARowWithNoValueOfItsOwnChangesNothingAndSaysSo()
    {
        Press(F2);
        Press(Up);

        Press(Delete);

        Assert.Equal(0, store.Writes);
        Assert.Equal("Repeat the last line has no setting to reset.", Last);
    }

    [Fact]
    public void PresetChangesNothingOnDeleteOrXAndSaysSo()
    {
        var menu = PresetMenu();
        var before = store.Text;

        Tap(menu, Delete);
        Assert.Equal("Preset has no setting to reset.", Last);
        Assert.Equal(0, menu.Pad(0, PadX, made: true));
        Assert.Equal("Preset has no setting to reset.", Last);

        Assert.Equal(before, store.Text);
        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public void AnActionRowChangesNothingOnDeleteOrXAndSaysSo()
    {
        var menu = new SettingsMenu(
            () => [new WhatsNewRow(null, () => settings.Current, () => null, said)], () => settings.Current,
            new SettingsEditor(store, settings).Set, said,
            () => SettingsMenuBindings.Default, () => MenuBindings.Default, () => true, _ => false)
        {
            MillisecondsNow = () => Environment.TickCount64,
        };
        Tap(menu, F2);

        Tap(menu, Delete);
        Assert.Equal("Hear what's new has no setting to reset.", Last);
        Assert.Equal(0, menu.Pad(0, PadX, made: true));
        Assert.Equal("Hear what's new has no setting to reset.", Last);

        Assert.Equal(0, store.Writes);
    }

    // #2407: backtick, the menu's second key.
    [Fact]
    public void BacktickOpensAndClosesIt()
    {
        Assert.Empty(Menu.Keys([0xC0]));
        Assert.True(Menu.IsOpen);
        Menu.Keys([]);
        Menu.Keys([0xC0]);

        Assert.False(Menu.IsOpen);
    }

    // #2407: backtick, the menu's second key.
    [Fact]
    public void BacktickOpensAndClosesIt()
    {
        Assert.Empty(Menu.Keys([0xC0]));
        Assert.True(Menu.IsOpen);
        Menu.Keys([]);
        Menu.Keys([0xC0]);

        Assert.False(Menu.IsOpen);
    }

    // #2407: period says what a setting does, as the details key does.
    [Fact]
    public void PeriodSaysWhatTheSettingDoes()
    {
        Press(F2);
        Press(F);
        var described = Last;
        Press(Down);
        Press(Up);

        Press(0xBE);

        Assert.Equal(described, Last);
    }
}
