using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>Wires the chapter 1 screens no session has opened yet (#2124): skill inheritance, the shop's Purify list and
/// results, and the cooking quantity step, each while tested; off, each says its position as an unknown screen would.
/// </summary>
internal static class UnseenScreensWiring
{
    internal static void Register(
        FeatureContext context, IReaderSwitch reader, IAnnouncer menuSpeech, Func<string?> protagonist)
    {
        var settings = context.Settings;
        var screens = context.Screens;
        var cleaner = context.Cleaner;
        ArchiveTableSource<T> Table<T>(string path, int maxSize, Func<byte[], T?> parse) where T : class =>
            new(path, maxSize, parse, context.OpenArchive, line => context.Log?.Requested("ScreenTables", line),
                context.Background);
        string? Clean(string text) => cleaner.Clean(text) is { Length: > 0 } cleaned ? cleaned : null;
        string? ItemName(int id) => context.ItemName(id) is { } name ? Clean(name) : null;

        // The costs, and the names by ID from the same tables as battle's skill costs, from the player's own archive.
        var costs = Table(SkillInheritCosts.ArchivePath, SkillInheritCosts.MaxSize, SkillInheritCosts.Parse);
        var skills = new SkillCostSource(
            context.OpenArchive, line => context.Log?.Requested("InheritSkills", line), context.Background);
        context.AddControls(settings.Input(CampMenusFeature.SkillInheritance, new StartOnFirstInput(costs.Start)));
        context.AddControls(settings.Input(CampMenusFeature.SkillInheritance, new StartOnFirstInput(skills.Start)));
        screens.Observe(new SkillInheritFocus(context.Output(CampMenusFeature.SkillInheritance).Through(reader))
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

        var purify = Table(PurifyTable.ArchivePath, PurifyTable.MaxSize, PurifyTable.Parse);
        context.AddControls(settings.Input(MenusFeature.ShopPurify, new StartOnFirstInput(purify.Start)));
        screens.Observe(new ShopPurifyFocus(context.Output(MenusFeature.ShopPurify).Through(reader))
        {
            ItemName = ItemName,
            Table = () => purify.Table,
        });
        screens.Observe(new TestedScreensFallback(
            [ShopPurifyFocus.Screen], () => settings.Current.IsOn(MenusFeature.ShopPurify), menuSpeech));
        screens.Observe(new ShopResultsFocus(context.Output(MenusFeature.ShopResults).Through(reader))
        {
            ItemName = ItemName,
        });
        screens.Observe(new TestedScreensFallback(
            [ShopResultsFocus.Screen], () => settings.Current.IsOn(MenusFeature.ShopResults), menuSpeech));

        // The quantity step's presses come from its hook, through the port.
        var dishes = Table(DishTable.ArchivePath, DishTable.MaxSize, DishTable.Parse);
        context.AddControls(settings.Input(CampMenusFeature.CookingQuantity, new StartOnFirstInput(dishes.Start)));
        var quantity = new CookingQuantityFocus(context.Output(CampMenusFeature.CookingQuantity).Through(reader))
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
