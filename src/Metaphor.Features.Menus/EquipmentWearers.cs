using Metaphor.Core.Battle;

namespace Metaphor.Features.Menus;

/// <summary>Who wears an item now (#157): the party members whose equipped item IDs hold it, by the name each goes by.
/// The Equipment item list draws the wearer's face only, so the item line says "worn by Strohl".</summary>
/// <remarks>On build 548ddc95… (Steam 18330018) unit <c>n</c> is character ID <c>n</c>, 1 to 19, and its four equipped
/// item IDs are at <c>+0x1628</c> (<see cref="PartyMember.EquipmentOffset"/>,
/// docs/findings/status-page-stats-with-equipment-static.md). A unit counts when its flags' bit 0 is set, the "present"
/// bit <c>btl::phase::Finalize::vf2</c> loops on (docs/findings/menu-values-party-unit-static.md, medium confidence for
/// "in the party at all"), so a member who hasn't joined isn't named: <c>[NEEDS VERIFICATION]</c> by ear, as is
/// whether the list shows a copy someone wears as a row of its own.</remarks>
public sealed class EquipmentWearers(IBattleParty party, Func<int, string?> nameOf)
{
    /// <summary>The flags bit a unit present in the party has.</summary>
    public const int PresentBit = 0x1;

    // Units run 1 to 19 (docs/findings/battle-party-units-static.md).
    private const int FirstUnit = 1;
    private const int LastUnit = 19;

    /// <summary>The names of the members wearing item <paramref name="itemId"/>, but not <paramref name="except"/>
    /// (the focused character's own, compared ignoring case), in unit order; empty when none or unreadable.</summary>
    public IReadOnlyList<string> Of(int itemId, string? except)
    {
        // Record 0 of each table is empty: no one "wears" an empty slot.
        if ((itemId & 0xfff) == 0)
        {
            return [];
        }
        List<string> names = [];
        for (var unit = FirstUnit; unit <= LastUnit; unit++)
        {
            if (party.Member(unit) is { Flags: { } flags, Equipment: { } equipment } && (flags & PresentBit) != 0
                && equipment.Contains(itemId) && nameOf(unit) is { Length: > 0 } name
                && !string.Equals(name, except, StringComparison.OrdinalIgnoreCase))
            {
                names.Add(name);
            }
        }
        return names;
    }

    /// <summary>"worn by Strohl" or "worn by Strohl and Hulkenberg", or null for no one.</summary>
    public string? Says(int itemId, string? except) => Of(itemId, except) switch
    {
        [] => null,
        [var one] => $"worn by {one}",
        var many => $"worn by {string.Join(", ", many.Take(many.Count - 1))} and {many[^1]}",
    };
}
