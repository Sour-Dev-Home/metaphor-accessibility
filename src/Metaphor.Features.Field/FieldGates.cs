using Metaphor.Core.Features;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>Wires the field reads' stack of setting gates, for <see cref="FieldModule"/>: the game's reads under each
/// opt-in gate, outermost the pickups' names (#1584).</summary>
internal static class FieldGates
{
    internal static IFieldReads Build(FeatureContext context, FieldTablesSource fieldTables, IFieldReads gameField)
    {
        var settings = context.Settings;
        var log = context.Log;
        var cleaner = context.Cleaner;
        // Pickups (#949, #950) and objects to examine (#949) reach the field's features only while their setting is on.
        // A locked player ends free roam too, only while field.lockPause is on (#702). An opened chest is a plain object
        // only while field.openedChests is on (#1306). A person to check is something to examine only while
        // field.checkPrompts is on (#949). A thing to examine takes the game's name for the examine point beside it only
        // while field.examineNames is on (#687): the map's layout files are read off the game's thread, and the words are
        // the AccessPointName.msg labels the game compiled. The examine points with nothing on them are things to examine
        // of their own only while field.examinePoints is on (#949). A person takes their NpcName.msg name only while
        // field.peopleNames is on, and a door its place only while field.doorNames is on (#687; #1619 adds the data's).
        var examinePoints = ExaminePointSource.FromArchive(
            context.OpenArchive, line => log?.FieldRead(line), context.Background);
        Func<string, string?> pointWords =
            hash => ExamineNamesGate.Words(context.Library.FindByLabelHash(hash), cleaner.Clean);
        // Free roam also ends while the settings menu is open and asks for quiet (#1446), so every sound that goes through
        // the free-roam gate stops; the menu's wiring provides the read, and without it nothing is quiet.
        var menuQuiet = context.Find<SettingsMenuQuietNow>();
        // Our data's pickups (#1584), shipped as data/fields/*-interactables.json: a bookshelf access point, which gives
        // no item, is something to examine (#1664); a pickup stays "Item" until taken (#1710). A data pickup whose
        // gather bit reads set is skipped, as the live unit's bit already drops a taken one.
        var pickupData = PickupTable.Load(
            Path.Combine(context.ModFolder, "data", "fields"), problem => log?.FieldRead("pickup data: " + problem));
        return new PickupDataGate(new ExamineNamesGate(new ExaminePointsGate(new GameNamesGate(new DoorDestinationsGate(new OptInListsGate(
            new CheckPromptsGate(
                new OpenedChestsGate(
                    new InputLockGate(
                        new SettingsMenuQuietGate(
                            // Dev mode only: each change of a door's state, to settle what the numbers mean (#2056).
                            log is null ? gameField : new DoorStateLog(gameField, log.FieldRead),
                            () => menuQuiet is not null && menuQuiet.Read()),
                        () => settings.Current.IsOn(FieldFeature.LockPause)),
                    () => settings.Current.IsOn(ExamineFeature.OpenedChests)),
                () => settings.Current.IsOn(ExamineFeature.CheckPrompts)),
            () => OptInListsGate.From(settings.Current)), FieldLinks.ForMap, fieldTables.MapNameHash,
            () => settings.Current.IsOn(ExamineFeature.DoorDestinations)), context.Library.FindByLabelHash, cleaner.Clean,
            () => settings.Current.IsOn(ExamineFeature.PeopleNames), () => settings.Current.IsOn(ExamineFeature.DoorNames)),
            fieldTables.FileOf, examinePoints.For, pointWords, context.StoryFlag,
            () => settings.Current.IsOn(ExamineFeature.ExaminePoints)),
            fieldTables.FileOf, examinePoints.For, pointWords, () => settings.Current.IsOn(ExamineFeature.ExamineNames)),
            fieldTables.FileOf, pickupData, context.PickupTaken, pointWords);
    }
}
