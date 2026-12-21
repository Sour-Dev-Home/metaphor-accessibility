using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>The auto-walk and map-cursor stages of <see cref="FieldModule.Register"/> (#2185): the map cursor with its
/// bookmarks, and auto-walk with the enemy cues it pauses for. A new walking feature's wiring goes here.</summary>
internal static class WalkWiring
{
    /// <summary>The blocked-bump log and its recorder (#2198), set on <paramref name="w"/> (which needs its nav files and
    /// meshes), and the confirmed spots of a field file, none while <see cref="WalkFeature.RouteAroundBumps"/> is off.
    /// </summary>
    public static Func<int, int, IReadOnlyList<Vector3>> BumpSpots(FieldWiring w)
    {
        var context = w.Context;
        var settings = w.Settings;
        var log = w.Log;
        var devMode = context.DevMode;
        var store = BumpObstacles.Load(context.ConfigFolder, problem => log?.FieldRead(problem));
        w.BumpLog = store;
        w.BumpRecorder = new BumpRecorder(
            store, w.NavFiles, w.NavMeshes.Load, PropFootprints.For, () => devMode.IsOn,
            () => context.Time.GetUtcNow().ToUnixTimeSeconds(), w.Field.Read);
        return store.SpotsWhen(() => settings.Current.IsOn(WalkFeature.RouteAroundBumps));
    }

    /// <summary>The map cursor with bookmarks, added to the controls (#877, #1028).</summary>
    public static void AddMapCursor(FieldWiring w)
    {
        var context = w.Context;
        var settings = w.Settings;
        var log = w.Log;
        var field = w.Field;
        var edges = w.Edges;
        var objective = w.Objective;
        var nearbyNames = w.NearbyNames;
        // The map cursor with bookmarks (#877), testing: before the field's controls, so while it is out its keys and
        // chords are its own. The bookmarks file is in the mod's config folder; the walking map loads as the wall
        // tones' does, and the icon points as the objective guidance's.
        var bookmarks = MapBookmarks.Load(context.ConfigFolder, problem => log?.FieldRead(problem));
        // Its #1028 options are each a testing setting, read on each use; the walk option hands auto-walk's key on.
        w.StickKeys = settings.Live(StickBindings.From);
        // Auto-walk, made below, takes the walk key after the field's controls have polled the beacon the cursor starts.
        w.MapCursor = new MapCursor(
            field, context.Output(WalkFeature.MapCursor).Now,
            () => settings.Current.IsOn(WalkFeature.MapCursor), settings.Live(CursorBindings.From),
            w.FieldKeys, bookmarks,
            map => edges.For(map) is { IsCompletedSuccessfully: true } loaded ? loaded.Result : null,
            objective.Marks, w.Controls!.GuideTo, nearbyNames,
            () => new CursorOptions(
                settings.Current.IsOn(WalkFeature.CursorNorthUp), settings.Current.IsOn(WalkFeature.CursorListener),
                settings.Current.IsOn(WalkFeature.CursorWalls),
                settings.Current.IsOn(WalkFeature.CursorWalk) && settings.Current.IsOn(WalkFeature.AutoWalk),
                settings.Current.IsOn(FieldFeature.ClockHours)),
            w.WalkKeys, () => w.AutoWalk?.Walking == true);
        context.AddControls(w.MapCursor);
    }

    /// <summary>Auto-walk (#184), and the enemy awareness, strike-in-reach, Squad Battle and sight-zone cues, with the
    /// enemy-close warning auto-walk pauses for (#2144), added to the controls.</summary>
    public static void AddAutoWalk(FieldWiring w)
    {
        var context = w.Context;
        var settings = w.Settings;
        var report = w.Report;
        var clock = w.Clock;
        var field = w.Field;
        var guide = w.Controls!;
        var autoWalk = new AutoWalk(
            field, () => guide.GuideBearing, context.Output(WalkFeature.AutoWalk).Now,
            () => settings.Current.IsOn(WalkFeature.AutoWalk), w.WalkKeys, clock,
            () => settings.Current.IsOn(WalkFeature.KeyboardWalk) ? MoveKeys.From(settings.Current) : null,
            start: guide.WalkStart, guiding: () => guide.Guiding, avoid: guide.Replan,
            interruptions: () => guide.Interruptions, note: report is null ? null : report.Note,
            route: () => settings.Current.IsOn(WalkFeature.AutoWalkRoute) ? guide.GuideRoute : [],
            hold: () => w.EnemyClose?.Close == true);
        w.AutoWalk = autoWalk;
        context.AddControls(autoWalk);
        // The enemy awareness, strike-in-reach and Squad Battle cues, the sight-zone pulse the sonar asks about and the
        // enemy-close warning auto-walk pauses for (#2144).
        var walker = autoWalk;
        var enemyCues = EnemyCuesWiring.Register(
            context, field, w.Samples, w.Edges, () => walker.Walking, report is null ? null : report.Note);
        w.EnemyPulse = enemyCues.Pulse;
        w.EnemyClose = enemyCues.Close;
    }
}
