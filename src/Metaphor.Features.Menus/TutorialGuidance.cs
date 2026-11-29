using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The mod's own words after a chapter 1 tutorial pop-up's last page (#1030): what a blind player hears from
/// the mod on that screen or system. Said by <see cref="TutorialPopups"/> as "From the mod: ...", before the key hint,
/// since the game turns a pop-up's number into pages, and turns them, in <c>.text1</c> thunks
/// (docs/findings/tutorial-popup-window-static.md, build 548ddc95), where the mod never hooks (ADR 0010), so no page
/// can be added to the pop-up itself (the issue's fallback: speak them after the last page). Keys aren't named here: the key hint after it says the help
/// key, which says them with the player's bindings. The idea of a tutorial's extra pages saying what you'll hear comes
/// from Unseen Desire 0.1.8, a Persona 5 Royal accessibility mod (heavenay.com/unseenDesire, GPL-3.0 per its docs,
/// source not published), from its release notes (docs/raw-sources/unseen-desire-0.1.8-2026-11-25.md); the idea only,
/// no code (CREDITS.md).</summary>
/// <remarks>The numbers are the pop-up's tutorial number, the game's own identity for it (the open's record,
/// docs/findings/tutorial-popup-window-static.md, build 548ddc95). Which number is which topic comes from the
/// maintainer's chapter 1 session logs of 2026-11-21 to 2026-11-23 (each <c>tutorial open</c> record's id beside the
/// title the mod said within 3 seconds; logs local, not saved here) <c>[NEEDS VERIFICATION]</c>, except 46, the
/// field's controls, which the by-ear run named (docs/raw-sources/tutorial-popup-by-ear-2026-11-21.md). Tutorials with
/// nothing the mod says are left out. These are the mod's words, in English until ADR 0025's tables.</remarks>
public static class TutorialGuidance
{
    private static readonly Dictionary<int, string> Lines = new()
    {
        // The field's movement controls.
        [46] = "In the field, the mod can say what is near you, nearest first, step through that list, say where you " +
            "are and your current mission, and guide you to a nearby thing with a beep that is higher ahead and lower " +
            "behind. Walking up to a door or chest says it once.",
        // Fae Sight.
        [47] = "The mod doesn't say what Fae Sight shows yet. The list of what is near you names people, doors, chests " +
            "and enemies.",
        // Ailment types and physical ailments.
        [23] = "The mod doesn't say status ailments in battle yet.",
        [24] = "The mod doesn't say status ailments in battle yet.",
        // The town's local map and what to do next.
        [81] = "The mod doesn't read the local map yet. It can say where you are and your current mission, and it says " +
            "a new mission by itself once you are back in the field.",
        // Saving.
        [142] = "On the save and load screens, the mod says each slot as you move to it.",
    };

    /// <summary>The tutorial numbers that have guidance.</summary>
    public static IReadOnlyCollection<int> Numbers => Lines.Keys;

    /// <summary>The guidance for tutorial <paramref name="number"/>, or null when the mod has none for it.</summary>
    public static string? For(int number) => Lines.GetValueOrDefault(number);

    /// <summary>The guidance as <paramref name="now"/> allows: null while <see cref="MenusFeature.TutorialGuidance"/>
    /// is off.</summary>
    public static string? For(int number, ModSettings now)
    {
        ArgumentNullException.ThrowIfNull(now);
        return now.IsOn(MenusFeature.TutorialGuidance) ? For(number) : null;
    }
}
