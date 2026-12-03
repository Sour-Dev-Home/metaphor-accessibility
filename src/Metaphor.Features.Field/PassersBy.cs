using System.Globalization;

namespace Metaphor.Features.Field;

/// <summary>The people the nearby list leaves out while <see cref="FieldFeature.HidePassersBy"/> is on (#1405): a person the
/// game never lets the player talk to. That is one whose NpcID kind (<c>npc+0x3630</c>, the first number of their
/// object id <c>npc-&lt;kind&gt;-&lt;row&gt;</c>) is 2, 3, 4 or 7, for which the game's talkable test
/// (<c>0x67a220</c>) always returns 0, on game build 548ddc95… (Steam build 18330018;
/// docs/findings/field-npc-talk-prompt-flag-static.md, static). The talk-prompt byte
/// (<see cref="FieldUnit.TalkPrompt"/>) can't pick them out on its own: it is set on at most one person, the one the
/// prompt shows on, so filtering by it would leave only the person in reach. Someone of kinds 0, 1, 5 and 6 may be
/// talkable by their table row (for kinds 0 and 1 at an index a <c>.text1</c> call gives, which the mod can't read),
/// so they stay listed;
/// that kinds 2, 3, 4 and 7 are the town's passers-by is [NEEDS VERIFICATION] by ear.</summary>
public static class PassersBy
{
    private const string Prefix = "npc-";

    /// <summary>Whether <paramref name="unit"/> is a person, said as one, the game never prompts to talk to. A unit whose
    /// kind is unread (no id) is kept.</summary>
    public static bool Is(FieldUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        return unit.Kind == FieldKind.Person && unit.Says == NearbyKind.Person && !unit.TalkPrompt &&
            NpcKind(unit.Id) is 2 or 3 or 4 or 7;
    }

    /// <summary><paramref name="view"/> without its passers-by.</summary>
    public static FieldView Without(FieldView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return view.Units.Any(Is) ? view with { Units = [.. view.Units.Where(unit => !Is(unit))] } : view;
    }

    // The kind in an object id "npc-<kind>-<row>" (FieldUnitReads.Identify), or null for any other id.
    private static int? NpcKind(string? id)
    {
        if (id is null || !id.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }
        var rest = id.AsSpan(Prefix.Length);
        var dash = rest.IndexOf('-');
        return dash > 0 && int.TryParse(rest[..dash], NumberStyles.None, CultureInfo.InvariantCulture, out var kind)
            ? kind : null;
    }
}
