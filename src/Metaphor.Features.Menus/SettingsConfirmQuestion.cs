using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Knows which question a settings page's yes/no dialog asks (#562), from the press that opened it: B on a
/// page, or A on its OK button, opens the save-changes question; Start opens the Restore Defaults one. Both dialogs are
/// alike in every cursor record, so the press is all that tells them apart. A press is a button going down on a pad
/// read the game made (#225), or a key going down whose action stands for one of those buttons (#1565); the question is kept until the dialog opens, and forgotten when the focus moves or
/// another screen opens first, as when B leaves a page with nothing changed. Safe to call from several threads.
/// </summary>
/// <remarks>On build 548ddc95 (docs/raw-sources/settings-confirm-dialogs-session-2026-11-21.md): every dialog that opened
/// on a page followed one of those presses, B and A-on-OK going on to the category list and Start back to the page. The
/// labels are the system file's <c>System_Option_63</c> and <c>System_Option_64</c>; that the dialogs draw them is
/// <c>[NEEDS VERIFICATION]</c> (by ear). Keyboard presses count too (#1565): Tab opened Restore Defaults by ear on
/// 2026-12-04; that the other keys open the dialogs as their pad buttons do is <c>[NEEDS VERIFICATION]</c>. A dialog opened from a screen inside a page, such as the brightness screen's, gets no
/// question, but for B on the brightness screen while its setting is on: that dialog opened after both B presses there and
/// went back to the Graphics page after Yes (docs/raw-sources/settings-brightness-confirm-session-2026-11-21.md). Its label is taken as <c>System_Option_111</c> "Confirm
/// brightness?" over <c>_110</c>, which adds "You can adjust this setting later."; which the dialog draws is <c>[NEEDS VERIFICATION]</c> (by ear). On the Key Configuration page Start opens its Restore Defaults dialog too, given
/// the same label; whether that dialog draws <c>System_Option_64</c> or the key configuration's own
/// <c>System_message_PC_19</c> is <c>[NEEDS VERIFICATION]</c>
/// (docs/raw-sources/key-config-restore-defaults-session-2026-11-21.md). The graphics revert countdown
/// (<c>System_tips_message_PC_47</c>) is opened by each page after its save question when a Graphics or Display
/// setting changed (docs/findings/settings-revert-and-language-dialogs-static.md), so the next dialog after the save
/// one, before any screen but a page takes the focus, is taken as it, while tested; that it opens a
/// <c>YesNoChoiceSample</c> and in that order is <c>[NEEDS VERIFICATION]</c> (by ear).</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.Menus)]
public sealed class SettingsConfirmQuestion : IScreenObserver, IPadWatcher, IKeyWatcher, IYesNoQuestion
{
    // The game's pad mask bits on build 548ddc95 (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
    private const int AButton = 0x4000;
    private const int BButton = 0x2000;
    private const int StartButton = 0x0008;

    private const string SaveLabel = "System_Option_63";
    private const string DefaultsLabel = "System_Option_64";
    private const string BrightnessLabel = "System_Option_111";

    // The graphics revert countdown's question, which the four pages' 0x80a2e0 and its copies name
    // (docs/findings/settings-revert-and-language-dialogs-static.md).
    private const string RevertLabel = "System_tips_message_PC_47";

    // Escape is no action's key in the live map (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md), so it is
    // taken as a fixed back key, as SkipSceneQuestion takes it; that it goes back on a settings page and opens the save
    // question there is [NEEDS VERIFICATION] by ear (#1565).
    private const int EscapeKey = 0x1B;

    private readonly Func<bool> brightnessOn;
    private readonly Lock gate = new();
    private readonly Dictionary<int, int> held = [];
    private readonly HashSet<int> heldKeys = [];

    // The focus while a page holds it, else null.
    private ScreenEvent? page;

    // The label of the question the next yes/no dialog asks.
    private string? question;

    // Whether the save question was the last one given, so a dialog that follows it is the revert countdown.
    private bool afterSave;

