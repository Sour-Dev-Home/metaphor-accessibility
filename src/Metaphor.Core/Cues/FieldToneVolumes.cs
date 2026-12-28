namespace Metaphor.Core.Cues;

/// <summary>The volume of a field sound, in one place so the settings menu's "Hear the sounds" preview plays at the
/// volume the field does (#2067) and the two can't drift apart. The enemy drone's are in <see cref="EnemyDrone"/>.
/// </summary>
public static class FieldToneVolumes
{
    /// <summary>The landmark chime: quiet, the same near or far.</summary>
    public const int LandmarkChime = 25;
}
