using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Features;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Wires the travel map's destination list (#1579) for <see cref="MenusModule"/>: the list, which the hook
/// layer hands each map frame, its keys, and its line in the help.</summary>
internal static class TravelMapWiring
{
    /// <summary>What the repeat binding says with the travel map up (#1761): the destination its pin is on, and nothing
    /// with the pin between places, so no closed menu's row is said over the map. Off the map (<paramref name="onMap"/>: it is down, or under a menu
    /// screen whose cursor is still called, a question about the place, say), <paramref name="row"/>'s line. X is not in
    /// the map's guide set (docs/findings/guide-set-by-screen-class-static.md).</summary>
    internal static Func<string?> Repeat(
        TravelMapList list, TravelMapDestination destination, Func<bool> onMap, Func<string?> row) =>
        () => !onMap() ? row() : list.PinOnPlace ? destination.Current : null;

    internal static TravelMapList Register(FeatureContext context, IReaderSwitch reader, TipStore tips, KeyHelp help)
    {
        var settings = context.Settings;
        var destination = context.Find<TravelMapDestination>()
            ?? throw new InvalidOperationException("the travel map list needs the travel map's destination speech");
        var output = context.Output(CampMenusFeature.TravelMap, CampMenusFeature.TravelMapList);
        // The field module provides the objective's places after this one registers, so it is found on each press.
        var happenings = PlaythroughEvents.In(context);
        // Timed by the mod's clock, which a replay of a recording follows (#1872).
        var list = new TravelMapList(
            context.FilesById, output.Through(reader), context.Cleaner, context.Clock,
            () => settings.Current is var now && now.IsOn(CampMenusFeature.TravelMap)
                && now.IsOn(CampMenusFeature.TravelMapList))
        {
            FirstOpen = text => tips.Say(
                TravelMapList.TipId, text, output.Now, fits: () => context.Find<TravelMapList>()?.Showing != false),
            KeyNames = () => (MenuKeys.TravelMapNext.Keys(settings.Current), MenuKeys.TravelMapPrevious.Keys(settings.Current)),
            Jumped = destination.Quiet,
            Opened = destination.QueueNext,
            QuestLine = context.Find<TravelMapQuestLine>() is { } quests ? quests.Line : null,
            // Why a list key did nothing, in the report log (#1579: by ear 2026-12-05, U and Y left no trace).
            Note = context.Report is { } report ? report.Note : null,
            Objective = () => context.Find<IObjectivePlaces>()?.Find() ?? new([], false, null),
            // In dev mode, the trail's place lines, from which the trail map tool learns each field's place (#1593).
            PinMoved = happenings is null ? null : place => happenings.Raise(new("place", null, [
                new("region", place.Region.ToString(CultureInfo.InvariantCulture)),
                new("place", place.Place.ToString(CultureInfo.InvariantCulture))])),
        };
        context.Provide(list);
        context.AddControls(settings.Input(
            CampMenusFeature.TravelMapList, new TravelMapKeys(list, () => TravelMapBindings.From(settings.Current))));
        help.AddExtra(list.HelpLine);
        return list;
    }
}
