using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>#1037: battle's Analyse screen counts as a menu for F3, "tell me more", composed as the mod composes it
/// (ADR 0026). While its cursor (<c>BTL_AnalyzeChoice</c>) is called, the menus' details key takes F3 and says the
/// focused skill's description and the enemy's spoils (<see cref="BattleAnalyzeFocus.Details"/>), and hides it from the
/// battle's key, which would say the enemy's look; once the cursor is quiet, F3 is the look again. The cursor's class
/// on the screen is from the report log of the by-ear session of 2026-11-24 14.37.01, game build 548ddc95
/// (docs/findings/analyze-counts-as-a-menu-for-tell-me-more.md). Made-up text; the serials are build 548ddc95's.
/// </summary>
[Trait("Category", "Unit")]
public sealed class AnalyzeTellMeMoreWiringTests
{
    private const int Enemy = 122;
    private const int Skill = 6749;
    private const int Description = 7835;

    private readonly RecordingAnnouncer announcer = new();
    private readonly ComposedMod composed;
    // The mod's clock, moved by hand, so no runner's speed closes the screen's cursor window early.
    private long now = 1_000_000;

    public AnalyzeTellMeMoreWiringTests()
    {
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        // The tips are heard already: saying one writes the settings file, which these tests have none of.
        settings.Load("{ \"tipsHeard\": [\"menu-keys\"], \"speech\": { \"battleActionLines\": false } }");
        composed = ModComposition.Compose(
            modules, FakeReads.Make(scene: new BattleOn()) with { Clock = () => now }, new StoppableAnnouncer(announcer, () => { }),
            new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        ArchetypeDetailsWiringTests.Compiled(composed, MessageSerials.EnemyNames, 421, (0, "EnemyName_0", "Goblin"));
        ArchetypeDetailsWiringTests.Compiled(composed, MessageSerials.SkillNames, 1086, (0, "SkillName_0", "Spark"));
        ArchetypeDetailsWiringTests.Compiled(
            composed, MessageSerials.SkillDescriptions, 1052, (0, "SkillText_0", "A small spark."));
    }

    [Fact]
    public void FThreeOnAnalyseSaysTheFocusedSkillsDescriptionNotTheEnemysLook()
    {
        OpenAnalyse();
        var look = Press(BattleBindings.KeyI)[0];

        // The first battle key may bring the battle's first-time tip after its line; the line comes first.
        var said = Press(BattleBindings.KeyF3);
        Assert.Equal("A small spark.", said[0]);
        Assert.DoesNotContain(look, said);
    }

    [Fact]
    public void FThreeIsTheEnemysLookAgainOnceAnalyseIsClosed()
    {
        OpenAnalyse();
        now += CursorEvents.QuietMilliseconds + 50;

        var look = Press(BattleBindings.KeyI)[0];
        Assert.Equal(look, Press(BattleBindings.KeyF3)[0]);
        Assert.NotEqual("A small spark.", look);
    }

    // The game's burst on entering: the enemy's name, its skill's name and description, then the cursor on the skill.
    private void OpenAnalyse()
    {
        composed.Events.Resolved(new SerialResolved(Enemy, BattleAnalyzeFocus.NameFlags));
        composed.Events.Resolved(new SerialResolved(Skill, BattleAnalyzeFocus.NameFlags));
        composed.Events.Resolved(new SerialResolved(Description, BattleAnalyzeFocus.DescriptionFlags));
        composed.Cursors.Handled(new CursorInput(0xa0, 0x22045e8, 0x1, Result: 1, Top: 0, Row: 0, Flags: 0x46,
            BattleAnalyzeFocus.Screen.ScreenClass, Count: 1));
        Assert.StartsWith("Analyse, Goblin", announcer.Said[^1].Text, StringComparison.Ordinal);
    }

    // A press and its release through every control in the order added, each handed what the last left, as InputFrame
    // hands them on: a key one control hides never reaches the ones after it.
    private List<string> Press(int key)
    {
        var before = announcer.Said.Count;
        foreach (var keys in new int[][] { [key], [] })
        {
            IReadOnlyList<int> handed = keys;
            foreach (var controls in composed.Context.Controls)
            {
                handed = controls.Keys(handed);
            }
        }
        return [.. announcer.Said.Skip(before).Select(said => said.Text)];
    }

    private sealed class BattleOn : IBattleScene
    {
        public bool InBattle() => true;
    }
}
