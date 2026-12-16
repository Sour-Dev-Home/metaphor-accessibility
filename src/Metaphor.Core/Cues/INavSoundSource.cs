namespace Metaphor.Core.Cues;

/// <summary>What the field plays for a navigation sound under the settings now (#2067), asked by the settings menu's
/// "Hear the sounds" rows so a row plays the sound the field plays. The field provides it
/// (<see cref="Features.FeatureContext.Provide{T}"/>); it reads the settings on each call, so a change made while the
/// menu is open is heard at once.</summary>
public interface INavSoundSource
{
    /// <summary>The sample and the file it came from for the sound whose set 1 file is <paramref name="setOneFile"/>
    /// (<c>sonar-people.wav</c>), or nulls for the sound's plain tone: with the sound files off, or no file in the
    /// folder.</summary>
    (CueSample? Sample, string? File) Resolve(string setOneFile);
}
