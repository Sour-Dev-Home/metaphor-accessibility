using System.Globalization;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle;

/// <summary>The words a battle hit is said with (#1749: moved out of <see cref="HitLines"/>): its number, what it was
/// (critical, weak, resist), its outcome (knocked out, defeated, revived), the result of a hit with no number, and the
/// ordinals that name a target by its place.</summary>
public static class HitWords
{
    /// <summary>An HP change as said: damage as its number ("34"), a gain as "34 healed".</summary>
    public static string Change(long change) => change < 0
        ? string.Create(CultureInfo.InvariantCulture, $"{-change}")
        : string.Create(CultureInfo.InvariantCulture, $"{change} healed");

    /// <summary>The outcome the HP left shows (#254): 0 after damage is a knock-out or a defeat, a gain equal to the
    /// HP left was a gain from 0, a revive. Read from the hit's own numbers; no banner is used. Null for none.
    /// </summary>
    public static string? Outcome(BattleHit hit)
    {
        ArgumentNullException.ThrowIfNull(hit);
        return (hit.HpLeft, hit.HpChange, hit.Side) switch
        {
            (0, < 0, BattleSide.Ally) => "knocked out",
            (0, < 0, BattleSide.Enemy) => "defeated",
            (_, > 0, BattleSide.Ally) when hit.HpLeft == hit.HpChange => "revived",
            _ => null,
        };
    }

    /// <summary>What the game's own popup marks the hit as: its style (#695) a critical or a weakness, or its kind
    /// a resisted hit (#1763, <see cref="BattleHit.ResistKind"/>): "critical", "weak", "resist", or null.</summary>
    public static string? Style(BattleHit hit)
    {
        ArgumentNullException.ThrowIfNull(hit);
        return hit.Style switch
        {
            BattleHit.CriticalStyle => "critical",
            BattleHit.WeakStyle => "weak",
            _ => hit.Kind == BattleHit.ResistKind ? "resist" : null,
        };
    }

    /// <summary>What a hit with no number was, as the action line says it after its target (#1679): "missed" for kind 4,
    /// "nulled" for kind <c>0x100</c> (docs/findings/battle-hit-kind-miss-null-logged.md), "no damage" for <c>0x200</c>,
    /// never seen in a log, so which result it is is <c>[NEEDS VERIFICATION]</c>; null for a kind with a number.
    /// </summary>
    public static string? ResultWord(int kind) => kind switch
    {
        BattleHit.MissKind => "missed",
        BattleHit.NullKind => "nulled",
        BattleHit.UnseenKind => "no damage",
        _ => null,
    };

    /// <summary>"First ally", "Second enemy", ... ; past the tenth, "11th ally".</summary>
    public static string Ordinal(int n, string noun) => $"{OrdinalWord(n)} {noun}";

    /// <summary>"First", "Second", ... ; past the tenth, "11th".</summary>
    public static string OrdinalWord(int n) => n >= 1 && n <= Ordinals.Length
        ? Ordinals[n - 1]
        : string.Create(CultureInfo.InvariantCulture, $"{n}th");

    private static readonly string[] Ordinals =
        ["First", "Second", "Third", "Fourth", "Fifth", "Sixth", "Seventh", "Eighth", "Ninth", "Tenth"];
}
