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
            context.OpenArchive, line => log?.FieldRead(line));
        Func<string, string?> pointWords =
            hash => ExamineNamesGate.Words(context.Library.FindByLabelHash(hash), cleaner.Clean);
        // Free roam also ends while the settings menu is open and asks for quiet (#1446), so every sound that goes through
        // the free-roam gate stops; the menu's wiring provides the read, and without it nothing is quiet.
        var menuQuiet = context.Find<SettingsMenuQuietNow>();
        // A pickup says its item while field.pickupNames is on (#1584): our data's pickups, shipped as
        // data/fields/*-interactables.json, named by the item tables. A data pickup whose gather bit reads set is
        // skipped, as the live unit's bit already drops a taken one. A bookshelf access point, which gives no item, is
        // something to examine whatever the setting (#1664).
        var pickupData = PickupTable.Load(
            Path.Combine(context.ModFolder, "data", "fields"), problem => log?.FieldRead("pickup data: " + problem));
        return new PickupNamesGate(new ExamineNamesGate(new ExaminePointsGate(new GameNamesGate(new DoorDestinationsGate(new OptInListsGate(
            new CheckPromptsGate(
                new OpenedChestsGate(
                    new InputLockGate(
                        new SettingsMenuQuietGate(
                            gameField,
                            () => menuQuiet is not null && menuQuiet.Read()),
                        () => settings.Current.IsOn(FieldFeature.LockPause)),
                    () => settings.Current.IsOn(FieldFeature.OpenedChests)),
                () => settings.Current.IsOn(FieldFeature.CheckPrompts)),
            () => OptInListsGate.From(settings.Current)), FieldLinks.ForMap, fieldTables.MapNameHash,
            () => settings.Current.IsOn(FieldFeature.DoorDestinations)), context.Library.FindByLabelHash, cleaner.Clean,
            () => settings.Current.IsOn(FieldFeature.PeopleNames), () => settings.Current.IsOn(FieldFeature.DoorNames)),
            fieldTables.FileOf, examinePoints.For, pointWords, context.StoryFlag,
            () => settings.Current.IsOn(FieldFeature.ExaminePoints)),
            fieldTables.FileOf, examinePoints.For, pointWords, () => settings.Current.IsOn(FieldFeature.ExamineNames)),
            fieldTables.FileOf, pickupData, context.ItemName, context.PickupTaken,
            () => settings.Current.IsOn(FieldFeature.PickupNames), pointWords);
    }
}
