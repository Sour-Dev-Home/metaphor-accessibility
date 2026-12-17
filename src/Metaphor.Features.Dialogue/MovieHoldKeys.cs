using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>The confirm press that lets a held movie go on (#2160, ADR 0027: confirm is the taught way to resume a held
/// movie): A alone on a pad, Enter or Space alone on the keyboard. While the mod holds a movie the game gets no input at
/// all (<see cref="Metaphor.Core.Menus.MovieCuePause"/> as an <see cref="IInputBlock"/>), since in the 2026-12-17
/// session an A press on a held movie skipped it (docs/findings/movie-start-order-and-focus-pause-session.md); so the
/// press is the mod's, and stays hidden from the game until it is let go, so it can't reach the movie it resumed: A and
/// Space are taken out of the read, and a held Enter keeps every key from the game (<see cref="BlocksKeys"/>), since
/// Enter also sits in the game's fixed-key mask, which only a block clears (<c>KeyboardReadHook</c>). A alone, so the
/// flag key's chord (LT+RT with A) doesn't resume. Confirm in the game's own Skip? menu is A on a pad and Space on the
/// keyboard (heard 2026-11-23, <c>SkipSceneQuestion</c>); Enter is the taught keyboard confirm (ADR 0027).</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.MovieCuePauses)]
public sealed class MovieHoldKeys : IInputControls, IInputBlock
{
    /// <summary>The tip said once with the first movie held at a description.</summary>
    public const string TipId = "movie-hold";

    /// <summary>How a held movie goes on, and how to skip one on purpose: the game's Skip? question opens on Start
    /// (Menu) or Escape while a movie plays (<c>SkipSceneQuestion</c>, docs/findings/skip-menu-open-ui-sound.md); while
    /// it is held no press reaches the game.</summary>
    public const string TipText = "The movie waits: A or Enter lets it go on, then Menu or Escape asks to skip it.";

    /// <summary>A in the game's pad mask (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).</summary>
    public const int ConfirmButton = 0x4000;

    /// <summary>Enter (<c>VK_RETURN</c>).</summary>
    public const int EnterKey = 0x0D;

    /// <summary>Space (<c>VK_SPACE</c>).</summary>
    public const int SpaceKey = 0x20;

    private readonly Lock gate = new();
    private readonly Func<bool> goOn;
    private readonly KeyPress button = new(BindingMatch.Alone);
    private readonly KeyPress key = new(BindingMatch.Alone);
    private bool buttonKept;
    private bool keyKept;

    /// <param name="goOn">Lets the held movie go on; false when nothing is held, so the press is left alone.</param>
    public MovieHoldKeys(Func<bool> goOn)
    {
        ArgumentNullException.ThrowIfNull(goOn);
        this.goOn = goOn;
    }

    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        bool pressed;
        lock (gate)
        {
            pressed = button.Update(pad, button.Holds(buttons, ConfirmButton));
        }
        var resumed = pressed && goOn();
        lock (gate)
        {
            buttonKept = (buttonKept || resumed) && (buttons & ConfirmButton) != 0;
            return buttonKept ? buttons & ~ConfirmButton : buttons;
        }
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        bool pressed;
        lock (gate)
        {
            pressed = key.Update(KeyPress.KeyboardSource, key.Holds(keys, EnterKey) || key.Holds(keys, SpaceKey));
        }
        var resumed = pressed && goOn();
        lock (gate)
        {
            keyKept = (keyKept || resumed) && keys.Any(IsConfirm);
            return keyKept ? [.. keys.Where(k => !IsConfirm(k))] : keys;
        }
    }

    /// <summary>Nothing: the pad's A is taken out of the read itself.</summary>
    public bool BlocksPad => false;

    /// <summary>While the confirm key that let a movie go on is still down: Enter's fixed-key bit would reach the game
    /// otherwise.</summary>
    public bool BlocksKeys
    {
        get
        {
            lock (gate)
            {
                return keyKept;
            }
        }
    }

    private static bool IsConfirm(int code) => code is EnterKey or SpaceKey;
}
