using Metaphor.Core.Announcements;
using Metaphor.Core.Features;

namespace Metaphor.Features.Menus;

/// <summary>Wires the Archetype Tree's list (#1728) for <see cref="MenusModule"/>: the list, which the hook layer hands
/// each tree frame, and its keys, the travel map list's bindings without the objective key.</summary>
internal static class ArchetypeTreeListWiring
{
    internal static void Register(FeatureContext context, IReaderSwitch reader, ArchetypeTreeFocus focus)
    {
        var settings = context.Settings;
        var list = new ArchetypeTreeList(
            focus, context.Output(CampMenusFeature.ArchetypeTree, CampMenusFeature.ArchetypeTreeList).Through(reader),
            context.Clock, // the mod's clock, which a replay follows (#1872)
            () => settings.Current is var now && now.IsOn(CampMenusFeature.ArchetypeTree)
                && now.IsOn(CampMenusFeature.ArchetypeTreeList))
        {
            Note = context.Report is { } report ? report.Note : null,
        };
        context.Provide(list);
        context.AddControls(settings.Input(
            CampMenusFeature.ArchetypeTreeList,
            new TravelMapKeys(list, () => TravelMapBindings.From(settings.Current) with { ObjectiveKey = 0, ObjectiveButton = 0 })));
    }
}
