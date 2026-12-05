using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>One action's own pad chords in F2 (#1188): "Next enemy, your pad chords, LB and Y". Enter or A starts a
/// capture: the player holds the chord's buttons and lets go, and it is added, up to <see cref="PadChords.Slots"/>; a
/// third takes the place of the older one. B pressed and let go alone cancels, so B can still be part of a chord.
/// Delete or X clears them; the action's own keys stay, so the default is always there. It sits with the key rows.
/// </summary>
public sealed record PadChordRow : PlayerSetting
{
    private readonly KeyRebinding rebinding;

    internal PadChordRow(KeyRebinding rebinding, PadChordAction action)
        : base(PlayerSettings.Keys, $"{action.Does}, your pad chords",
            "Enter or A, then hold the new chord's buttons and let go, adds it; up to two, a third replaces the older. " +
            "B alone, or Escape, cancels. Delete or X clears them; its own keys keep working.")
    {
        this.rebinding = rebinding;
        Action = action;
    }

    /// <summary>The action the chords work as.</summary>
    public PadChordAction Action { get; }

    /// <summary>What the action does, as the help says it.</summary>
    public string Does => Action.Does;

    public override string Key => SettingsLayout.KeyRowsKey(
        (Action.Places & (KeyPlaces.Anywhere | KeyPlaces.Menu | KeyPlaces.SettingsMenu)) != 0 ? "menus"
        : Action.Places.HasFlag(KeyPlaces.Dialogue) ? "dialogue"
        : Action.Places.HasFlag(KeyPlaces.Field) ? "field"
        : "battle");

    public override string Value(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Action.Said(settings) ?? "none";
    }

    public override SettingChange? Change(ModSettings settings, int steps) => null;

    internal (SettingChange? Change, string? Refusal) Bind(ModSettings now, int chord) =>
        rebinding.BindChord(this, now, chord);

    internal (SettingChange? Change, string? Refusal) Clear(ModSettings now) => KeyRebinding.ClearChords(this, now);
}
