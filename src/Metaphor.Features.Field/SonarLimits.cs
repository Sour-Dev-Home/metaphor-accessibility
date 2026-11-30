using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The sonar's pacing and loudness (#1110), every value a player setting so it can be turned back up. The
/// maintainer heard the old defaults (2 things per kind, a 2 s loop, volume up to 85) as too fast and too loud.
/// </summary>
/// <param name="PerKind">The most things of one kind sounded at once.</param>
/// <param name="Voices">The most things sounded at once, up to <see cref="Sonar.MaxVoices"/>.</param>
/// <param name="LoopMilliseconds">How often each sound comes round.</param>
/// <param name="SpacingMilliseconds">The least time between the starts of two sounds in one loop.</param>
/// <param name="SoundMilliseconds">How long each sound lasts, fading in and out.</param>
/// <param name="Loudest">The volume at <see cref="Beacon.ArrivalDistance"/> or nearer.</param>
/// <param name="Quietest">The volume at the nearby list's radius.</param>
public readonly record struct SonarLimits(
    int PerKind, int Voices, int LoopMilliseconds, int SpacingMilliseconds, int SoundMilliseconds, int Loudest,
    int Quietest)
{
    /// <summary>The settings file's <c>limits.field.sonarPerKind</c>.</summary>
    public static SliderLimit PerKindSlider { get; } = new("field", "sonarPerKind", 1, 1, 2, 1)
    {
        Spoken = "Sonar sounds per kind",
        Description = "The most things of one kind (people, objects, exits) the sonar (`sonar`) sounds at once.",
        Order = 91,
    };

    /// <summary>The settings file's <c>limits.field.sonarVoices</c>.</summary>
    public static SliderLimit VoicesSlider { get; } = new("field", "sonarVoices", 3, 1, 3, 1)
    {
        Spoken = "Sonar sounds at once",
        Description = "The most things the sonar (`sonar`) sounds at once, nearest first.",
        Order = 92,
    };

    /// <summary>The settings file's <c>limits.field.sonarLoop</c>, in seconds.</summary>
    public static SliderLimit LoopSeconds { get; } = new("field", "sonarLoop", 3, 3, 8, 1)
    {
        Spoken = "Sonar loop seconds",
        Description = "How many seconds pass before each sonar (`sonar`) sound comes round again. At least 3, so " +
            "three sounds of up to a second each always fit one spacing apart.",
        Order = 93,
    };

    /// <summary>The settings file's <c>limits.field.sonarSpacing</c>, in milliseconds.</summary>
    public static SliderLimit Spacing { get; } = new("field", "sonarSpacing", 1000, 300, 1000, 100)
    {
        Spoken = "Sonar spacing",
        Description = "The least time between the starts of two sonar (`sonar`) sounds in one loop, in milliseconds.",
        Order = 94,
    };

    /// <summary>The settings file's <c>limits.field.sonarLength</c>, in milliseconds.</summary>
    public static SliderLimit Length { get; } = new("field", "sonarLength", 500, 200, 1000, 100)
    {
        Spoken = "Sonar sound length",
        Description = "How long each sonar (`sonar`) sound lasts, fading in and out, in milliseconds.",
        Order = 96,
    };

    /// <summary>The settings file's <c>limits.field.sonarLoudest</c>.</summary>
    public static SliderLimit LoudestSlider { get; } = new("field", "sonarLoudest", 70, 20, 100, 5)
    {
        Spoken = "Sonar loudest volume",
        Description = "How loud the sonar (`sonar`) is for a thing close by, within the sound cue volume.",
        Order = 97,
    };

    /// <summary>The settings file's <c>limits.field.sonarQuietest</c>.</summary>
    public static SliderLimit QuietestSlider { get; } = new("field", "sonarQuietest", 28, 0, 60, 2)
    {
        Spoken = "Sonar quietest volume",
        Description = "How loud the sonar (`sonar`) is for a thing at the edge of the nearby list's range.",
        Order = 98,
    };

    /// <summary>The sliders, for the field's settings list.</summary>
    public static IReadOnlyList<SliderLimit> Sliders { get; } =
        [PerKindSlider, VoicesSlider, LoopSeconds, Spacing, Length, LoudestSlider, QuietestSlider];

    /// <summary>The defaults, as set before any settings file.</summary>
    public static SonarLimits Default => From(ModSettings.Defaults);

    /// <summary>The limits <paramref name="settings"/> give.</summary>
    public static SonarLimits From(ModSettings settings) => new(
        PerKindSlider.From(settings), VoicesSlider.From(settings), LoopSeconds.From(settings) * 1000,
        Spacing.From(settings), Length.From(settings), LoudestSlider.From(settings), QuietestSlider.From(settings));
}
