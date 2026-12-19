using System.Globalization;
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
        context.AddControls(new AreaDescriptionControl(
            field, context.Output(FieldFeature.AreaDescription).Now, feature => settings.Current.IsOn(feature),
            () => w.FieldKeys().AreaKey, AreaDescriptions.Shipped(problem => log?.FieldRead("area descriptions: " + problem)),
            place.Name)
        {
            Hold = () => w.FieldKeys().HoldButtons,
            Button = () => w.FieldKeys().AreaButton,
        });
        // The area overview (#2169), testing: the whole map's doors, chests and people, and the doors gone through.
        w.OverviewKeys = settings.Live(OverviewBindings.From);
        AreaOverviewControl.AddTo(context, field, nearbyNames, w.OverviewKeys);
        // The chests and items of the whole area (#2171), testing: a list, and guidance to the nearest unopened one.
        w.CollectKeys = settings.Live(CollectableBindings.From);
        context.AddControls(new CollectablesControl(
            field, nearbyNames.Apply, context.Output(FieldFeature.Collectables).Now, feature => settings.Current.IsOn(feature),
            w.CollectKeys, w.Controls!.GuideTo));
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
                w.CollectKeys().ListButtons,
        };
        context.AddShoulderHold(() => settings.Current.IsOn(FieldFeature.ShoulderHold) ? shoulders.Held() : 0);
    }
}
