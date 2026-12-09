using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The travel map list's keys (#1579), under <c>keys.menus</c>: U for the next place and Y for the one before,
/// or LB held with D-pad Down or Up on the pad.</summary>
/// <remarks>The design named K and J, the field's next and previous keys, but both are game defaults (J actions 15 and
/// 32, K action 30: docs/raw-sources/action-default-keys-by-log-2026-12-01c.md, build 548ddc95), so the nearest keys
/// no game action uses stand in: U beside J, Y beside it for the one before. U is also the field's scan key and a
/// dialogue line key, both limited to their own screens, so they don't meet the travel map's. The pad chord is the
/// field's (<c>FieldBindings</c>): LB <c>0x0400</c>, D-pad Down <c>0x0040</c> and Up <c>0x0010</c> in the game's mask
/// (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md). Whether the travel map uses LB itself is
/// [NEEDS VERIFICATION]. The objective key (#1593) is O, as in the field: the field's keys don't work on the travel
/// map, so they don't meet; whether the game uses O there is [NEEDS VERIFICATION]. On the pad the objective is the hold
/// buttons with Menu (<c>0x0008</c>, same source), as the field's objective chord (#1787): no other mod chord in a menu
/// is LB with Menu, and Menu is hidden from the game while the chord is held on the map. 0 for none.</remarks>
public sealed record TravelMapBindings(
    int NextKey, int PreviousKey, int HoldButtons, int NextButton, int PreviousButton, int ObjectiveKey = 0x4F,
    int ObjectiveButton = 0x0008)
{
    /// <summary>U and Y, and LB with D-pad Down and Up; O, and LB with Menu, for the objective.</summary>
    public static TravelMapBindings Default { get; } = new(0x55, 0x59, 0x0400, 0x0040, 0x0010);

    /// <summary>The bindings the settings file names, each missing or unusable one the default.</summary>
    public static TravelMapBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(
            MenuKeys.TravelMapNextKey.From(settings), MenuKeys.TravelMapPreviousKey.From(settings),
            MenuKeys.TravelMapHoldButtons.From(settings), MenuKeys.TravelMapNextButton.From(settings),
            MenuKeys.TravelMapPreviousButton.From(settings), MenuKeys.TravelMapObjectiveKey.From(settings),
            MenuKeys.TravelMapObjectiveButton.From(settings));
    }
}

/// <summary>A list the travel map list's keys step through: the travel map's places (<see cref="TravelMapList"/>) or
/// the Archetype Tree's archetypes (<see cref="ArchetypeTreeList"/>, #1728), which share the keys.</summary>
public interface ISteppedList
{
    /// <summary>Whether the list's screen is up, so its keys are kept from the game.</summary>
    bool IsUp { get; }

    /// <summary>A next (1) or previous (-1) press; whether the list took it.</summary>
    bool StepBy(int direction);

    /// <summary>An objective-key press; whether the list took it.</summary>
    bool ToObjective();
}

/// <summary>Hands a list's key presses to <see cref="ISteppedList.StepBy"/>, and the objective key's to
/// <see cref="ISteppedList.ToObjective"/>: one instance per list, each with the travel map list's bindings (the
/// Archetype Tree's without the objective key). While the list's screen is up the
/// bindings are kept from the game, so the D-pad doesn't also move the pin or the cursor; elsewhere every read passes
/// unchanged. A press is an up-to-down edge on any pad or the keyboard. Any of the game's threads may call it.</summary>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.TravelMapList, CampMenusFeature.ArchetypeTreeList)]
public sealed class TravelMapKeys(ISteppedList list, Func<TravelMapBindings> bindings) : IInputControls
{
    private readonly Lock gate = new();
    private readonly KeyPress next = new();
    private readonly KeyPress previous = new();
    private readonly KeyPress objective = new();

    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var now = bindings();
        var chord = now.HoldButtons != 0 && (buttons & now.HoldButtons) == now.HoldButtons;
        var nextHeld = chord && now.NextButton != 0 && (buttons & now.NextButton) == now.NextButton;
        var previousHeld = chord && now.PreviousButton != 0 && (buttons & now.PreviousButton) == now.PreviousButton;
        var objectiveHeld = chord && now.ObjectiveButton != 0 &&
            (buttons & now.ObjectiveButton) == now.ObjectiveButton;
        var kept = Read(pad, nextHeld, previousHeld);
        var objectiveKept = Objective(pad, objectiveHeld);
        return buttons & ~((kept && nextHeld ? now.NextButton : 0) | (kept && previousHeld ? now.PreviousButton : 0) |
            (objectiveKept ? now.ObjectiveButton : 0));
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var now = bindings();
        var nextHeld = now.NextKey != 0 && keys.Contains(now.NextKey);
        var previousHeld = now.PreviousKey != 0 && keys.Contains(now.PreviousKey);
        var objectiveHeld = now.ObjectiveKey != 0 && keys.Contains(now.ObjectiveKey);
        var kept = Read(KeyPress.KeyboardSource, nextHeld, previousHeld);
        var objectiveKept = Objective(KeyPress.KeyboardSource, objectiveHeld);
        return kept || objectiveKept
            ? [.. keys.Where(key => !(kept && nextHeld && key == now.NextKey) &&
                !(kept && previousHeld && key == now.PreviousKey) && !(objectiveKept && key == now.ObjectiveKey))]
            : keys;
    }

    // As Read, for the objective key (#1593) and chord (#1787).
    private bool Objective(int source, bool held)
    {
        bool pressed;
        lock (gate)
        {
            pressed = objective.Update(source, held);
        }
        if (!held)
        {
            return false;
        }
        if (pressed)
        {
            list.ToObjective();
        }
        return list.IsUp;
    }

    // Records what the source holds, steps on a press, and says whether to keep the held bindings from the game: held
    // while the map is up.
    private bool Read(int source, bool nextHeld, bool previousHeld)
    {
        bool nextPressed;
        bool previousPressed;
        lock (gate)
        {
            nextPressed = next.Update(source, nextHeld);
            previousPressed = previous.Update(source, previousHeld);
        }
        if (!nextHeld && !previousHeld)
        {
            return false;
        }
        if (nextPressed)
        {
            list.StepBy(1);
        }
        else if (previousPressed)
        {
            list.StepBy(-1);
        }
        return list.IsUp;
    }
}
