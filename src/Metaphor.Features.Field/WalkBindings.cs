using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>What auto-walk's start found (#184): whether guidance now guides, and the line to say, or null when the
/// beep said its own "Guiding to".</summary>
/// <param name="Guiding">Whether the beep guides, so it may walk.</param>
/// <param name="Line">What to say, or null.</param>
public sealed record WalkStart(bool Guiding, string? Line);

/// <summary>Auto-walk's keys (#184): the key, and the pad's chord of the field's hold button with the walk button.
/// </summary>
/// <param name="WalkKey">The key that starts or stops it.</param>
/// <param name="HoldButtons">The button held for the chord: the field's (<see cref="FieldBindings.HoldButtons"/>).</param>
/// <param name="WalkButton">With <paramref name="HoldButtons"/>: starts or stops it, or 0 for none.</param>
public sealed record WalkBindings(int WalkKey, int HoldButtons, int WalkButton);

/// <summary>The keys of the stick features (#701, #184), in the settings file's <c>keys.field</c>. Buttons are bits of
/// the game's 16-bit pad mask; keys are Windows virtual-key codes.</summary>
/// <param name="ScanKey">The key that says the nearest thing ahead, left, right and behind (#701).</param>
/// <param name="WalkKey">The key that starts or stops auto-walk (#184).</param>
/// <param name="WalkButton">With the field's hold button (<see cref="FieldBindings.HoldButtons"/>): as
/// <paramref name="WalkKey"/>, or 0 for none.</param>
/// <param name="ScanButtons">The pad chord for <paramref name="ScanKey"/>, or 0 for none: RB with R3 (<c>0x0800</c>
/// and <c>0x0004</c>, docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, build 548ddc95, Steam 18330018), a click
/// of the stick the RB scan layer pushes (#1787). RB is held back in free roam (FieldShoulderHold), and R3 is no
/// single-button mod binding in the field; R3 is hidden from the game while the chord is held.</param>
public sealed record StickBindings(int ScanKey, int WalkKey, int WalkButton, int ScanButtons = 0x0800 | 0x0004)
{
    /// <summary>U (<c>0x55</c>) to scan, H (<c>0x48</c>) to walk, and Y on the pad (<c>0x1000</c>) with the field's LB:
    /// proposed, the mod's own choices, free among the mod's field keys and within the game's keyboard read of 8 to
    /// <c>0xEF</c> (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, which also maps Y to <c>0x1000</c>, game build
    /// 548ddc95…, Steam build 18330018). Whether the game's own keyboard map uses U or H is [NEEDS VERIFICATION], as
    /// for J and K; Y under the held LB never reaches the game (#811's chord rule).</summary>
    public static StickBindings Default { get; } = new(0x55, 0x48, 0x1000);

    /// <summary>The bindings the settings file's <c>keys.field</c> object names, each missing or unusable one the
    /// default.</summary>
    public static StickBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(
            settings.Binding("field", "scanKey", Default.ScanKey),
            settings.Binding("field", "walkKey", Default.WalkKey),
            settings.Binding("field", "walkButton", Default.WalkButton),
            settings.Binding("field", "scanButtons", Default.ScanButtons));
    }
}
