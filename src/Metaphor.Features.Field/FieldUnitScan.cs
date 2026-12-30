namespace Metaphor.Features.Field;

/// <summary>Reads one of the unit manager's lists: the units of <paramref name="kind"/> whose list begins at
/// <paramref name="begin"/> in the manager at <paramref name="manager"/>, at most <paramref name="within"/> units across
/// the ground from <paramref name="player"/>, added to <paramref name="into"/>.</summary>
public delegate void UnitListRead(
    long manager, FieldKind kind, int begin, (float X, float Y, float Z) player, double within, List<FieldUnit> into);

/// <summary>Which of the unit manager's lists a field read walks (#181), and the one manager read a scan's lists and
/// its opt-in lists share (#1179). On game build 548ddc95… (Steam build 18330018) each list's begin sits at its offset
/// in the manager and its end 8 bytes on (docs/raw-sources/field-actors-2026-11-16.md); the pickups' <c>fldGmcGather</c>
/// list (#949) was read in memory on 2026-11-29 (docs/findings/field-gather-points-and-taken-state-static.md). The
/// pickups and the objects are read apart, so that only <see cref="OptInListsGate"/> reads them, and only while their
/// setting is on (#1127).</summary>
/// <param name="readManager">The unit manager, or null when it can't be read.</param>
/// <param name="readList">Reads one of the manager's lists.</param>
/// <param name="objectLinks">The ids (<c>object-N</c>) of the objects a pickup in the manager's pickups' list links to,
/// read only when the objects are (#1713).</param>
public sealed class FieldUnitScan(Func<long?> readManager, UnitListRead readList, Func<long, IReadOnlySet<string>> objectLinks)
{
    /// <summary>The enemies' list.</summary>
    public const int EnemyList = 0x18;

    /// <summary>The chests' list.</summary>
    public const int ChestList = 0x118;

    /// <summary>The pickups' list, which <see cref="Read"/> never walks.</summary>
    public const int PickupList = 0x1d8;

    /// <summary>The objects' list (<c>fldGmcObject</c>, #949), which <see cref="Read"/> never walks. Its offset follows
    /// from <c>FldObjGetUidByLayoutName</c> (<c>0x8E4D50</c>) in docs/raw-sources/field-actors-2026-11-16.md, static only;
    /// reading it in memory is [NEEDS VERIFICATION] by ear behind <see cref="ExamineFeature.ExamineObjects"/>. Only an
    /// object a pickup links to is kept (#1713): no <c>fldGmcObject</c> function hands the game's action prompt, and a
    /// linked pickup is how the game acts on one (docs/findings/field-objects-take-no-action-prompt-static.md).
    /// </summary>
    public const int ObjectList = 0x198;

    private static readonly (FieldKind Kind, int Begin)[] Lists =
    [
        (FieldKind.Enemy, EnemyList), (FieldKind.Person, 0x98), (FieldKind.Chest, ChestList), (FieldKind.Door, 0x158),
    ];

    // The last view Read returned and the manager it was read with, kept for one ReadOptIn of that view. A reference,
    // so it is written and taken whole.
    private Scanned? last;

    /// <summary>The field around the player: the manager read once, the pose at it, then the enemy, person, chest and
    /// door lists around that pose, made into a view by <paramref name="view"/>; null when the manager or the pose
    /// can't be read. Units farther than <see cref="Nearby.MaxRadius"/> are left out, unless <paramref name="wholeArea"/>
    /// asks for them all (#2526).</summary>
    public FieldView? Read(
        Func<long, FieldPose?> poseAt, Func<FieldPose, List<FieldUnit>, FieldView> view, bool wholeArea = false)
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
            readList(manager, kind, begin, (pose.X, pose.Y, pose.Z), Within(wholeArea), units);
        }
        var read = view(pose, units) with { WholeArea = wholeArea };
        last = new Scanned(read, manager);
        return read;
    }

    /// <summary>The units of <paramref name="lists"/> around <paramref name="around"/>, pickups first, as far as that view
    /// reaches (<see cref="FieldView.WholeArea"/>). For the view
    /// <see cref="Read"/> last returned, the first call reuses the manager it was read with; any other view, or a
    /// second call, reads the manager again.</summary>
    public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists)
    {
        ArgumentNullException.ThrowIfNull(around);
        if (lists == OptInLists.None)
        {
            return [];
        }
        var scanned = Interlocked.Exchange(ref last, null);
        if ((scanned is not null && ReferenceEquals(scanned.View, around) ? scanned.Manager : readManager()) is not
            { } manager)
        {
            return [];
        }
        var units = new List<FieldUnit>();
        if (lists.HasFlag(OptInLists.Pickups))
        {
            readList(manager, FieldKind.Pickup, PickupList, (around.X, around.Y, around.Z), Within(around.WholeArea), units);
        }
        if (lists.HasFlag(OptInLists.Objects))
        {
            // Only the objects a pickup links to (#1713): an fldGmcObject never takes the game's action prompt itself,
            // so the rest are scenery (ObjectList's note).
            var objects = new List<FieldUnit>();
            readList(manager, FieldKind.Examinable, ObjectList, (around.X, around.Y, around.Z), Within(around.WholeArea), objects);
            var linked = objectLinks(manager);
            units.AddRange(objects.Where(unit => unit.Id is { } id && linked.Contains(id)));
        }
        return units;
    }

    private static double Within(bool wholeArea) => wholeArea ? double.PositiveInfinity : Nearby.MaxRadius;

    private sealed record Scanned(FieldView View, long Manager);
}
