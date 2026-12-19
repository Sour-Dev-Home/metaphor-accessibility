using Metaphor.Core;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The field project's wiring and settings (#784, ADR 0022): the nearby list, "where am I" and the guidance
/// beep (#181, #183), reach callouts (#644), the current mission (#658), the names table (#687), the beacon's routes
/// (#690), continuous sonar and A/B sound sets (#928), blocked-bump thud (#929) and stereo placement refinements
/// (#1035). It reads the <see cref="IFieldReads"/> and <see cref="MissionRows"/> the hook layer provides, and its
/// controls take each input read last. <see cref="Register"/> runs the stages in order, each in its area's file
/// (#2185): <see cref="FieldWiring"/>, <see cref="SoundWiring"/>, <see cref="GuidanceWiring"/>, <see cref="WalkWiring"/>
/// and <see cref="ExploreWiring"/>; a new feature's wiring goes in one of them, not here.</summary>
public sealed class FieldModule : IFeatureModule
{
    // Every field feature, the ones split into ExamineFeature (#1858), SoundFeature and WalkFeature (#2185) too.
    internal static IEnumerable<Enum> AllFeatures =>
        Enum.GetValues<FieldFeature>().Select(feature => (Enum)feature)
            .Concat(Enum.GetValues<ExamineFeature>().Select(feature => (Enum)feature))
            .Concat(Enum.GetValues<SoundFeature>().Select(feature => (Enum)feature))
            .Concat(Enum.GetValues<WalkFeature>().Select(feature => (Enum)feature));

    // Core's sampled-sounds switch (#636) is listed here, beside the sound set it refines; the battle reads it too. So
    // is Core's rumble switch (#2288), beside the field's rumble cues.
    public IEnumerable<Enum> Settings =>
        AllFeatures
            .Concat(Enum.GetValues<SampledSoundSetting>().Select(setting => (Enum)setting))
            .Concat(Enum.GetValues<RumbleSetting>().Select(setting => (Enum)setting));

    // The field's sliders, and the volumes of the two kinds of sound only the field plays.
    public IEnumerable<SliderLimit> Limits =>
    [
        TiltLimits.Down, TiltLimits.Up, TiltLimits.Margin, WallLimits.Range, WallLimits.Loudness,
        RoutePingLimits.Loudness, CueVolumes.Sonar, Sonar.ModeLimit, NavSamples.SoundSet, CueVolumes.Guidance,
        CuePlacement.MuffleDegrees, TurnPings.Degrees, Nearby.RadiusSteps, SquadBattleCue.ReachSlider,
        EnemyCloseWarning.RangeSlider, SightZoneWarning.Height,
        .. SonarLimits.Sliders, .. ScanPulseLimits.Sliders, RumbleSettings.Strength,
    ];

    // The walls' sound, tone or noise (#1085); the sight-zone warning's sound (#693); the side paths' (#2170).
    public IEnumerable<SettingChoice> Choices => [WallNoise.Choice, SightZoneSounds.Choice, SidePaths.Choice];

    public void Register(FeatureContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var w = FieldWiring.Begin(context);
        SoundWiring.BuildPlacement(w);
        GuidanceWiring.BuildObjective(w);
        SoundWiring.BuildSonar(w);
        GuidanceWiring.BuildControls(w);
        GuidanceWiring.AddLines(w);
        // The map cursor before the field's controls, so while it is out its keys and chords are its own.
        WalkWiring.AddMapCursor(w);
        SoundWiring.AddControls(w);
        context.AddControls(w.Controls!);
        AddStoryJump(context, w.GameField);
        MapJumpControl.AddTo(context, w.GameField);
        BumpClearControl.AddTo(context, w);
        // A scene starting ends the beacon's guiding, said once free roam is back (#1581).
        context.Events.ObserveFiles(w.Controls!);
        SaveLeftWatch.AddTo(context, w.Controls!);
        ExploreWiring.AddDevTools(w);
        ExploreWiring.AddKeys(w);
        WalkWiring.AddAutoWalk(w);
        ExploreWiring.AddShoulderHold(w);
        context.Provide(w.Place);
        context.Provide(w.FieldTables);
    }

    /// <summary>At each F8 mark (#928's decision: "the active set logged at each F8 mark"), notes the sound set in use
    /// and the sonar's voices under the marker in <paramref name="report"/>, and in <paramref name="log"/> when given.
    /// Nothing without a report log.</summary>
    public static void NoteMarks(ReportLog? report, NavSamples samples, Sonar sonar, Action<string>? log)
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(sonar);
        if (report is null)
        {
            return;
        }
        report.Marked += number =>
        {
            var line = $"mark sonar soundSet={samples.ActiveSetName} active={sonar.ActiveSet()} number={number}";
            report.Note(line);
            log?.Invoke(line);
        };
    }

    /// <summary>The story jump (#1919), in dev mode only (ADR 0034): its writes are provided for the field frame hook
    /// and its keys added; nothing at all without dev mode, so its keys reach the game.</summary>
    public static void AddStoryJump(FeatureContext context, IFieldReads field)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(field);
        if (!context.DevMode.IsOn)
        {
            return;
        }
        var log = context.Log;
        var rows = PredictedSetters.Load(Path.Combine(context.ModFolder, "data", "objectives"),
            problem => log?.FieldRead("story jump: " + problem)).Rows;
        var writes = new StoryFlagWrites(context.DevMode);
        context.Provide(writes);
        context.AddControls(new StoryJumpControl(rows, context.StoryFlag, writes,
            context.Output(FieldFeature.ObjectiveGuidance).Now,
            () => context.Settings.Current.IsOn(FieldFeature.ObjectiveGuidance), new FreeRoamGate(field),
            log is null ? null : log.FieldRead));
    }
}

/// <summary>Reads the main mission table's rows (#658): what the hook layer provides the field module, from the table
/// the loader locates.</summary>
public sealed class MissionRows(Func<IReadOnlyList<MainMissionRow>?> read)
{
    /// <summary>The rows, or null when the table couldn't be read.</summary>
    public IReadOnlyList<MainMissionRow>? Read() => read();
}
