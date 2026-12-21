using Metaphor.Core.Input;
using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Dialogue;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>#2407: each F-key action has a laptop-friendly second key that works by default. The game defaults are
/// docs/raw-sources/action-default-keys-by-log-2026-12-01c.md, game build 548ddc95 (Steam 18330018).</summary>
[Trait("Category", "Unit")]
public sealed class SecondKeyTests
{
    private static IReadOnlyList<KeyEntry> Entries =>
        [.. MenuKeys.All, .. DialogueKeys.All, .. FieldKeys.All, .. BattleKeys.All];

    // Each second key's setting, its default code, and the F-key its action keeps.
    private static readonly (string Path, int Second, int FKey)[] Table =
    [
        ("menus.helpSecondKey", 0xBF, 0x70),
        ("menus.settingsMenuSecondKey", 0xC0, 0x71),
        ("menus.detailsSecondKey", 0xBE, 0x72),
        ("dialogue.detailsSecondKey", 0xBE, 0x72),
        ("field.overviewDetailsSecondKey", 0xBE, 0x72),
        ("battle.detailsSecondKey", 0xBE, 0x72),
        ("menus.nameReadBackSecondKey", 0x2E, 0x73),
        ("field.collectablesGuideSecondKey", 0xBC, 0x73),
        ("battle.commandWheelSecondKey", 0x39, 0x75),
        ("report.markSecondKey", 0xDC, 0x77),
        ("field.collectablesListSecondKey", 0x35, 0x79),
        ("menus.screenKeysSecondKey", 0x08, 0x7A),
    ];

    private static IEnumerable<KeyEntry> Seconds =>
        Entries.Where(entry => entry.Key.Key?.Name.EndsWith("SecondKey", StringComparison.Ordinal) == true);

    private static string PathOf(BoundKey key) => $"{key.Group}.{key.Name}";

    [Fact]
    public void EachSecondKeyHasItsDefaultBesideItsFKey()
    {
        var found = Entries.Where(entry => entry.Key.KeySecond is not null)
            .Select(entry => (PathOf(entry.Key.KeySecond!), entry.Key.KeySecond!.Default,
                (entry.Key.KeySaidFirst ?? entry.Key.Key)!.Default))
            .Distinct();

        Assert.Equal(Table.Order(), found.Order());
        Assert.Equal(Table.Select(row => row.Path).Order(),
            Seconds.Select(entry => PathOf(entry.Key.Key!)).Distinct().Order());
    }

    // Reloading the sound files (F5) is for people changing the mod (#2074), so it alone has none.
    [Fact]
    public void EveryPlayersFKeyActionHasASecondKey()
    {
        var without = Entries
            .Where(entry => entry.Key is { Hidden: false, ForDevelopers: false, Key.Default: >= 0x70 and <= 0x87 })
            .Where(entry => entry.Key.KeySecond is null)
            .Select(entry => entry.Key.Does);

        Assert.Empty(without);
    }

    [Fact]
    public void NoSecondKeyIsAGameDefaultWhereItsActionWorks()
    {
        Assert.All(Seconds, entry =>
        {
            var code = entry.Key.Key!.Default;
            Assert.True(BindingNames.Listed(code));
            Assert.Empty(GameKeyUses.Clashing(code, entry.Places, BoundKeys.Defaults));
        });
        // Nor any default off the prompt bars: the whole saved table's codes, but 5 (Assist, a battle) and 9 (Royal
        // Virtues, the field), which the places above clear.
        int[] table =
        [
            0x57, 0x53, 0x44, 0x41, 0x20, 0x43, 0x09, 0x33, 0x31, 0x46, 0x4C, 0x4A, 0x49, 0x4B, 0x48, 0x42, 0x26, 0x28,
            0x25, 0x27, 0x58, 0xA2, 0x30, 0x4D, 0x51, 0xA0, 0x52, 0x56, 0x32, 0x4E, 0x37, 0x54, 0x47, 0x34, 0x45,
        ];
        Assert.Empty(Table.Select(row => row.Second).Intersect(table));
    }

    [Fact]
    public void ASecondKeyMeansOneActionAndNoTwoModActionsClash()
    {
        Assert.All(Table.GroupBy(row => row.Second), same => Assert.Single(same.Select(row => row.FKey).Distinct()));
        Assert.Empty(KeyClashes.Find(ModSettings.Defaults.WithTesting(true), Entries));
        // Nor a dev-mode key that works in the same place.
        var hidden = Entries.Where(entry => entry.Key.Hidden && entry.Key.Key is not null).ToList();
        int[] development = [MapJumpControl.NextKey, MapJumpControl.JumpKey, .. hidden.Select(e => e.Key.Key!.Default)];
        Assert.Empty(Table.Select(row => row.Second).Intersect(development));
    }

