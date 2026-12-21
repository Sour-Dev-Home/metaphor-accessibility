using Metaphor.Core.Features;

namespace Metaphor.Features.Field;

/// <summary>The enemy sight-zone pulse <see cref="EnemyCuesWiring.Register"/> made, which the sonar asks whether an enemy
/// is pulsing (#1762, #1769), and the enemy-close warning auto-walk pauses for (#2144).</summary>
internal sealed record EnemyCues(SightZoneWarning Pulse, EnemyCloseWarning Close);

/// <summary>Adds the field enemy cues' controls for <see cref="FieldModule"/> (#1858, split from it): enemy awareness,
/// the strike-in-reach cue, the Squad Battle cue and the sight-zone warning, in the order the module had them, then the
/// enemy-close warning (#2144).</summary>
internal static class EnemyCuesWiring
{
    internal static EnemyCues Register(
        FeatureContext context, IFieldReads field, NavSamples samples, MapEdges edges, Func<bool> walking,
        Action<string>? note)
    {
        var settings = context.Settings;
        var log = context.Log;
        // The enemy awareness cues (#649), testing: their sounds through their own keys, the far ear shaded while the
        // head shadow is on (#1035), the give-up cue from sound set 1's designed file (#1085), the line through the
        // setting's gate; each enemy's AI state changes go to the message log (dev mode only).
        context.AddControls(new EnemyAwareness(
            field, context.Output(FieldFeature.EnemyAwareness).Cues, context.Output(FieldFeature.EnemyAwareness).Now,
            context.Clock, () => settings.Current.IsOn(FieldFeature.EnemyAwareness),
            log is null ? null : log.FieldRead, () => settings.Current.IsOn(SoundFeature.HeadShadow), samples));
        // The strike-in-reach cue (#186), testing: its sound through its own key, sound set 1's designed file.
        context.AddControls(new StrikeReach(
            field, context.Output(FieldFeature.StrikeReach).Cues, context.Clock,
            () => settings.Current.IsOn(FieldFeature.StrikeReach), () => settings.Current.IsOn(SoundFeature.HeadShadow),
            samples));
        // The Squad Battle cue (#1583), testing: as the strike cue, at the reach in limits.
        context.AddControls(new SquadBattleCue(
            field, context.Output(FieldFeature.SquadBattleCue).Cues, context.Clock,
            () => settings.Current.IsOn(FieldFeature.SquadBattleCue),
            () => SquadBattleCue.ReachSlider.From(settings.Current), () => settings.Current.IsOn(SoundFeature.HeadShadow),
            samples));
        // The sight-zone warning (#693), testing: a held sound near an unaware enemy's sight, quiet once one notices,
        // behind a wall (the wall tones' navmesh) or on another floor.
        var enemyPulse = new SightZoneWarning(
            field, context.Output(SoundFeature.SightZones).Cues, context.Clock,
            () => settings.Current.IsOn(SoundFeature.SightZones), () => settings.Current.IsOn(SoundFeature.HeadShadow),
            samples, () => SightZoneSounds.From(settings.Current), () => settings.Current.IsOn(SoundFeature.Hrtf),
            map => edges.For(map) is { IsCompletedSuccessfully: true } loaded ? loaded.Result : null,
            () => SightZoneWarning.Height.From(settings.Current));
        context.AddControls(enemyPulse);
        // The enemy-close warning (#2144), testing: a line with the side, which pauses auto-walk while it lasts; only
        // inside a stealth section of the shipped data, bounded by story flags.
        var stealth = new Lazy<StealthSections>(
            () => StealthSections.Shipped(problem => log?.FieldRead("stealth sections: " + problem)));
        var close = new EnemyCloseWarning(
            field, context.Output(FieldFeature.EnemyClose).Now, context.Clock,
            () => settings.Current.IsOn(FieldFeature.EnemyClose), walking,
            map => stealth.Value.Live(map, context.StoryFlag),
            () => EnemyCloseWarning.RangeSlider.From(settings.Current),
            map => edges.For(map) is { IsCompletedSuccessfully: true } loaded ? loaded.Result : null, note)
        {
            ClockHours = () => settings.Current.IsOn(FieldFeature.ClockHours),
        };
        context.AddControls(close);
        return new EnemyCues(enemyPulse, close);
    }
}
