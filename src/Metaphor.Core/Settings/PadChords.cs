using System.Numerics;

namespace Metaphor.Core.Settings;

/// <summary>A mod action the player can give pad chords of their own (#1188): up to <see cref="PadChords.Slots"/>
/// extra chords, each working as the action's own binding does. The action's own key and pad binding stay, so a
/// pad-only player always has the default to fall back on. <see cref="Chords"/> are stored in the settings file's
/// <c>keys</c> object beside the action's own bindings, named after its pad button (else its key): for
/// <c>nextButton</c>, <c>nextButtonChord1Buttons</c> and <c>nextButtonChord2Buttons</c>.</summary>
public sealed record PadChordAction(string Does, KeyPlaces Places, Enum Feature, ModKey Key)
{
    /// <summary>The settings file's names for the chords, in slot order.</summary>
    public IReadOnlyList<BoundKey> Chords { get; } = PadChords.SlotsOf(Key);

    /// <summary>The features of other entries sharing its binding: it works while any of them, or
    /// <see cref="Feature"/>, is on.</summary>
    public IReadOnlyList<Enum> AlsoFeatures { get; init; } = [];

    /// <summary>Whether it works now: its feature, or one sharing its binding, is on.</summary>
    public bool IsOn(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.IsOn(Feature) || AlsoFeatures.Any(settings.IsOn);
    }

    /// <summary>Whether two pad masks can't both work in one place as chords (#1188): they clash as the load's rule
    /// says (<see cref="KeyClashes.PadsClash"/>), or one holds every button of the other, since a held chord is taken
    /// whole and the wider one is then read as the narrower, or never reached.</summary>
    public static bool Overlaps(int first, int second) =>
        first != 0 && second != 0 &&
        (KeyClashes.PadsClash(first, second) || (first & second) == first || (first & second) == second);

    /// <summary>The action's own pad mask now, its hold and button together; 0 when it has none or is unbound.</summary>
    public int Pad(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (Key.Button is null)
        {
            return 0;
        }
        var hold = Key.Hold is null ? 0 : Key.Hold.From(settings);
        var button = Key.Button.From(settings);
        return button == 0 || (Key.Hold is not null && hold == 0) ? 0 : hold | button;
    }

    /// <summary>The action's own keyboard key now, for an action with no pad binding; 0 for none or a Ctrl key.
    /// </summary>
    public int KeyCode(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Key.Key is null || Key.WithCtrl ? 0 : Key.Key.From(settings);
    }

    /// <summary>The player's chords now, in slot order, 0 for an empty slot.</summary>
    public int[] Set(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return [.. Chords.Select(chord => chord.From(settings))];
    }

    /// <summary>"LB and Y, and LT and A"; null when none is set.</summary>
    public string? Said(ModSettings settings)
    {
        var said = Set(settings).Where(chord => chord != 0).Select(chord => BindingNames.SpokenButtons(chord)).ToList();
        return said.Count == 0 ? null : string.Join(", and ", said);
    }
}

/// <summary>The actions that take the player's pad chords (#1188), from the listed keys.</summary>
public static class PadChords
{
    /// <summary>How many chords of their own an action takes.</summary>
    public const int Slots = 2;

    /// <summary>The fewest buttons a chord holds: a single button is the game's, or a single-button row's (#1166).
    /// </summary>
    public const int FewestButtons = 2;

    /// <summary>One action for each listed key that works with a pad binding of its own or a key without Ctrl, in
    /// registration order; hidden and fixed keys have none. Entries sharing a binding are one action, working in all
    /// their places.</summary>
    public static IReadOnlyList<PadChordAction> Of(IEnumerable<KeyEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        List<PadChordAction> found = [];
        foreach (var entry in entries)
        {
            var key = entry.Key;
            // A second key's own entry (#2407) is no action of its own: the F-key's takes the chords.
            if (key.Hidden || key.Fixed is not null || (key.Button is null && (key.Key is null || key.WithCtrl ||
                    key.IsSecondKey)))
            {
                continue;
            }
            var path = Path(Identity(key));
            var at = found.FindIndex(action => Path(Identity(action.Key)) == path);
            if (at < 0)
            {
                found.Add(new(key.Does, entry.Places, entry.Feature, key));
            }
            else
            {
                found[at] = found[at] with
                {
                    Places = found[at].Places | entry.Places,
                    AlsoFeatures = [.. found[at].AlsoFeatures, entry.Feature],
                };
            }
        }
        return found;
    }

    /// <summary>Whether <paramref name="mask"/> has enough buttons to be a chord.</summary>
    public static bool IsChord(int mask) => BitOperations.PopCount((uint)mask) >= FewestButtons;

    // Named after the binding that names the action, whole, so two actions never share one: "nextButtonChord1Buttons".
    internal static IReadOnlyList<BoundKey> SlotsOf(ModKey key)
    {
        var identity = Identity(key);
        return
        [
            .. Enumerable.Range(1, Slots).Select(slot => new BoundKey(identity.Group, $"{identity.Name}Chord{slot}Buttons", 0)),
        ];
    }

    // The binding that names the action: its pad button, else its key.
    private static BoundKey Identity(ModKey key) => key.Button ?? key.Key!;

    private static string Path(BoundKey binding) => $"{binding.Group}.{binding.Name}";
}