    /// <summary>A question source that never gives the brightness screen's question.</summary>
    public SettingsConfirmQuestion()
        : this(brightnessOn: () => false)
    {
    }

    /// <summary>The keys the game's actions are bound to now (#1506), which a keyboard press is read by; the defaults when
    /// unset.</summary>
    public BoundKeys BoundKeys { get; init; } = BoundKeys.Defaults;

    /// <summary>Whether the graphics revert countdown's question is given (#562), read when its dialog opens; off
    /// unless set.</summary>
    public Func<bool> RevertOn { get; init; } = () => false;

    /// <param name="brightnessOn">Whether the brightness screen's question is given, read when its dialog opens.</param>
    public SettingsConfirmQuestion(Func<bool> brightnessOn)
    {
        ArgumentNullException.ThrowIfNull(brightnessOn);
        this.brightnessOn = brightnessOn;
    }

    /// <summary>Follows the focus: on a page or not, and forgets the question on any change but the dialog's opening
    /// and the page being left for it.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        lock (gate)
        {
            if (change.Change == ScreenChange.Left)
            {
                page = null;
                return;
            }
            if (change.Screen == YesNoDialogFocus.Screen)
            {
                // A move inside the dialog forgets a press's question but not the wait for the countdown.
                page = null;
                question = change.Change == ScreenChange.Entered ? question : null;
                return;
            }
            question = null;
            page = CursorScreens.IdOf(change.ScreenClass)
                is CursorScreenId.SettingsPage or CursorScreenId.KeyConfig or CursorScreenId.Brightness ? change : null;
            // The page taking the focus back may come before the countdown; anything else ends the wait for it.
            afterSave &= change.Change == ScreenChange.Entered
                && CursorScreens.IdOf(change.ScreenClass) == CursorScreenId.SettingsPage;
        }
    }

    /// <summary>Takes one pad read and keeps the question its press on a page opens.</summary>
    public void Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return;
        }
        lock (gate)
        {
            var pressed = buttons & ~held.GetValueOrDefault(pad);
            held[pad] = buttons;
            if (pressed != 0)
            {
                Pressed(
                    confirm: (pressed & AButton) != 0, back: (pressed & BButton) != 0, menu: (pressed & StartButton) != 0);
            }
        }
    }

    /// <summary>Takes one keyboard read and keeps the question its press on a page opens (#1565): the keys Confirm,
    /// Cancel and Menu are bound to now stand for A, B and Start, and Escape for B.</summary>
    public void Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        lock (gate)
        {
            var pressed = keys.Where(key => !heldKeys.Contains(key)).ToList();
            heldKeys.Clear();
            heldKeys.UnionWith(keys);
            if (pressed.Count > 0)
            {
                var cancel = BoundKeys.Key(GameActions.Cancel);
                Pressed(
                    confirm: pressed.Contains(BoundKeys.Key(GameActions.Confirm)),
                    back: pressed.Contains(cancel) || pressed.Contains(EscapeKey),
                    menu: pressed.Contains(BoundKeys.Key(GameActions.Menu)));
            }
        }
    }

    // Keeps the question a press opens on the focused page, or none. Called under the gate.
    private void Pressed(bool confirm, bool back, bool menu) =>
        question = page is null ? null
            : CursorScreens.IdOf(page.ScreenClass) == CursorScreenId.KeyConfig ? (menu ? DefaultsLabel : null)
            : CursorScreens.IdOf(page.ScreenClass) == CursorScreenId.Brightness ? (back ? BrightnessLabel : null)
            : back || (confirm && page.OffList) ? SaveLabel
            : menu ? DefaultsLabel
            : null;

    /// <inheritdoc/>
    public string? TakeQuestion()
    {
        string? label;
        lock (gate)
        {
            label = question ?? (afterSave ? RevertLabel : null);
            question = null;
            afterSave = label == SaveLabel;
        }
        return label == BrightnessLabel && !brightnessOn() ? null
            : label == RevertLabel && !RevertOn() ? null
            : label;
    }
}
