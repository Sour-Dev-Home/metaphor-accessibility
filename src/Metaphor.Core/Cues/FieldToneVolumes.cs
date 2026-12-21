namespace Metaphor.Core.Cues;

/// <summary>The volumes of two field sounds, in one place so the settings menu's "Hear the sounds" previews play at
/// the volume the field does (#2067) and the two can't drift apart.</summary>
public static class FieldToneVolumes
{
    /// <summary>The landmark chime: quiet, the same near or far.</summary>
    public const int LandmarkChime = 25;

    /// <summary>The enemy pulse of an enemy that can't see the player, at its nearest: the one the field plays most
    /// (it is 88 for an enemy that sees the player, down to 12 at the range); 2 dB down on 49 (#2458).</summary>
    public const int EnemyPulseNearest = 44;
}
