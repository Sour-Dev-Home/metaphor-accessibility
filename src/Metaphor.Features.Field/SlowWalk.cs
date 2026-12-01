using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>Slow walk (#957): while the field's hold button and the slow-walk button are held in free roam, the
/// player's own left stick is handed to the game scaled toward its centre, so a full push becomes a light one. It never
/// pushes a stick and never presses a button: it only shrinks the left stick of a pad read the game made
/// (<see cref="Sticks"/>), through the existing stick write-back. Auto-walk stops on the chord's press before the
/// sticks are read, so the stick it shrinks is the player's. That a light push walks rather than runs is
/// [NEEDS VERIFICATION] by ear (docs/findings/field-player-walk-run-and-force-dash-static.md). The keyboard's movement
/// keys are read as actions (docs/findings/live-action-bindings-static.md), not through the pad's stick, so this
/// doesn't slow them.</summary>
[FeatureSetting<FieldFeature>(FieldFeature.SlowWalk)]
public sealed class SlowWalk : IInputControls, IStickControls
{
    private readonly Lock gate = new();
    private readonly Func<bool> on;
    private readonly Func<SlowWalkBindings> bindings;
    private readonly Func<int> percent;
    private readonly FreeRoamGate roam;
    private bool buttonKept;

    /// <summary>Slow walk over <paramref name="field"/>, on while <paramref name="on"/> says so, on
    /// <paramref name="bindings"/>, scaling the left stick to <paramref name="percent"/> of the player's push.
    /// </summary>
    public SlowWalk(IFieldReads field, Func<bool> on, Func<SlowWalkBindings> bindings, Func<int> percent)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(percent);
        this.on = on;
        this.bindings = bindings;
        this.percent = percent;
        roam = new FreeRoamGate(field);
    }

    /// <summary>Takes one read of the buttons: the slow-walk button held with the hold button in free roam is kept from
    /// the game, and stays kept until it is let go, so letting go of the hold button first presses nothing.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var b = bindings();
        var chord = Held(b, buttons) && on() && roam.Open();
        lock (gate)
        {
            buttonKept = (buttonKept || chord) && (buttons & b.SlowButton) != 0;
            return buttonKept ? buttons & ~b.SlowButton : buttons;
        }
    }

    /// <summary>Hands the keys on: slow walk has no key.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys) => keys;

    /// <summary>Takes one made read of the sticks: while the chord is held in free roam, hands the game the left stick
    /// scaled toward its centre; otherwise the sticks as read.</summary>
    public PadSticks Sticks(int pad, int buttons, PadSticks sticks)
    {
        if (!Held(bindings(), buttons) || !on() || !roam.Open())
        {
            return sticks;
        }
        var scale = Math.Clamp(percent(), 0, 100) / 100.0;
        return sticks with { LeftX = Scaled(sticks.LeftX, scale), LeftY = Scaled(sticks.LeftY, scale) };
    }

    private static bool Held(SlowWalkBindings b, int buttons)
    {
        // A slow-walk button that is also a hold button would make the hold alone the chord: no chord then.
        var both = b.HoldButtons | b.SlowButton;
        return b.HoldButtons != 0 && b.SlowButton != 0 && (b.HoldButtons & b.SlowButton) == 0
            && (buttons & both) == both;
    }

    // Toward the centre by the scale, each axis within the 0 to 255 the game writes.
    private static int Scaled(int axis, double scale) => Math.Clamp(
        PadSticks.Centre + (int)Math.Round((axis - PadSticks.Centre) * scale, MidpointRounding.AwayFromZero), 0, 0xFF);

    /// <summary>The share of the player's push handed on (#957): 10 to 90 percent, in steps of 5. The default is the
    /// mod's own guess until a by-ear session finds where the game walks [NEEDS VERIFICATION].</summary>
    public static SliderLimit Share { get; } = new("field", "slowWalkPercent", 40, 10, 90, 5)
    {
        Spoken = "Slow walk push",
        Description = "How much of your left stick push slow walk (`slowWalk`) hands the game, in percent.",
        Order = 45,
    };
}

/// <summary>Slow walk's buttons (#957): the field's hold button and the button held with it.</summary>
/// <param name="HoldButtons">The field's hold button (<see cref="FieldBindings.HoldButtons"/>).</param>
/// <param name="SlowButton">Held with <paramref name="HoldButtons"/>: walks slowly, or 0 for none.</param>
public sealed record SlowWalkBindings(int HoldButtons, int SlowButton)
{
    /// <summary>A on the pad (<c>0x4000</c> in the game's mask, docs/raw-sources/pad-and-keyboard-state-2026-11-16.md,
    /// game build 548ddc95…, Steam build 18330018): proposed, the mod's own choice, used by no other default chord
    /// under LB (<see cref="FieldBindings.Default"/>, <see cref="StickBindings.Default"/>,
    /// <see cref="CursorBindings.Default"/>, <see cref="SonarBindings.Default"/>). Whether the game does anything on
    /// LB with A is [NEEDS VERIFICATION].</summary>
    public const int DefaultSlowButton = 0x4000;

    /// <summary>The slow-walk button the settings file's <c>keys.field.slowWalkButton</c> names, or
    /// <see cref="DefaultSlowButton"/>.</summary>
    public static int ButtonFrom(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.Binding("field", "slowWalkButton", DefaultSlowButton);
    }
}
