using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Features;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>Wires battle's skill, Synthesis and item lists and its Analyse screen for <see cref="MenusModule"/>.</summary>
internal static class BattleListsWiring
{
    // Battle's skill and item lists say each row by the name the game fetched for it by serial (#247), through
    // their own setting, not the menus' (#661). Returns the screens that answer the details key, in the order the
    // menus' controls take them. The skill list's rows are kept in focusedRow for the repeat binding (#1761): X there
    // does nothing in the game (docs/raw-sources/battle-skill-list-x-press-by-log-2026-12-08.md).
    internal static IScreenDetails[] Register(FeatureContext context, IReaderSwitch reader, FocusedRowMemory focusedRow)
    {
        var settings = context.Settings;
        var serials = context.Serials;
        var cleaner = context.Cleaner;
        var screens = context.Screens;
        var events = context.Events;
        var battleListSpeech = context.Output(MenusFeature.BattleLists).Through(reader);
        // A whole view fetched again, as after a wrap, names its rows behind its own setting while tested (#737).
        bool ListViewsOn() => settings.Current.IsOn(MenusFeature.BattleListViews);
        // The battle module, after this one, adds each skill's cost (#692 (b)) and Weak tag (#165) and the Synthesis
        // list's setting (#260), each its own battle setting.
        var itemNames = new BattleItemNames();
        context.Provide(itemNames);
        var additions = new BattleListAdditions();
        context.Provide(additions);
        BattleListFocus[] battleLists =
        [
            BattleListFocus.Skills(
                serials, focusedRow.Tap(battleListSpeech), cleaner, context.Clock, ListViewsOn,
                additions.SkillRowOf),
            BattleListFocus.Synthesis(
                serials, battleListSpeech, cleaner, context.Clock, ListViewsOn,
                additions.SynthesisRowOf, additions.SynthesisOn),
            // The Party screen's Synthesis view, named as the Synthesis list, while tested (#1917).
            BattleListFocus.PartySynthesis(
                serials, battleListSpeech, cleaner, context.Clock, ListViewsOn,
                () => settings.Current.IsOn(MenusFeature.BattlePartySynthesis)),
            // The item list's tabs say their names behind their own setting while tested (#851).
            // Each row's count, behind its own setting while tested (#937).
            BattleListFocus.Items(serials, battleListSpeech, cleaner, context.Clock, ListViewsOn,
                () => settings.Current.IsOn(MenusFeature.BattleItemTabs),
                () => settings.Current.IsOn(MenusFeature.BattleItemCounts), itemNames.Learn),
        ];
        foreach (var list in battleLists)
        {
            screens.Observe(list);
            events.ObserveSerials(list);
        }
        // Off, the Party Synthesis view says its position as an unknown screen would (spec #211).
        screens.Observe(new TestedScreensFallback([BattleListFocus.PartySynthesisList],
            () => settings.Current.IsOn(MenusFeature.BattlePartySynthesis), battleListSpeech));
        // Battle's Analyse screen (#255), behind its own setting while tested.
        var analyse = new BattleAnalyzeFocus(
            serials, context.Output(MenusFeature.BattleAnalyse).Through(reader), cleaner, context.Clock,
            () => settings.Current.IsOn(MenusFeature.BattleAnalyse))
        {
            // The enemy's found affinities, level and HP, from the battle module (#255).
            EnemyOf = additions.EnemyOf,
        };
        screens.Observe(analyse);
        events.ObserveSerials(analyse);
        return [.. battleLists, analyse];
    }
}
