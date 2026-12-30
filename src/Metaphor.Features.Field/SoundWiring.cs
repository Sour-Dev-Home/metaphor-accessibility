using Metaphor.Core.Cues;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The sonar and sounds stages of <see cref="FieldModule.Register"/> (#2185): the sound bank, where sounds sit,
/// the wall tones, side paths and route pings, the sonar and its controls, and the blocked bump. A new sound feature's
/// wiring goes here.</summary>
internal static class SoundWiring
{
    /// <summary>The navigation floor, the sound bank and sets, stereo placement, the wall tones, the side paths and the
    /// route pings (#823, #841, #928, #830, #831, #2170).</summary>
    public static void BuildPlacement(FieldWiring w)
    {
        var context = w.Context;
        var settings = w.Settings;
        var log = w.Log;
        var report = w.Report;
        var clock = w.Clock;
        var field = w.Field;
        // The navigation sounds take turns (#823): the sonar waits for the beep and a route ping, and the wall tones
        // duck under them. The controls, made below, say whether the beep guides.
        w.Floor = new NavFloor(clock, () => w.Controls?.Beeping == true);
        // The generated navigation sounds (#841) ship as data/sounds/*.wav in the mod folder in two A/B sets (#928),
        // read at start and again on the reload key; a bad file is left out (said in the dev log) and its feature plays
        // the tone instead. Testing.
        var soundsFolder = Path.Combine(context.ModFolder, "data", "sounds");
        SoundBank LoadBank() => SoundBank.Load(soundsFolder, problem => log?.FieldRead("sounds: " + problem));
        w.LoadBank = LoadBank;
        var samples = new NavSamples(
            LoadBank(),
            () => settings.Current.IsOn(SoundFeature.SoundFiles),
            () => NavSamples.SoundSet.From(settings.Current),
            setName =>
            {
                report?.Note($"soundSet={setName}");
                log?.FieldRead($"soundSet={setName}");
            })
        {
            // Set 3's recorded sounds (ADR 0033, #636), testing; the generated ones fill every gap.
            Sampled = () => SampledSounds.On(settings.Current),
        };
        w.Samples = samples;
        // The settings menu's "Hear the sounds" rows ask this which sound the field plays now (#2067).
        context.Provide<INavSoundSource>(new NavSoundSource(samples, () => settings.Current));
        // Where the positional sounds come from (#903, #650, #1035) and the turn re-pings (#827, #831), all testing;
        // their settings and angles are read on each sound.
        var placement = new CuePlacement(
            () => settings.Current.IsOn(SoundFeature.BehindMuffle),
            () => CuePlacement.MuffleDegrees.From(settings.Current),
            () => settings.Current.IsOn(SoundFeature.HeightPan),
            () => settings.Current.IsOn(SoundFeature.NearFieldPan),
            () => settings.Current.IsOn(SoundFeature.SharpCentrePan),
            () => settings.Current.IsOn(SoundFeature.HeadShadow),
            () => settings.Current.IsOn(SoundFeature.Hrtf));
        w.Placement = placement;
        w.TurnDegrees = () =>
            settings.Current.IsOn(SoundFeature.TurnPings) ? TurnPings.Degrees.From(settings.Current) : null;
        // The wall tones (#830) and route pings (#831), testing; their limits are read on each probe and ping.
        var edges = new MapEdges(w.NavFiles, w.NavMeshes.Load, BackgroundRun.OnAsync<NavEdges?>(context.Background));
        w.Edges = edges;
        // While the map cursor is out, the sonar and the wall tones can be heard from it (#1028), made below.
        w.Listener = () => w.MapCursor?.Listener();
        w.Walls = new WallTones(
            field, context.Output(SoundFeature.WallTones).Cues, context.Output(SoundFeature.WallTones).Now,
            clock, () => settings.Current.IsOn(SoundFeature.WallTones),
            () => WallLimits.From(settings.Current), edges.For, w.Floor, w.FieldLog, samples,
            placement, w.Listener, () => WallNoise.From(settings.Current));
        // The edges data, shared by the edge callouts and the side paths' edges beside a branch (#2217).
        var edgePlaces = EdgeCallouts.Loader(w.NavFiles, BackgroundRun.On<EdgePlaces?>(context.Background));
        w.EdgePlaces = edgePlaces;
        // The openings, forks and dead ends ahead (#2170), testing, from the same cells as the walls, on each keyboard read;
        // with the drop callouts on too, an opening's words name a drop beside it (#2217).
        var sidePaths = new SidePaths(
            field, context.Output(SoundFeature.SidePaths).Now, context.Output(SoundFeature.SidePaths).Cues, clock,
            () => settings.Current.IsOn(SoundFeature.SidePaths), edges.For,
            () => context.SpeechProgress.IsSpeaking() is true, () => SidePaths.SoundFrom(settings.Current),
            w.FieldLog,
            new SidePathEdges(() => settings.Current.IsOn(SoundFeature.DropCallouts), edgePlaces, w.Crossings.Usable))
        {
            ClockHours = () => settings.Current.IsOn(FieldFeature.ClockHours),
            Exits = w.AreaExits,
        };
        context.AddControls(sidePaths);
        // Drops, the game's own drops and jumps, and stairs ahead (#2215, #2216), testing, from the shipped edges data;
        // a drop said pulses the controller too, behind its own switch (#2288, testing).
        context.AddControls(new EdgeCallouts(
            field, context.Output(SoundFeature.DropCallouts, SoundFeature.StairsCallouts).Now, clock,
            () => settings.Current.IsOn(SoundFeature.DropCallouts),
            () => settings.Current.IsOn(SoundFeature.StairsCallouts),
            edgePlaces,
            () => context.SpeechProgress.IsSpeaking() is true, w.Crossings.Usable, w.FieldLog,
            context.Output(SoundFeature.DropRumble).Rumble)
        {
            ClockHours = () => settings.Current.IsOn(FieldFeature.ClockHours),
        });
        // The noise loops (#1085) are made off the game's threads, ready for when the setting picks noise.
        _ = Task.Run(WallNoise.Warm);
        w.RoutePings = new RoutePings(
            field, context.Output(SoundFeature.RoutePings).Cues, clock,
            () => settings.Current.IsOn(SoundFeature.RoutePings),
            () => RoutePingLimits.From(settings.Current), w.Routes, BackgroundRun.On<RoutePlan>(context.Background),
            floor: w.Floor, log: w.FieldLog, samples: samples, placement: placement, turnDegrees: w.TurnDegrees);
    }

    /// <summary>The continuous sonar, its controls and the blocked bump (#827, #928, #915); the controls are added
    /// later, in <see cref="AddControls"/>, to keep their place in the list.</summary>
    public static void BuildSonar(FieldWiring w)
    {
        var context = w.Context;
        var settings = w.Settings;
        var report = w.Report;
        var log = w.Log;
        var clock = w.Clock;
        var field = w.Field;
        var samples = w.Samples;
        var objective = w.Objective;
        // The continuous sonar (#827, #928), testing: its mode and radius are read on each tick, and the hold chord
        // comes from its controls, made below.
        Func<SonarMode> sonarMode = () => (SonarMode)Sonar.ModeLimit.From(settings.Current);
        w.SonarMode = sonarMode;
        var sonarSpeech = context.Output(SoundFeature.Sonar).Now;
        // The scan pulse (#2287), testing: the sonar's range, sounds and placement, the edges data's ledges as drops and
        // the objective key's target.
        w.ScanPulse = new ScanPulseControl(
            field, context.Output(SoundFeature.ScanPulse).Cues, context.Output(SoundFeature.ScanPulse).Now, clock,
            () => settings.Current.IsOn(SoundFeature.ScanPulse), settings.Live(ScanPulseBindings.From),
            () => SonarLimits.RangeFrom(settings.Current), () => SonarLimits.From(settings.Current),
            () => ScanPulseLimits.From(settings.Current))
        {
            Ledges = map => map is { } id && w.EdgePlaces(id) is { IsCompletedSuccessfully: true } loaded
                && loaded.Result is { } places ? places.Ledges : [],
            Objective = view => settings.Current.IsOn(FieldFeature.ObjectiveGuidance)
                ? objective.Find(view.MapId, view.Pose).Target?.Unit : null,
            Names = w.NearbyNames,
            Samples = samples,
            // An enemy pings with the enemy pulse's sound (#2458).
            EnemySound = () => SightZoneSounds.From(settings.Current),
            Placement = w.Placement,
            Listener = w.Listener,
            Log = w.FieldLog,
        };
        var sonar = new Sonar(
            field, context.Output(SoundFeature.Sonar).Cues, clock,
            // Quiet while a scan pulse pings (#2287), so the pings are heard alone.
            w.ScanPulse.Quieting(() => settings.Current.IsOn(SoundFeature.Sonar)),
            w.FieldLog, w.NearbyNames, w.Floor, samples, w.Placement,
            sonarMode, () => w.SonarControls?.ChordHeld == true, () => SonarLimits.RangeFrom(settings.Current), w.Listener,
            () => SonarLimits.From(settings.Current),
            // A first-time tip for each kind, the first time it sounds (#1099).
            SonarTips.OnSounded(context.Tips, () => settings.Current, sonarSpeech, samples.Has),
            // The exit that leads on takes the exit voice ahead of the nearest door (#1215), with its testing setting.
            view => objective.ExitLeadingOn(view.MapId, view.Pose), w.Talked.Quiet);
        w.Sonar = sonar;
        FieldModule.NoteMarks(report, samples, sonar, w.FieldLog);
        var fieldKeys = settings.Live(FieldBindings.From);
        w.FieldKeys = fieldKeys;
        var sonarKeys = settings.Live(SonarBindings.From);
        w.SonarKeys = sonarKeys;
        // The reload key re-reads the sound files off the game's input thread (SonarControls' run), then swaps them in.
        w.SonarControls = new SonarControls(
            sonarKeys, fieldKeys, feature => settings.Current.IsOn(feature), sonarMode, sonar,
            context.Output(SoundFeature.SoundFiles).Now, field,
            () =>
            {
                var count = samples.Reload(w.LoadBank);
                var setName = samples.ActiveSetName;
                report?.Note($"sounds reloaded set={setName} files={count}");
                log?.FieldRead($"sounds reloaded set={setName} files={count}");
                return setName;
            },
            BackgroundRun.On<string>(context.Background));
        // The thud and its rumble (#915, testing) each behind its own setting; the bump is watched while either is on,
        // or while the stuck spots (#2462, testing) take each bump.
        var stuck = w.StuckSpots;
        w.BlockedBump = new BlockedBump(
            field, context.Output(SoundFeature.BlockedBump).Cues, clock,
            () => settings.Current.IsOn(SoundFeature.BlockedBump) || settings.Current.IsOn(SoundFeature.BumpRumble) ||
                settings.Current.IsOn(WalkFeature.RouteAroundStuck),
            samples, w.FieldLog, context.Output(SoundFeature.BumpRumble).Rumble,
            (map, pose) =>
            {
                w.BumpRecorder.Observe(map, pose);
                stuck.Bumped(map, pose);
            });
    }

    /// <summary>The sonar's controls, its quick toggle, the scan pulse and the blocked bump, in their place in the
    /// control order (#1727, #2287, #915).</summary>
    public static void AddControls(FieldWiring w)
    {
        var context = w.Context;
        var settings = w.Settings;
        context.AddControls(w.SonarControls);
        // The sonar's quick toggle (#1727), testing: it writes field.sonar to the file, as F2's Sonar row does.
        context.AddControls(new SonarToggle(
            w.Field, context.Output(SoundFeature.SonarToggle).Now, () => settings.Current,
            new SettingsEditor(context.SettingsStore, settings).SetAll, w.SonarKeys, w.FieldKeys));
        context.AddControls(w.ScanPulse);
        context.AddControls(w.BlockedBump);
        context.AddControls(w.StuckSpots);
    }
}
