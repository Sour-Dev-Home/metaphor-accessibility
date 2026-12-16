using Metaphor.Core.Announcements;
using Metaphor.Core.Features;
using Metaphor.Core.Input;

namespace Metaphor.Features.Menus;

/// <summary>Wires the Archetype Tree's list (#1728) for <see cref="MenusModule"/>: the list, which the hook layer hands
/// each tree frame, its keys, the travel map list's bindings without the objective key, and the hold that keeps their
/// chord's first button from the game (#1996).</summary>
/// <remarks>The game switches character on LB and RB here as they go down, which moves the cursor, so LB with the D-pad
/// jumped from another character's archetype (docs/findings/archetype-tree-character-and-buttons-static.md). So while the
/// tree is up the chord's held button is kept back (<see cref="ShoulderTaps"/>), though a menu is open: let go alone, it
/// reaches the game as a tap and switches character then.</remarks>
internal static class ArchetypeTreeListWiring
{
    internal static ArchetypeTreeList Register(FeatureContext context, IReaderSwitch reader, ArchetypeTreeFocus focus)
    {
        var settings = context.Settings;
        bool On() => settings.Current is var now && now.IsOn(CampMenusFeature.ArchetypeTree)
            && now.IsOn(CampMenusFeature.ArchetypeTreeList);
        TravelMapBindings Bindings() =>
            TravelMapBindings.From(settings.Current) with { ObjectiveKey = 0, ObjectiveButton = 0 };
        var list = new ArchetypeTreeList(
            focus, context.Output(CampMenusFeature.ArchetypeTree, CampMenusFeature.ArchetypeTreeList).Through(reader),
            context.Clock, // the mod's clock, which a replay follows (#1872)
            On)
        {
            Note = context.Report is { } report ? report.Note : null,
        };
        context.Provide(list);
        context.AddControls(settings.Input(CampMenusFeature.ArchetypeTreeList, new TravelMapKeys(list, Bindings)));
        context.AddShoulderHold(
            () => On() && list.HoldsShoulder && Bindings() is var keys && (keys.NextButton | keys.PreviousButton) != 0
                ? keys.HoldButtons & ShoulderTaps.Holdable
                : 0,
            inMenus: true);
        return list;
    }
}
