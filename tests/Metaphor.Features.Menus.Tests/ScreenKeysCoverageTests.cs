using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>Every screen the mod recognises has keys the help can say (#1717): the known screens, the screens the
/// cursor hook has rules for and the ones it names. A new screen can't ship without its game keys and the mod's keys
/// being speakable on the screen keys key (#1029). The idea of a test that every screen has help comes from Unseen
/// Desire, a Persona 5 Royal accessibility mod (heavenay.com/unseenDesire, GPL-3.0), 0.2.0 release notes (saved as
/// docs/raw-sources/unseen-desire-0.2.0-2026-12-06.md); the idea only (CREDITS.md).</summary>
[Trait("Category", "Unit")]
public sealed class ScreenKeysCoverageTests
{
    /// <summary>Screens that have no keys of their own: they say their place's keys. Each says why.</summary>
    private static readonly Dictionary<string, (KeyPlaces Place, string Why)> OwnKeysNone = new(StringComparer.Ordinal)
    {
        [UnknownScreenFocus.DialogueChoice.ScreenClass] =
            (KeyPlaces.Dialogue, "a dialogue's reply choice is dialogue: it says the dialogue's keys"),
    };

    private static IEnumerable<string> RecognisedClasses() =>
        KnownScreens.All.Select(screen => screen.ScreenClass)
            .Concat(CursorScreens.Rules.SelectMany(rule => rule.Classes))
            .Concat([
                CursorScreens.BrightnessClass, CursorScreens.YesNoDialogClass, CursorScreens.EquipClassChangeConfirmClass,
                CursorScreens.TitleClass, CursorScreens.AcademiaDetailsClass,
            ])
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);

    public static TheoryData<string> Classes => [.. RecognisedClasses()];

    private static bool InMenus(string screenClass) =>
        !OwnKeysNone.ContainsKey(screenClass) && !screenClass.StartsWith("BTL_", StringComparison.Ordinal);

    private static string Said(string screenClass)
    {
        var place = OwnKeysNone.TryGetValue(screenClass, out var exception) ? exception.Place
            : screenClass.StartsWith("BTL_", StringComparison.Ordinal) ? KeyPlaces.Battle | KeyPlaces.Menu
            : KeyPlaces.Menu;
        var help = new KeyHelp(
            MenuKeys.All, () => ModSettings.Defaults.WithTesting(true), new RecordingAnnouncer(),
            () => SettingsMenuBindings.Default, () => place);
        var keys = new ScreenKeys(
            help, ScreenKeys.ChapterOne(() => null, () => null, () => screenClass), BoundKeys.Defaults,
            new RecordingAnnouncer(), () => 0x7A);
        return keys.Line();
    }

    [Theory]
    [MemberData(nameof(Classes))]
    public void EveryRecognisedScreenHasGameKeysAndModKeys(string screenClass)
    {
        var line = Said(screenClass);

        Assert.StartsWith("Game keys", line, StringComparison.Ordinal);
        if (InMenus(screenClass))
        {
            // The battle and dialogue keys are listed by their own projects, so only the menus' are checked here.
            Assert.Contains(" Keys in menus.", line, StringComparison.Ordinal);
        }
        Assert.DoesNotContain(ScreenKeys.NoKeys, line, StringComparison.Ordinal);
    }

    [Fact]
    public void AScreenTheTableDoesNotKnowSaysNoKeys()
    {
        Assert.Equal(
            ScreenKeys.NoKeys,
            new ScreenKeys(
                new KeyHelp(
                    MenuKeys.All, () => ModSettings.Defaults, new RecordingAnnouncer(),
                    () => SettingsMenuBindings.Default, () => KeyPlaces.None),
                [], BoundKeys.Defaults, new RecordingAnnouncer(), () => 0x7A).Line());
    }

    [Fact]
    public void TheExceptionListNamesOnlyRecognisedScreens()
    {
        Assert.All(OwnKeysNone.Keys, each => Assert.Contains(each, RecognisedClasses()));
    }
}
