namespace Metaphor.Features.Field;

/// <summary>Balance between the field's path-finding beeps and its continuous ambient layers (#823, #928): while the
/// guidance beep guides or a route ping sounds, the continuous sonar voices duck to <see cref="DuckedPercent"/> of
/// their volume so the path-finding beep stands out clearly without cutting out the room around the player; the wall
/// tones duck only under a route ping (#1484). Thread-safe: the pad's and the keyboard's reads both ask it.</summary>
public sealed class NavFloor
{
    /// <summary>How long a route ping ducks the ambient layers.</summary>
    public const long PingHoldMilliseconds = 800;

    /// <summary>The share of their volume the wall tones and continuous sonar voices keep while a path-finding beep has
    /// the floor.</summary>
    public const int DuckedPercent = 50;

    private readonly Lock gate = new();
    private readonly Func<long> milliseconds;
    private readonly Func<bool> guiding;
    private long heldUntil;
    private bool held;

    /// <summary>A floor that keeps time by <paramref name="milliseconds"/> and asks <paramref name="guiding"/> whether
    /// the guidance beep is on.</summary>
    public NavFloor(Func<long> milliseconds, Func<bool> guiding)
    {
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(guiding);
        this.milliseconds = milliseconds;
        this.guiding = guiding;
    }

    /// <summary>A route ping takes the floor from now.</summary>
    public void Hold()
    {
        lock (gate)
        {
            heldUntil = milliseconds() + PingHoldMilliseconds;
            held = true;
        }
    }

    /// <summary>Whether no path-finding beep currently holds the floor.</summary>
    public bool SonarMayPing() => !guiding() && !Held();

    /// <summary>The share of their volume, in percent, the continuous sonar voices play at now (#928).</summary>
    public int SonarPercent() => guiding() || Held() ? DuckedPercent : 100;

    /// <summary>The share of their volume, in percent, the wall tones play at now: ducked only while a route ping holds
    /// the floor. The guidance beep doesn't duck them (#1484): the mixer squares a volume into its gain, so the duck
    /// took a wall 12 dB down for as long as guidance ran, and by ear the walls all but vanished under the beep.</summary>
    public int WallPercent() => Held() ? DuckedPercent : 100;

    private bool Held()
    {
        lock (gate)
        {
            return held && milliseconds() < heldUntil;
        }
    }
}
