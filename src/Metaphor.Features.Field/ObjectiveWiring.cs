using Metaphor.Core;
using Metaphor.Core.Features;
using Metaphor.Core.Menus;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>Builds the objective guide and the objective places the travel map reads, for <see cref="FieldModule"/>
/// (#1858, split from it): the field's icon points and minimap frames read from the archive off the game's thread, the
/// hand-written waypoints, marker gates and free rows, the exit and story-trigger fallbacks and the look-ahead index.</summary>
internal static class ObjectiveWiring
{
    internal static ObjectiveGuide Register(
        FeatureContext context, FieldTablesSource fieldTables, IFieldReads field, Action<string> navLog,
        NavMeshSource navMeshes, IRoutePlanner routes, FieldMechanisms mechanisms, Func<int, string?> mapName,
        Lazy<PeoplePlacements> placements)
    {
        var settings = context.Settings;
        var log = context.Log;
        // "Guide me to the objective" (#652), testing: the field's icon points read from the archive per field, and the
        // minimap frames that convert them to world once, both off the game's thread. A field in
        // data/objectives/map-to-world.json overrides its frame; the hand-written waypoints and the marker gates are
        // waypoints.json (a bad file is left out, said in the dev log).
        var objectiveData = ObjectiveData.Load(
            Path.Combine(context.ModFolder, "data", "objectives"), problem => log?.FieldRead("objectives: " + problem));
        var iconPoints = MapIconPointSource.FromArchive(context.OpenArchive, navLog, context.Background);
        // The look-ahead rule (#1593): the fields holding each row's targets, and data/objectives/places.json's links
        // from a field to its travel map place, for the travel map's objective key.
        var targetFields = new ObjectiveFieldIndex(iconPoints, objectiveData.Waypoints, objectiveData.MarkerGates);
        Func<GameDate?> today = context.Find<IGameCalendar>() is { } calendar ? calendar.Today : () => null;
        // Where a Follower or a quest's giver is now (#2246), for the Followers and quest lists' details key, which gate
        // it on their own testing setting.
        context.Provide<IPeopleWhereNow>(new WhereNow(
            () => placements.Value, () => QuestGivers.Shipped(problem => log?.FieldRead("quests: " + problem)), today,
            context.StoryFlag, mapName));
        var exits = FieldExitSource.FromArchive(context.OpenArchive, navLog, context.Background);
        // In a side dungeon (#2420, #2421, #2422, #2434), testing: with its quest accepted, the way in from the entrance,
        // the floor's boss door or the nearest thing that ends the quest there, from the shipped doors, the script exits
        // and data/quests/quests.json; else the game's kind-6 icon points there.
        var sideDungeons = new SideDungeonGuide(
            () => settings.Current.IsOn(FieldFeature.ObjectiveSideDungeons), (a, b) => FieldLinks.For(a, b)?.Doors,
            exits.For, fieldTables.FileOf, context.QuestState,
            () => SideDungeonGuide.ShippedQuests(problem => log?.FieldRead("quests: " + problem)),
            () => SideDungeonGuide.ShippedBossQuests(problem => log?.FieldRead("boss doors: " + problem)),
            () => SideDungeonGuide.ShippedFloorEnds(problem => log?.FieldRead("floor ends: " + problem)));
        // A quest chosen on the game's quest list leads O instead of the story (#2239, #2240), testing: its places from
        // data/quests/quests.json, built in, read on first use; its live state from the quest records (#2433).
        var followOn = () => settings.Current.IsOn(FieldFeature.FollowQuest);
        var followOutput = context.Output(FieldFeature.FollowQuest);
        // The line back to the story waits for free roam; the key's answer is the quest list's to say.
        var follow = new FollowedQuest(
            () => QuestRoutes.Shipped(problem => log?.FieldRead("quests: " + problem)), context.QuestState, followOn,
            followOutput.Now, new FreeRoamGate(field));
        context.Provide(follow);
        var followKey = new QuestFollowKey(context.Find<IQuestListFocus>, follow, () => settings.Current);
        context.AddControls(settings.Input(FieldFeature.FollowQuest, followKey));
        context.AddShoulderHold(() => followOn() ? followKey.HeldButtons() : 0, inMenus: true);
        var followed = new QuestFollowGuide(
            follow, fieldTables.FileOf, exits.For, (a, b) => FieldLinks.For(a, b)?.Doors, context.StoryFlag, sideDungeons,
            exits.Loading);
        context.Provide<IObjectivePlaces>(new ObjectivePlaces(
            context.StoryFlag, () => fieldTables.Objectives, targetFields,
            TravelPlaceLinks.Load(Path.Combine(context.ModFolder, "data", "objectives"),
                problem => log?.FieldRead("objectives: " + problem)),
            () => field.MapId() is { } map && fieldTables.FileOf(map) is { } file ? MapIconPoints.FieldName(file.A, file.B) : null)
        {
            Followed = follow.Fields,
        });
        var rides = new Lazy<(IReadOnlyList<RideBoarding> Boardings, IReadOnlyList<RideLanding> Landings)>(
            () => FerryRides.Shipped(problem => log?.FieldRead("quests: " + problem)));
        (IReadOnlyList<RideBoarding> Boardings, IReadOnlyList<RideLanding> Landings) Rides() => rides.Value;
        return new ObjectiveGuide(
            context.StoryFlag, () => fieldTables.Objectives, fieldTables.FileOf, iconPoints,
            new OverriddenMapToWorld(objectiveData.Conversions, MiniMapFrameSource.FromArchive(context.OpenArchive, navLog, context.Background)),
            objectiveData.Waypoints, navMeshes.Get,
            // With no marker for the objective, the exit that leads on (#1215), or a lift (#2224, testing) or a ferry
            // ride (#2440, testing) there; rides from data/quests/quests.json, built in, between released fields only.
            new ExitFallback(exits,
                () => settings.Current.IsOn(FieldFeature.ObjectiveExits),
                new FieldLifts(mechanisms, () => settings.Current.IsOn(FieldFeature.ObjectiveLifts), mapName),
                new FerryRides(Rides, fieldTables.FileOf,
                    name => MapIconPoints.FileOf(name) is { } file && FieldLinks.For(file.A, file.B) is not null,
                    () => settings.Current.IsOn(FieldFeature.ObjectiveFerries), mapName)),
            objectiveData.MarkerGates, targetFields,
            // With no waypoint or marker, the next story trigger by the live flags (#652), testing: the triggers are
            // data/objectives/story-triggers.json, from tools/Metaphor.StoryFlags.
            new StoryTriggerGuess(
                StoryTriggers.Load(Path.Combine(context.ModFolder, "data", "objectives"),
                    problem => log?.FieldRead("objectives: " + problem)),
                TriggerVolumeSource.FromArchive(context.OpenArchive, navLog, context.Background).For,
                () => settings.Current.IsOn(FieldFeature.ObjectiveStoryTriggers), routes),
            new ObjectiveMenuRows(objectiveData.MenuRows, () => settings.Current.IsOn(FieldFeature.ObjectiveStoryTriggers)),
            BackgroundRun.On<BeaconTarget>(context.Background), objectiveData.FreeRows,
            // A person the game hasn't loaded, from data/people/placements.json (#2247), testing: built in, read on first
            // use; with no calendar read the date is unknown, so only gates that need no date are told.
            new ObjectivePeople(
                () => placements.Value, today, context.StoryFlag,
                () => field.Read()?.Units, () => settings.Current.IsOn(FieldFeature.ObjectivePeople)),
            // A loud looping sound by the target, from data/fields/ambient/ambient.json (#2259), testing: built in, read
            // on first use.
            new SoundLandmarks(() => SoundEmitters.Shipped(problem => log?.FieldRead("ambient: " + problem)),
                () => settings.Current.IsOn(FieldFeature.ObjectiveSoundLandmarks)),
            // The levers, talks or sneak enemies a stage still needs, from data/fields/stage-needs.json (#2410),
            // testing: built in, read on first use.
            new StageNeeds(StageNeeds.Shipped, () => settings.Current.IsOn(FieldFeature.ObjectiveNeeds),
                problem => log?.FieldRead("stage needs: " + problem)),
            sideDungeons, followed);
    }
}
