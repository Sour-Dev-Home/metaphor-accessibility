using Metaphor.Core.Battle;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>What an equip did (#157): "Equipped Spear", "Equipped Spear, swapped with Tamsin" when the item came from
/// a member who now wears the focused character's old one, or "Equipped Spear, taken from Tamsin" when they now wear
/// something else. It compares every present unit's equipped item IDs taken on the slot list with the same IDs once the
/// slot list's cursor settles again after the item list or the swap. Its caller locks.</summary>
/// <remarks>On build 548ddc95… (Steam 18330018) unit <c>n</c> is character ID <c>n</c>, its equipped item IDs are at
/// <c>+0x1628</c> (<see cref="PartyMember.EquipmentOffset"/>, docs/findings/menu-values-party-unit-static.md §5), and
/// an ID's category is <c>ID &gt;&gt; 12</c>, the slot row less one (weapons 0 on row 1, accessories 3 on row 4,
/// docs/findings/equipment-tables-names-and-stats.md). That the game has written the new IDs by the time the slot
/// list's cursor settles again is <c>[NEEDS VERIFICATION]</c> by ear; if not, no result is said.</remarks>
public sealed class EquipResult(IBattleParty party, Func<int, string?> itemName, Func<int, string?> memberName)
{
    // Units run 1 to 19 (docs/findings/battle-party-units-static.md).
    private const int FirstUnit = 1;
    private const int LastUnit = 19;

    private Dictionary<int, IReadOnlyList<int>>? before;
    private bool awayFromSlots;

    /// <summary>Takes an Equipment screen's focus: the result for <paramref name="unit"/>'s
    /// <paramref name="slotRow"/> when the slot list is entered again from the item list or the swap, else null after
    /// taking the equipment on a slot list focus or forgetting it on the character list. The unit is asked only then.
    /// </summary>
    public string? Seen(ScreenEvent change, Func<int?> unit, int slotRow)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(unit);
        var back = change.Screen == EquipmentFocus.Slots && change.Change == ScreenChange.Entered && awayFromSlots;
        awayFromSlots = change.Screen == EquipmentFocus.Items || change.Screen == EquipmentFocus.Swap;
        if (change.Screen == EquipmentFocus.Characters)
        {
            Forget();
        }
        else if (back && unit() is { } focused)
        {
            return Says(focused, slotRow);
        }
        else if (change.Screen == EquipmentFocus.Slots)
        {
            Take();
        }
        return null;
    }

    /// <summary>Takes every present unit's equipped item IDs, to compare with on <see cref="Says"/>.</summary>
    public void Take() => before = Read();

    /// <summary>Drops what <see cref="Take"/> took, so a later <see cref="Says"/> says nothing.</summary>
    public void Forget() => before = null;

    /// <summary>The result for unit <paramref name="unit"/>'s slot row <paramref name="slotRow"/> (1 to 4) since the
    /// last <see cref="Take"/>, or null for no change, an unknown name or nothing taken. Takes the IDs again.</summary>
    public string? Says(int unit, int slotRow)
    {
        var was = before;
        var now = Read();
        before = now;
        var category = slotRow - 1;
        if (was is null || !was.TryGetValue(unit, out var old) || !now.TryGetValue(unit, out var current)
            || In(old, category) is not { } oldId || In(current, category) is not { } newId || oldId == newId
            || IsEmpty(newId) || itemName(newId) is not { Length: > 0 } name)
        {
            return null;
        }
        foreach (var (other, ids) in was)
        {
            if (other == unit || In(ids, category) != newId || !now.TryGetValue(other, out var after)
                || In(after, category) is not { } given || given == newId || memberName(other) is not { Length: > 0 } member)
            {
                continue;
            }
            return given == oldId && !IsEmpty(oldId) ? $"Equipped {name}, swapped with {member}" : $"Equipped {name}, taken from {member}";
        }
        return $"Equipped {name}";
    }

    // Record 0 of each table is empty, so an ID whose low 12 bits are 0 is an emptied slot, as EquipmentWearers takes
    // it (docs/findings/equipment-tables-names-and-stats.md: record 0 matches no name); that the game writes that ID
    // to an emptied slot, rather than another value, is [NEEDS VERIFICATION] by ear.
    private static bool IsEmpty(int id) => (id & 0xfff) == 0;

    // The ID of the given category among a unit's equipped IDs, or null when none is.
    private static int? In(IReadOnlyList<int> ids, int category)
    {
        foreach (var id in ids)
        {
            if (id >> 12 == category)
            {
                return id;
            }
        }
        return null;
    }

    private Dictionary<int, IReadOnlyList<int>> Read()
    {
        Dictionary<int, IReadOnlyList<int>> ids = [];
        for (var unit = FirstUnit; unit <= LastUnit; unit++)
        {
            if (party.Member(unit) is { Flags: { } flags, Equipment: { } equipment }
                && (flags & EquipmentWearers.PresentBit) != 0)
            {
                ids[unit] = equipment;
            }
        }
        return ids;
    }
}
