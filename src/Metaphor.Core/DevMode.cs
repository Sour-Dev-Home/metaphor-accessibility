namespace Metaphor.Core;

/// <summary>Dev mode (ADR 0034): the hidden flag that turns on every debug feature in the one build players and testers
/// share. On only when <see cref="FileName"/> is in the mod's folder as the game starts, which a session deploy writes
/// and a release never has. Read once, by the entry point, and handed on; only <see cref="Read"/> makes one that is on,
/// so no code can switch it on with a constant.</summary>
public sealed class DevMode
{
    /// <summary>The flag's file in the mod's folder; only its presence counts. Not in the players' docs.</summary>
    public const string FileName = "dev-mode.txt";

    private static readonly DevMode On = new(isOn: true);

    private DevMode(bool isOn) => IsOn = isOn;

    /// <summary>Dev mode off: a player's run, and the default wherever none was handed on.</summary>
    public static DevMode Off { get; } = new(isOn: false);

    /// <summary>Whether debug features run.</summary>
    public bool IsOn { get; }

    /// <summary>Dev mode as the mod's folder sets it. <paramref name="exists"/> says whether a file of a bare name is in
    /// that folder; it is asked only for <see cref="FileName"/>.</summary>
    public static DevMode Read(Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(exists);
        return exists(FileName) ? On : Off;
    }
}
