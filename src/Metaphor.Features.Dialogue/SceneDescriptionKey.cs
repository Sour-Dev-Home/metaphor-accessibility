using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>The details key's bindings (ADR 0031): <c>F3</c> on the keyboard, R3 on the pad.</summary>
/// <param name="Key">The keyboard key.</param>
/// <param name="Buttons">The pad buttons.</param>
public sealed record SceneDescriptionBindings(int Key, int Buttons)
{
    /// <summary>F3 (<c>0x72</c>, VK_F3) and R3 (<see cref="ShoulderTaps.RightThumb"/>).</summary>
    public static SceneDescriptionBindings Default { get; } = new(0x72, ShoulderTaps.RightThumb);

    /// <summary>The bindings in the settings file, each defaulting as above.</summary>
    public static SceneDescriptionBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(
            settings.Binding("dialogue", "detailsKey", Default.Key),
            settings.Binding("dialogue", "detailsButtons", Default.Buttons))
        {
            SecondKey = settings.Binding("dialogue", "detailsSecondKey", Default.SecondKey),
        };
    }

    /// <summary>The key's second binding (#2407, <see cref="Core.Input.SecondKey"/>): period.</summary>
    public int SecondKey { get; init; } = Core.Input.SecondKey.Period;
}

/// <summary>The details key (#1563, ADR 0031): while the dialogue window holds a message, or a described in-engine scene
/// plays (<see cref="InScene"/>, #2495), a press reads the scene description in effect, and the key is hidden from the
/// game; elsewhere, but for <see cref="AlsoActive"/>, it does nothing and the game keeps it. A press
/// is an up-to-down edge on any pad or the keyboard, as for <see cref="DialogueContextKeys"/>.</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.SceneDescriptions)]
public sealed class SceneDescriptionKey : IWindowInputControls
{
    private readonly Lock gate = new();
    private readonly Func<SceneDescriptionBindings> liveBindings;
    private readonly Action details;
    private readonly KeyPress held = new();
    private bool open;

    /// <param name="bindings">The bindings in force, read on each input read.</param>
    /// <param name="details">Reads the description in effect.</param>
    public SceneDescriptionKey(Func<SceneDescriptionBindings> bindings, Action details)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(details);
        liveBindings = bindings;
        this.details = details;
    }

    public void WindowRead(long? currentMessage)
    {
        lock (gate)
        {
            open = currentMessage is { } message && message != 0;
        }
    }

    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var binding = liveBindings().Buttons;
        return Read(pad, held.Holds(buttons, binding)) ? buttons & ~binding : buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var live = liveBindings();
        var key = Core.Input.SecondKey.Of(keys, live.Key, live.SecondKey);
        var now = held.Holds(keys, key);
        return Read(KeyPress.KeyboardSource, now) && now ? [.. keys.Where(k => k != key)] : keys;
    }

    /// <summary>Where else the key works as in a dialogue window: while a movie waits at a described moment (#1018),
    /// where it lets the movie go on, and while one plays past a detail the key reads (#2489). Nowhere when
    /// omitted.</summary>
    public Func<bool> AlsoActive { get; init; } = () => false;

    /// <summary>Whether a described in-engine scene plays, given whether the window holds a message
    /// (<see cref="DescribedSceneSpan.Playing"/>). Never when omitted.</summary>
    public Func<bool, bool> InScene { get; init; } = _ => false;

    /// <summary>Whether any scene or movie plays, described or not, given whether the window holds a message (#2519):
    /// a press there with nothing to read calls <see cref="Nothing"/>, and the game still gets the key, since the mod
    /// has nothing to give for it. Never when omitted.</summary>
    public Func<bool, bool> InAnyScene { get; init; } = _ => false;

    /// <summary>Answers a press in a scene with nothing to read. None when omitted.</summary>
    public Action? Nothing { get; init; }

    /// <summary>Told of a press left to the game, for the report log. None when omitted.</summary>
    public Action? LeftToGame { get; init; }

    // Records what the source holds, reads on a press, and says whether the binding is hidden: while the window is open,
    // while a described scene plays, or while it is active elsewhere.
    private bool Read(int source, bool now)
    {
        bool pressed;
        bool reads;
        bool lineUp;
        lock (gate)
        {
            lineUp = open;
        }
        // Outside the lock: both read the game.
        var elsewhere = InScene(lineUp) || AlsoActive();
        var anyScene = InAnyScene(lineUp);
        lock (gate)
        {
            reads = open || elsewhere;
            pressed = held.Update(source, now);
        }
        if (pressed)
        {
            (reads ? details : anyScene ? Nothing : LeftToGame)?.Invoke();
        }
        return reads;
    }
}
