using Metaphor.Core.Cues;
using Metaphor.Features.Field;

namespace Metaphor.FieldWalk;

/// <summary>The keys a walk's players press (VK_* in WinUser.h), and the movement keys for a way to go.</summary>
public static class WalkKeys
{
    /// <summary>Ahead on screen.</summary>
    public const int W = 0x57;

    /// <summary>Left on screen.</summary>
    public const int A = 0x41;

    /// <summary>Back on screen.</summary>
    public const int S = 0x53;

    /// <summary>Right on screen.</summary>
    public const int D = 0x44;

    /// <summary>The game's confirm on the keyboard.</summary>
    public const int Confirm = 0x0D;

    // A component this far from zero (sin 22.5°) presses its key, so the keys pick the nearest of eight ways.
    private const double Press = 0.38;

    /// <summary>The movement keys toward <paramref name="bearing"/>, in radians from ahead on screen, positive to the
    /// left (as <see cref="CameraFrame.Bearing"/>): the nearest of the eight ways the keys walk.</summary>
    public static int[] For(double bearing)
    {
        var ahead = Math.Cos(bearing);
        var left = Math.Sin(bearing);
        var keys = new List<int>(2);
        if (ahead > Press)
        {
            keys.Add(W);
        }
        else if (ahead < -Press)
        {
            keys.Add(S);
        }
        if (left > Press)
        {
            keys.Add(A);
        }
        else if (left < -Press)
        {
            keys.Add(D);
        }
        return [.. keys];
    }

    /// <summary>The way a guidance tone points, as a player hears it: left or right from its pan, ahead or behind from
    /// its pitch (<see cref="Beacon.AheadHertz"/> ahead, <see cref="Beacon.BehindHertz"/> behind, #183). Radians from
    /// ahead on screen, positive to the left.</summary>
    public static double Heard(HeldTone tone)
    {
        var ahead = Math.Clamp(
            (2 * (tone.Hertz - Beacon.BehindHertz) / (Beacon.AheadHertz - Beacon.BehindHertz)) - 1, -1, 1);
        // Pan is −1 left to +1 right; a bearing is positive to the left.
        return Math.Atan2(-tone.Pan, ahead);
    }
}
