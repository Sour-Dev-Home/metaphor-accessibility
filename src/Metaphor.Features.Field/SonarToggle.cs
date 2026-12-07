using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The sonar's quick toggle (#1727, the maintainer's decision of 2026-12-06): in free roam a press of its key,
/// or of its button with <see cref="FieldBindings.HoldButtons"/> held, turns <see cref="FieldFeature.Sonar"/> on or off
/// in the settings file, as the settings menu's Sonar row does (#1174, <see cref="ModeSetting"/>), and says so. The
/// sonar counts as off when its toggle is off or its mode is 0; turning it on keeps a held mode and sets always for a
/// mode of 0. The key and the button are kept from the game while they toggle.</summary>
[FeatureSetting<FieldFeature>(FieldFeature.SonarToggle)]
public sealed class SonarToggle : IInputControls
{
    /// <summary>Said when the settings file can't be written; the sonar stays as it was.</summary>
    public const string NotChangedText = "Sonar not changed";

    private static readonly string[] TogglePath =
        [SettingKey.Of(FieldFeature.Sonar).Group, SettingKey.Of(FieldFeature.Sonar).Name];

    private static readonly string[] ModePath = ["limits", Sonar.ModeLimit.Group, Sonar.ModeLimit.Name];

    private readonly Lock gate = new();
    private readonly Lock flipping = new();
    private readonly IAnnouncer announcer;
    private readonly Func<ModSettings> settings;
    private readonly Func<IReadOnlyList<SettingChange>, bool> write;
    private readonly Func<SonarBindings> bindings;
    private readonly Func<FieldBindings> fieldBindings;
    private readonly FreeRoamGate roam;
    private readonly HashSet<int> padHolding = [];
    private bool keyHeld;

    /// <summary>A toggle over <paramref name="settings"/>, writing through <paramref name="write"/>
    /// (<see cref="SettingsEditor.SetAll"/>), speaking through <paramref name="announcer"/>, in
    /// <paramref name="field"/>'s free roam.</summary>
    public SonarToggle(
        IFieldReads field, IAnnouncer announcer, Func<ModSettings> settings,
        Func<IReadOnlyList<SettingChange>, bool> write, Func<SonarBindings> bindings, Func<FieldBindings> fieldBindings)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(write);
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(fieldBindings);
        this.announcer = announcer;
        this.settings = settings;
        this.write = write;
        this.bindings = bindings;
        this.fieldBindings = fieldBindings;
        roam = new FreeRoamGate(field);
    }

    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var hold = fieldBindings().HoldButtons;
        var button = bindings().ToggleButton;
        var chord = hold | button;
        var held = Wanted() && hold != 0 && button != 0 && (buttons & chord) == chord && roam.Open();
        bool pressed;
        lock (gate)
        {
            pressed = held && padHolding.Add(pad);
            if (!held)
            {
                padHolding.Remove(pad);
            }
        }
        if (pressed)
        {
            Flip();
        }
        return held ? buttons & ~button : buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var bound = bindings().ToggleKey;
        var down = bound != 0 && keys.Contains(bound);
        bool pressed;
        lock (gate)
        {
            pressed = down && !keyHeld;
            keyHeld = down;
        }
        if (!down || !Wanted() || !roam.Open())
        {
            return keys;
        }
        if (pressed)
        {
            Flip();
        }
        return [.. keys.Where(k => k != bound)];
    }

    private bool Wanted() => settings().IsOn(FieldFeature.SonarToggle);

    // Off turns the toggle off and leaves the mode; on turns it on, with always for a mode of 0 (ModeSetting's To).
    // One flip at a time, so a key and a chord pressed together on two threads don't both read the same state.
    private void Flip()
    {
        lock (flipping)
        {
            FlipNow();
        }
    }

    private void FlipNow()
    {
        var now = settings();
        var mode = Sonar.ModeLimit.From(now);
        var on = now.IsOn(FieldFeature.Sonar) && mode != (int)SonarMode.Off;
        IReadOnlyList<SettingChange> changes = on
            ? [new SettingChange(TogglePath, "false")]
            : mode == (int)SonarMode.Off
                ? [new SettingChange(ModePath, ((int)SonarMode.Always).ToString(CultureInfo.InvariantCulture)),
                    new SettingChange(TogglePath, "true")]
                : [new SettingChange(TogglePath, "true")];
        var said = write(changes) ? on ? "Sonar off" : "Sonar on" : NotChangedText;
        announcer.Announce(new Announcement(said, Interrupt: true));
    }
}
