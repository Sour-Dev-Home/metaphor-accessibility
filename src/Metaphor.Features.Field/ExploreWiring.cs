using System.Globalization;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The exploration stages of <see cref="FieldModule.Register"/> (#2185): the dev-mode probes and trail, scan by
/// direction, the area description, overview and chests-and-items keys, and the shoulder hold. A new exploration key's
/// wiring goes here.</summary>
internal static class ExploreWiring
{
    /// <summary>The dev-mode probes, the world-model check and the trail's polling and events (#1598, #1619, #1869,
    /// #1586); nothing without the dev log.</summary>
    public static void AddDevTools(FieldWiring w)
    {
        var context = w.Context;
        var report = w.Report;
        var field = w.Field;
        var gameField = w.GameField;
        var objective = w.Objective;
        if (w.Trail is { } trail)
        {
            // The probes (#1598, #1619) before the trail, so what they raise is written on the same read.
            SessionProbes.AddTo(context, gameField, field, () => objective.Spot(gameField.MapId()).Field);
            // The live check of the world model on each map entered (#1869 item 5), on its own read.
            if (WorldModelCompare.For(w.FieldLog, gameField, WorldObjects.ForMap,
                context.Clock) is { } compare)
            {
                context.AddControls(new EveryKeysRead(compare.Poll));
            }
            // After the field's controls, so an F9 or a callout they took this read is written on it.
            context.AddControls(new EveryKeysRead(trail.Poll));
            context.Events.ObserveFiles(trail);
            context.ItemGetWindows.Observe(trail);
            // Playthrough events from the other features (#1586), and each F8 mark by its number.
            if (PlaythroughEvents.In(context) is { } happenings)
            {
                happenings.Raised += trail.Heard;
            }
            if (report is not null)
            {
                report.Marked += number => trail.Mark("f8", number.ToString(CultureInfo.InvariantCulture));
            }
        }
    }

    /// <summary>Scan by direction, the area description, the area overview and the chests and items keys (#701, #698,
    /// #2169, #2171).</summary>
    public static void AddKeys(FieldWiring w)
    {
        var context = w.Context;
        var settings = w.Settings;
        var log = w.Log;
        var field = w.Field;
        var nearbyNames = w.NearbyNames;
        var place = w.Place;
        // Scan by direction (#701) and auto-walk (#184), testing: with the blocked bump (#929), the only controls that
        // take the pad's sticks. Each reads its setting on every read, as the stick reads skip settings.Input's gate.
        context.AddControls(new StickScan(
            field, context.Output(WalkFeature.StickScan).Now, feature => settings.Current.IsOn(feature),
            () => w.StickKeys().ScanKey, () => Nearby.RadiusFrom(settings.Current), nearbyNames,
            () => w.StickKeys().ScanButtons));
        // The area description key (#698): our hand-written text, built in, else the place's name.
        var descriptions = AreaDescriptions.Shipped(problem => log?.FieldRead("area descriptions: " + problem));
        var area = new AreaDescriptionControl(
            field, context.Output(FieldFeature.AreaDescription).Now, feature => settings.Current.IsOn(feature),
            () => w.FieldKeys().AreaKey, descriptions, place.Name)
        {
            Hold = () => w.FieldKeys().HoldButtons,
            Button = () => w.FieldKeys().AreaButton,
        };
        context.AddControls(area);
        // The area description on arrival (#1037), testing: once per area, the areas kept beside the doors gone through.
        context.AddControls(new AreaArrival(
            field, VisitedAreas.Load(context.ConfigFolder, problem => log?.FieldRead(problem)),
            () => settings.Current.IsOn(FieldFeature.AreaArrival), descriptions.Of,
            context.Output(FieldFeature.AreaArrival).Now, context.Clock));
        // The area overview (#2169): the whole map's doors, exits, chests and people (and shopkeepers, by the people
        // table's rows whose talk opens a shop, testing), and the doors gone through.
        w.OverviewKeys = settings.Live(OverviewBindings.From);
        var overview = AreaOverviewControl.AddTo(context, field, nearbyNames, w.OverviewKeys, map =>
            w.FieldTables.FileOf(map) is { } file ? w.Placements.Value.On(MapIconPoints.FieldName(file.A, file.B)) : [],
            w.AreaExits);
        // Which kind of shop a door leads to (#2526), from the shipped doors and the people inside.
        overview.ShopKind = new ShopKinds(
            FieldLinks.ForMap, map => w.FieldTables.FileOf(map) is { } file ? MapIconPoints.FieldName(file.A, file.B) : null,
            field => w.Placements.Value.On(field)).Of;
        // Its quest givers and turn-ins (#2429), testing, as the nearby list's.
        overview.QuestRoles = w.QuestRoles;
        // The same doors and exits as a category of the nearby list, to be guided to (#2525), testing.
        if (w.Controls is { } controls)
        {
            controls.Places = overview.Places;
        }
        // The field's "tell me more" key (#1037): the area's description, then its doors and exits.
        context.AddControls(new FieldMoreKey(
            field, context.Output(FieldFeature.AreaDescription, FieldFeature.AreaOverview).Now,
            feature => settings.Current.IsOn(feature), w.OverviewKeys, area.Line, overview.Details));
        // The chests and items of the whole area (#2171), testing: a list, and guidance to the nearest unopened one.
        w.CollectKeys = settings.Live(CollectableBindings.From);
        context.AddControls(new CollectablesControl(
            field, nearbyNames.Apply, context.Output(FieldFeature.Collectables).Now, feature => settings.Current.IsOn(feature),
            w.CollectKeys, w.Controls!.GuideTo));
        AddEnemyWeaknesses(w);
    }

    /// <summary>The enemy weaknesses key (#2211), testing: the nearest field enemy's fight from the enemy and encounter
    /// tables, read from the player's own archive on the first press; in dev mode, the log tying an enemy to its battle.
    /// </summary>
    private static void AddEnemyWeaknesses(FieldWiring w)
    {
        var context = w.Context;
        var settings = w.Settings;
        var log = w.FieldLog;
        var tables = new EnemyTableSource(context.OpenArchive, line => log?.Invoke(line), context.Background);
        bool On() => settings.Current.IsOn(FieldFeature.EnemyWeaknesses);
        // The name once the game has compiled it, as a person's (GameNamesGate): the label hash EnemyID.bin gives the id.
        string? Name(int id) => tables.Tables?.NameHashOf(id) is { } hash &&
            context.Library.FindByLabelHash(hash) is { } message &&
            context.Cleaner.Clean(message.Text).Split('\n', 2)[0].Trim() is { Length: > 0 } name
                ? name
                : null;
        w.WeaknessKeys = settings.Live(EnemyWeaknessBindings.From);
        context.AddControls(new EnemyWeaknessesControl(
            w.Field, context.Output(FieldFeature.EnemyWeaknesses).Now, On, w.WeaknessKeys,
            enemy => EnemyWeaknesses.Line(
                enemy.Encounter, tables.Encounters, tables.Tables is { } read ? read.Row : null, Name),
            () => _ = tables.Start())
        {
            Log = log,
        });
        // Dev mode only: the nearest enemy's encounter beside the enemies of the battle that follows.
        if (log is not null && PlaythroughEvents.In(context) is { } happenings)
        {
            var tie = new EncounterTieLog(w.Field, context.Clock, log, () => tables.Encounters)
            {
                On = On,
                Load = () => _ = tables.Start(),
            };
            happenings.Raised += tie.Heard;
            context.AddControls(tie);
        }
    }

    /// <summary>The field's key list and the shoulder hold (#811, #2042).</summary>
    public static void AddShoulderHold(FieldWiring w)
    {
        var context = w.Context;
        var settings = w.Settings;
        context.AddKeys(FieldKeys.All);
        // LB and RB held back in free roam until let go, so the reader's and the list's chords open no screen (#811),
        // testing. Through the timed run too (#2042), where the reader's chord still works.
        var shoulders = new FieldShoulderHold(
            w.FieldKeys, settings.Live(s => ReaderBinding.From(s).Buttons), new FreeRoamGate(w.RunReads))
        {
            ScanButtons = () => w.StickKeys().ScanButtons,
            OverviewButtons = () => w.OverviewKeys().Buttons | w.OverviewKeys().DetailsButtons | w.CollectKeys().GuideButtons |
                w.CollectKeys().ListButtons | w.WeaknessKeys().Buttons,
        };
        context.AddShoulderHold(() => settings.Current.IsOn(FieldFeature.ShoulderHold) ? shoulders.Held() : 0);
    }
}
