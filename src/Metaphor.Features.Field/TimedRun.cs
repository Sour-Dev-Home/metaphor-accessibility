namespace Metaphor.Features.Field;

/// <summary>Whether the timed run on map 146 (#2042) is on now, by the game's own flags. Its field script sets
/// <see cref="TriesFlag"/> and <see cref="UnfinishedFlag"/> together just before the player starts to run, clears the
/// first once a fall's game over ends and the second half a second after they reach the end, so both are set from just
/// before the run to just after it. Game build
/// 548ddc95… (Steam build 18330018): docs/findings/timed-run-map-146-static.md, whose run logged on 2026-12-17 saw them
/// start a try and end it at the finish. That they end after a fall is <c>[NEEDS VERIFICATION]</c>.</summary>
public sealed class TimedRun
{
    /// <summary>The run's map, field <c>f_0151_008</c>.</summary>
    public const int Map = 146;

    /// <summary>Flag 15381: set at each try's start, cleared after a fall.</summary>
    public const int TriesFlag = 0x3C15;

    /// <summary>Flag 14599: set at each try's start, cleared at the end of the run.</summary>
    public const int UnfinishedFlag = 0x3907;

    private readonly Func<int?> mapId;
    private readonly Func<int, bool?> storyFlag;

    /// <summary>The run by the map <paramref name="mapId"/> reads and the flags <paramref name="storyFlag"/> reads.
    /// </summary>
    public TimedRun(Func<int?> mapId, Func<int, bool?> storyFlag)
    {
        ArgumentNullException.ThrowIfNull(mapId);
        ArgumentNullException.ThrowIfNull(storyFlag);
        this.mapId = mapId;
        this.storyFlag = storyFlag;
    }

    /// <summary>True while the run is on, false while it isn't, null when the map or a flag can't be read. No flag is
    /// read off the run's map.</summary>
    public bool? Running()
    {
        if (mapId() is not { } map)
        {
            return null;
        }
        if (map != Map)
        {
            return false;
        }
        var tries = storyFlag(TriesFlag);
        return tries is false ? false : storyFlag(UnfinishedFlag) switch
        {
            false => false,
            true => tries,
            null => null,
        };
    }
}

/// <summary>The field reads with free roam also ended while <paramref name="running"/> reads true (#2042), so the
/// beacon, sonar, walls, route pings and every other sound behind <see cref="FreeRoamGate"/> keep quiet through the
/// timed run. As <see cref="SettingsMenuQuietGate"/>, it holds no state: they come back the moment the run ends, by the
/// finish, a fall or leaving the map.</summary>
public sealed class TimedRunQuietGate(IFieldReads inner, Func<bool> running) : IFieldReads
{
    public bool InFreeRoam() => inner.InFreeRoam() && !running();

    public bool InputLocked() => inner.InputLocked();

    public FieldView? Read() => inner.Read();

    public FieldView? ReadArea() => inner.ReadArea();

    public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) => inner.ReadOptIn(around, lists);

    public int? MapId() => inner.MapId();

    public FieldPose? ReadPose() => inner.ReadPose();

    public string? PlayerLocks() => inner.PlayerLocks();
}
