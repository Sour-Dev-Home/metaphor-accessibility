namespace Metaphor.Features.Field;

/// <summary>Reads one of the unit manager's lists: the units of <paramref name="kind"/> whose list begins at
/// <paramref name="begin"/> in the manager at <paramref name="manager"/>, near <paramref name="player"/>, added to
/// <paramref name="into"/>.</summary>
public delegate void UnitListRead(
    long manager, FieldKind kind, int begin, (float X, float Y, float Z) player, List<FieldUnit> into);

/// <summary>Which of the unit manager's lists a field read walks (#181), and the one manager read a scan's lists and
/// its pickups share (#1179). On game build 548ddc95… (Steam build 18330018) each list's begin sits at its offset in
/// the manager and its end 8 bytes on (docs/raw-sources/field-actors-2026-11-16.md); the pickups' <c>fldGmcGather</c>
/// list (#949) was read in memory on 2026-11-29 (docs/findings/field-gather-points-and-taken-state-static.md). The
/// pickups are read apart, so that only <see cref="PickupsGate"/> reads them, and only while
/// <see cref="FieldFeature.Pickups"/> is on (#1127).</summary>
public sealed class FieldUnitScan(Func<long?> readManager, UnitListRead readList)
{
    /// <summary>The enemies' list.</summary>
    public const int EnemyList = 0x18;

    /// <summary>The chests' list.</summary>
    public const int ChestList = 0x118;

    /// <summary>The pickups' list, which <see cref="Read"/> never walks.</summary>
    public const int PickupList = 0x1d8;

    private static readonly (FieldKind Kind, int Begin)[] Lists =
    [
        (FieldKind.Enemy, EnemyList), (FieldKind.Person, 0x98), (FieldKind.Chest, ChestList), (FieldKind.Door, 0x158),
    ];

    // The last view Read returned and the manager it was read with, kept for one ReadPickups of that view. A reference,
    // so it is written and taken whole.
    private Scanned? last;

    /// <summary>The field around the player: the manager read once, the pose at it, then the enemy, person, chest and
    /// door lists around that pose, made into a view by <paramref name="view"/>; null when the manager or the pose
    /// can't be read.</summary>
    public FieldView? Read(Func<long, FieldPose?> poseAt, Func<FieldPose, List<FieldUnit>, FieldView> view)
    {
        ArgumentNullException.ThrowIfNull(poseAt);
        ArgumentNullException.ThrowIfNull(view);
        if (readManager() is not { } manager || poseAt(manager) is not { } pose)
        {
            return null;
        }
        var units = new List<FieldUnit>();
        foreach (var (kind, begin) in Lists)
        {
            readList(manager, kind, begin, (pose.X, pose.Y, pose.Z), units);
        }
        var read = view(pose, units);
        last = new Scanned(read, manager);
        return read;
    }

    /// <summary>The pickups around <paramref name="around"/>. For the view <see cref="Read"/> last returned, the first
    /// call reuses the manager it was read with; any other view, or a second call, reads the manager again.</summary>
    public IReadOnlyList<FieldUnit> ReadPickups(FieldView around)
    {
        ArgumentNullException.ThrowIfNull(around);
        var scanned = Interlocked.Exchange(ref last, null);
        if ((scanned is not null && ReferenceEquals(scanned.View, around) ? scanned.Manager : readManager()) is not
            { } manager)
        {
            return [];
        }
        var units = new List<FieldUnit>();
        readList(manager, FieldKind.Pickup, PickupList, (around.X, around.Y, around.Z), units);
        return units;
    }

    private sealed record Scanned(FieldView View, long Manager);
}