    [Theory]
    [InlineData(KeyPlaces.Anywhere | KeyPlaces.Field, "F1 or slash")]
    [InlineData(KeyPlaces.Anywhere | KeyPlaces.Field, "F2 or backtick")]
    [InlineData(KeyPlaces.Anywhere | KeyPlaces.Field, "F11 or Backspace")]
    [InlineData(KeyPlaces.Anywhere | KeyPlaces.Field, "F8 or backslash")]
    [InlineData(KeyPlaces.Anywhere | KeyPlaces.Field, "F3 or period")]
    [InlineData(KeyPlaces.Anywhere | KeyPlaces.Field, "F4 or comma")]
    [InlineData(KeyPlaces.Anywhere | KeyPlaces.Field, "F10 or 5")]
    [InlineData(KeyPlaces.Anywhere | KeyPlaces.Menu, "F4 or Delete")]
    [InlineData(KeyPlaces.Anywhere | KeyPlaces.Battle, "F6 or 9")]
    [InlineData(KeyPlaces.Anywhere | KeyPlaces.Battle, "F3, period or I")]
    [InlineData(KeyPlaces.SettingsMenu, "F3 or period")]
    public void TheHelpLineNamesBoth(KeyPlaces where, string keys)
    {
        var help = new KeyHelp(
            Entries, () => ModSettings.Defaults.WithTesting(true), new Silent(), () => SettingsMenuBindings.Default,
            () => where);

        var line = help.Line(where);

        Assert.Contains(keys, line, StringComparison.Ordinal);
        Assert.DoesNotContain("second key", line, StringComparison.Ordinal);
    }

    [Fact]
    public void F2ListsEachSecondKeyAsAKeyRowAndNoneAsAChordAction()
    {
        var rows = new KeyRebinding(Entries, [MenuKeys.SettingsKey], _ => null).Rows;
        var keyRows = rows.OfType<KeyBindingRow>().Select(row => PathOf(row.Binding)).ToList();

        Assert.All(Table, row => Assert.Contains(row.Path, keyRows));
        Assert.DoesNotContain(PadChords.Of(Entries), action => action.Does.EndsWith("second key", StringComparison.Ordinal));
    }

    [Fact]
    public void AReboundSecondKeyIsReadBackByItsControls()
    {
        var file = string.Join(",", Table.GroupBy(row => row.Path.Split('.')[0]).Select(group =>
            $"\"{group.Key}\": {{" +
            string.Join(",", group.Select(row => $"\"{row.Path.Split('.')[1]}\": \"F12\"")) + "}"));
        var settings = ModSettings.Parse($"{{\"keys\": {{{file}}}}}", SettingCatalogue.Empty, _ => { });
        const int f12 = 0x7B;

        var menu = SettingsMenuBindings.From(settings);
        var menus = MenuBindings.From(settings, 0, 0);
        var battle = BattleBindings.From(settings);
        var collect = CollectableBindings.From(settings);

        Assert.Equal(
            Enumerable.Repeat(f12, 12),
            [
                menu.HelpSecondKey, menu.SettingsSecondKey, menus.DetailsSecondKey, menus.NameReadBackSecondKey,
                SceneDescriptionBindings.From(settings).SecondKey, OverviewBindings.From(settings).DetailsSecondKey,
                battle.DetailsSecondKey, battle.CommandWheelSecondKey, collect.GuideSecondKey, collect.ListSecondKey,
                MenuKeys.MarkSecondKey.From(settings), MenuKeys.ScreenKeysSecondKey.From(settings),
            ]);
    }

    // Name entry types its keys (#807): the punctuation and Backspace reach it, never a mod key.
    [Theory]
    [InlineData(0xBF, true)]
    [InlineData(0xC0, true)]
    [InlineData(0xBE, true)]
    [InlineData(0xDC, true)]
    [InlineData(0x08, true)]
    [InlineData(0x2E, false)]
    [InlineData(0x70, false)]
    public void TheSecondKeysThatTypeAreLeftToNameEntry(int key, bool types) =>
        Assert.Equal(types, InputFrame.TypesACharacter(key));

    private sealed class Silent : Core.Announcements.IAnnouncer
    {
        public void Announce(Core.Announcements.Announcement announcement)
        {
        }
    }

    // A key the player saved before there were second keys stays theirs, in whichever module it is.
    [Theory]
    [InlineData("field", "walkKey", "0x08", "keys.menus.screenKeysSecondKey")]
    [InlineData("dialogue", "flagKey", "9", "keys.battle.commandWheelSecondKey")]
    public void ASavedKeyIsNeverTakenByASecondKey(string group, string name, string key, string unbound)
    {
        var settings = ModSettings.Parse(
            $"{{\"keys\": {{\"{group}\": {{\"{name}\": \"{(key == "0x08" ? "Backspace" : key)}\"}}}}}}",
            SettingCatalogue.Empty, _ => { }).WithTesting(true);

        var clashes = KeyClashes.Find(settings, Entries);

        Assert.Equal(unbound, $"keys.{Assert.Single(clashes).UnboundPath}");
    }

    [Fact]
    public void TheSettingsMenusHelpDoesNotOfferToOpenIt()
    {
        var help = new KeyHelp(
            Entries, () => ModSettings.Defaults, new Silent(), () => SettingsMenuBindings.Default,
            () => KeyPlaces.SettingsMenu);

        Assert.DoesNotContain("Open the mod's settings", help.Line(KeyPlaces.SettingsMenu), StringComparison.Ordinal);
    }
}
