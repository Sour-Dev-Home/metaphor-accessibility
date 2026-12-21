using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>Wires the screens no session has opened yet (#2124): chapter 1's skill inheritance, the shop's Purify list
/// and results and the cooking quantity step, and later chapters' Special Experiments, each while tested; off, each says
/// its position as an unknown screen would.</summary>
internal static class UnseenScreensWiring
{
    internal static void Register(
        FeatureContext context, IReaderSwitch reader, IAnnouncer menuSpeech, Func<string?> protagonist,
        FocusedRowMemory focusedRow)
    {
        var settings = context.Settings;
        var screens = context.Screens;
        var cleaner = context.Cleaner;
        ArchiveTableSource<T> Table<T>(string path, int maxSize, Func<byte[], T?> parse) where T : class =>
            new(path, maxSize, parse, context.OpenArchive, line => context.Log?.Requested("ScreenTables", line),
                context.Background);
        // Each says its current line again on the repeat key, behind its own setting and the repeat setting (#2138).
        IAnnouncer Repeated(Enum feature, string? screenClass = null) =>
            focusedRow.Tap(context.Output(feature).Through(reader),
                () => settings.Current.IsOn(CampMenusFeature.RepeatMoreScreens) && settings.Current.IsOn(feature), screenClass);
        string? Clean(string text) => cleaner.Clean(text) is { Length: > 0 } cleaned ? cleaned : null;
        string? ItemName(int id) => context.ItemName(id) is { } name ? Clean(name) : null;

        // The costs, and the names by ID from the same tables as battle's skill costs, from the player's own archive.
        var costs = Table(SkillInheritCosts.ArchivePath, SkillInheritCosts.MaxSize, SkillInheritCosts.Parse);
        var skills = new SkillCostSource(
            context.OpenArchive, line => context.Log?.Requested("InheritSkills", line), context.Background);
        context.AddControls(settings.Input(CampMenusFeature.SkillInheritance, new StartOnFirstInput(costs.Start)));
        context.AddControls(settings.Input(CampMenusFeature.SkillInheritance, new StartOnFirstInput(skills.Start)));
        screens.Observe(new SkillInheritFocus(Repeated(CampMenusFeature.SkillInheritance))
        {
            ProtagonistName = protagonist,
            MemberName = context.Names.Character,
            SkillName = id => skills.LabelHashOf(id) is { } hash
                && context.Library.FindByLabelHash(hash) is { } name ? Clean(name.Text) : null,
            Costs = () => costs.Table,
            Mag = () => context.Find<IBattlePurse>()?.Mag(),
        });
        screens.Observe(new TestedScreensFallback(
            SkillInheritFocus.Screens, () => settings.Current.IsOn(CampMenusFeature.SkillInheritance), menuSpeech));

        var experiments = Table(ExperimentTable.ArchivePath, ExperimentTable.MaxSize, ExperimentTable.Parse);
        context.AddControls(
            settings.Input(CampMenusFeature.SpecialExperiments, new StartOnFirstInput(experiments.Start)));
        screens.Observe(new SpecialExperimentsFocus(Repeated(CampMenusFeature.SpecialExperiments))
        {
            ItemName = ItemName,
            Table = () => experiments.Table,
        });
        screens.Observe(new TestedScreensFallback(
            SpecialExperimentsFocus.Screens, () => settings.Current.IsOn(CampMenusFeature.SpecialExperiments),
            menuSpeech));
        // How many to make: its presses come from its hook, through the port.
        var made = new ExperimentCountFocus(
            Repeated(CampMenusFeature.SpecialExperiments, SpecialExperiments.CountClass))
        {
            ItemName = ItemName,
            Table = () => experiments.Table,
        };
        screens.Observe(made);
        context.Provide<IExperimentCountObserver>(made);
        screens.Observe(new TestedScreensFallback(
            [ExperimentCountFocus.Screen], () => settings.Current.IsOn(CampMenusFeature.SpecialExperiments),
            menuSpeech));

        var purify = Table(PurifyTable.ArchivePath, PurifyTable.MaxSize, PurifyTable.Parse);
        context.AddControls(settings.Input(MenusFeature.ShopPurify, new StartOnFirstInput(purify.Start)));
        screens.Observe(new ShopPurifyFocus(Repeated(MenusFeature.ShopPurify))
        {
            ItemName = ItemName,
            Table = () => purify.Table,
        });
        screens.Observe(new TestedScreensFallback(
            [ShopPurifyFocus.Screen], () => settings.Current.IsOn(MenusFeature.ShopPurify), menuSpeech));
        screens.Observe(new ShopResultsFocus(Repeated(MenusFeature.ShopResults))
        {
            ItemName = ItemName,
        });
        screens.Observe(new TestedScreensFallback(
            [ShopResultsFocus.Screen], () => settings.Current.IsOn(MenusFeature.ShopResults), menuSpeech));

        // The quantity step's presses come from its hook, through the port.
        var dishes = Table(DishTable.ArchivePath, DishTable.MaxSize, DishTable.Parse);
        context.AddControls(settings.Input(CampMenusFeature.CookingQuantity, new StartOnFirstInput(dishes.Start)));
        var quantity = new CookingQuantityFocus(Repeated(CampMenusFeature.CookingQuantity, CookingQuantity.ScreenClass))
        {
            ItemName = ItemName,
            Dishes = () => dishes.Table,
        };
        screens.Observe(quantity);
        context.Provide<ICookingQuantityObserver>(quantity);
        screens.Observe(new TestedScreensFallback(
            [CookingQuantityFocus.Screen], () => settings.Current.IsOn(CampMenusFeature.CookingQuantity), menuSpeech));
    }
}
