using Metaphor.Core.Announcements;
using Metaphor.Core.Features;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Wires the travel map's destination list (#1579) for <see cref="MenusModule"/>: the list, which the hook
/// layer hands each map frame, its keys, and its line in the help.</summary>
internal static class TravelMapWiring
{
    internal static void Register(FeatureContext context, IReaderSwitch reader, TipStore tips, KeyHelp help)
    {
        var settings = context.Settings;
        var destination = context.Find<TravelMapDestination>()
            ?? throw new InvalidOperationException("the travel map list needs the travel map's destination speech");
        var output = context.Output(MenusFeature.TravelMap, MenusFeature.TravelMapList);
        var list = new TravelMapList(
            context.FilesById, output.Through(reader), context.Cleaner, () => Environment.TickCount64,
            () => settings.Current is var now && now.IsOn(MenusFeature.TravelMap) && now.IsOn(MenusFeature.TravelMapList))
        {
            FirstOpen = text => tips.Say(TravelMapList.TipId, text, output.Now),
            KeyNames = () => (MenuKeys.TravelMapNext.Keys(settings.Current), MenuKeys.TravelMapPrevious.Keys(settings.Current)),
            Jumped = destination.Quiet,
        };
        context.Provide(list);
        context.AddControls(settings.Input(
            MenusFeature.TravelMapList, new TravelMapKeys(list, () => TravelMapBindings.From(settings.Current))));
        help.AddExtra(list.HelpLine);
    }
}
