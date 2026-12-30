using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Wires the tutorial pop-ups, the System tutorial list, the travel map and the place names for
/// <see cref="MenusModule"/>.</summary>
internal static class PopupsAndMapsWiring
{
    // Tutorial pop-ups speak through the reader too, once their table has loaded (#118). They aren't the dialogue
    // window's speech, so closing that window doesn't stop them. While one is up, the dialogue's repeat binding says
    // its page again (by-ear finding of 2026-11-21), unless the tutorials' setting is off. The menus' speech says the
    // tutorial list's rows.
    internal static void RegisterTutorials(FeatureContext context, IReaderSwitch reader, IAnnouncer menuSpeech)
    {
        var settings = context.Settings;
        var cleaner = context.Cleaner;
        var library = context.Library;
        var tutorials = context.Tutorials;
        // A pop-up's last page names the help key, while tested and while that key is on (#806).
        var tutorialPopups = new TutorialPopups(
            library, context.Output(MenusFeature.Tutorials).Through(reader), cleaner, () => tutorials.Table, context.Clock)
        {
            KeyHint = () => settings.Current is var now && now.IsOn(MenusFeature.TutorialKeyHint)
                && now.IsOn(MenusFeature.KeyHelp)
                    ? MenuKeys.Help.Keys(now)
                    : null,
            // The mod's own words after some chapter 1 pop-ups' last page, while tested (#1030).
            Guidance = number => TutorialGuidance.For(number, settings.Current),
        };
        // The System tutorial list's rows by the titles their pop-ups say, while tested (#806); off, positions.
        context.Screens.Observe(new TutorialListFocus(
            library, menuSpeech, cleaner, () => tutorials.Table, () => settings.Current.IsOn(MenusFeature.TutorialList)));
        // The System Story list's rows by their titles, while tested (#1454); off, positions.
        context.Screens.Observe(new StoryListFocus(
            context.FilePositions, menuSpeech, cleaner, () => settings.Current.IsOn(MenusFeature.StoryList)));
        // The Memorandum list's rows by their entries' titles (#1087); off, positions. The game's entry
        // table, which names each entry's title, is read once the setting is first on.
        var memorandum = new MemorandumBookIdSource(
            context.OpenArchive, line => context.Log?.Requested("Memorandum", line), context.Background);
        context.AddControls(settings.Input(MenusFeature.MemorandumList, new StartOnFirstInput(memorandum.Start)));
        context.Screens.Observe(new MemorandumListFocus(
            context.FilePositions, () => memorandum.Table, menuSpeech, cleaner,
            () => settings.Current.IsOn(MenusFeature.MemorandumList))
        {
            // The tab's name and place on a tab switch, while tested (#1726).
            TabNames = library,
            SayTabs = () => settings.Current is var now && now.IsOn(MenusFeature.MemorandumList)
                && now.IsOn(MenusFeature.MemorandumTabs),
        });
        // An opened entry's title and pages, while tested (#1087), through the same table.
        context.Screens.Observe(new MemorandumEntryFocus(
            context.FilePositions, () => memorandum.Table, menuSpeech, cleaner,
            () => settings.Current.IsOn(MenusFeature.MemorandumEntries)));
        // A Story entry's pop-up, title and pages, while tested (#1454): it looks like a tutorial's and is spoken the
        // same way, from the story table loaded with the tutorials'.
        var storyPopups = new StoryPopups(
            library, context.Output(MenusFeature.StoryList).Through(reader), cleaner, () => tutorials.Story, context.Clock);
        context.Provide(tutorialPopups);
        context.Provide(storyPopups);
        context.Provide(new PopupOnScreen(
            () => (settings.Current.IsOn(MenusFeature.Tutorials) ? tutorialPopups.OnScreen : null)
                ?? (settings.Current.IsOn(MenusFeature.StoryList) ? storyPopups.OnScreen : null)));
    }

    // The travel map's destination, read on its first use, and the field map's place name.
    internal static void RegisterMaps(
        FeatureContext context, IReaderSwitch reader, TipStore tips, FocusedRowMemory focusedRow)
    {
        var settings = context.Settings;
        var travelMapSpeech = context.Output(CampMenusFeature.TravelMap).Through(reader);
        // The trip line (#2201), from data/travel/ in the mod folder, read on its first use while tested.
        var trips = new Lazy<TravelTrips>(() => TravelTrips.Load(
            Path.Combine(context.ModFolder, "data", "travel"), problem => context.Log?.MapSeen("trips", problem)));
        // The destination's quests by state (#2242), while tested, named from the game's quest names file.
        var serials = context.Serials;
        var cleaner = context.Cleaner;
        var questLine = new TravelMapQuestLine(
            () => settings.Current.IsOn(CampMenusFeature.TravelMapQuests), context.FilesById,
            () => context.Find<ITravelQuests>(),
            quest => serials.FindByLabelHash(MessageSerials.QuestNames, MessageLibrary.LabelHash(
                string.Create(CultureInfo.InvariantCulture, $"QuestName_{quest:D3}"))) is { } serial
                    ? serials.TextOf(serial, cleaner)
                    : null);
        context.Provide(questLine);
        context.Provide(new TravelMapDestination(
            context.FilesById, travelMapSpeech, context.Cleaner,
            context.Clock)
        {
            Quests = name => questLine.Line(name),
            Trip = TravelTrips.Gated(
                () => settings.Current.IsOn(CampMenusFeature.TravelMapTrips), () => trips.Value,
                context.TravelPosition, context.StoryFlag),
            FirstRead = () =>
            {
                if (settings.Current.IsOn(CampMenusFeature.TravelMap))
                {
                    tips.Say(
                        WorldMapTip.Id, WorldMapTip.Text, context.Output(CampMenusFeature.TravelMap).Now,
                        fits: () => context.Find<TravelMapList>()?.Showing != false);
                }
            },
        });
        // The dev-mode days check (#2201): only the development-only hooks call it.
        var everyRegion = new Lazy<TravelTrips>(() => TravelTrips.Load(
            Path.Combine(context.ModFolder, "data", "travel"), problem => context.Log?.MapSeen("trips", problem),
            TravelDaysCheck.Files));
        context.Provide(new TravelDaysCheck(
            () => everyRegion.Value, context.StoryFlag, context.TravelPosition,
            line => context.Log?.MapSeen("days", line)));
        context.Provide(new FieldMapName(
            context.Output(MenusFeature.PlaceNames).Through(reader), context.Cleaner,
            context.Output(MenusFeature.FieldMapPlace).Through(reader)));
        // The area map opened from the field, by the field's scene, while tested (#2025); X says it again.
        if (context.Find<IAreaMap>() is { } map)
        {
            var areaMap = new AreaMapScreen(
                map, focusedRow.Tap(context.Output(MenusFeature.AreaMap).Through(reader)), context.Cleaner,
                () => context.BoundKeys.LiveName(GameActions.Cancel, context.LastDevice.Known), context.Clock,
                () => settings.Current.IsOn(MenusFeature.AreaMap))
            {
                SayPositions = new PositionSpeech(() => settings.Current).Say,
            };
            context.Events.ObserveFiles(areaMap);
            context.Cursors.Observe(areaMap);
            context.Events.ObserveSerials(areaMap);
            context.AddControls(settings.Input(MenusFeature.AreaMap, areaMap));
        }
    }
}
