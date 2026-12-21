using Metaphor.Core.Input;

namespace Metaphor.Core.Settings;

/// <summary>Where a mod key works (#868): the help key says the keys of every place the player is in now.</summary>
[Flags]
public enum KeyPlaces
{
    /// <summary>Nowhere yet.</summary>
    None = 0,

    /// <summary>On every screen.</summary>
    Anywhere = 1,

    /// <summary>While a dialogue line or choice is up.</summary>
    Dialogue = 2,

    /// <summary>In the game's menus.</summary>
    Menu = 4,

    /// <summary>In the field, free to walk.</summary>
    Field = 8,

    /// <summary>In a battle.</summary>
    Battle = 16,

    /// <summary>In the mod's settings menu (#754).</summary>
    SettingsMenu = 32,
}

/// <summary>One binding in the settings file's <c>keys</c> object (#661): <see cref="Name"/> in <see cref="Group"/>,
/// and its <see cref="Default"/> code, a virtual key or a pad mask by the name's ending
/// (<see cref="BindingNames.IsButtons"/>).</summary>
public sealed record BoundKey(string Group, string Name, int Default)
{
    /// <summary>The code <paramref name="settings"/> bind it to, 0 for none.</summary>
    public int From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.Binding(Group, Name, Default);
    }

    /// <summary>Whether it holds pad buttons rather than a key.</summary>
    public bool Buttons => BindingNames.IsButtons(Name);
}

/// <summary>A mod key as the help key says it (#868): what it <see cref="Does"/>, its keyboard <see cref="Key"/>
/// (with Ctrl held when <see cref="WithCtrl"/>), and on the pad <see cref="Button"/> alone or with
/// <see cref="Hold"/> held. A fixed key, such as the settings menu's arrows, is <see cref="Fixed"/> instead.</summary>
public sealed record ModKey(string Does, BoundKey? Key = null, BoundKey? Button = null, BoundKey? Hold = null)
{
    /// <summary>A key the player can't move, said as written.</summary>
    public string? Fixed { get; init; }

    /// <summary>A <see cref="Fixed"/> key as the keyboard's player alone presses it (#2074): "Up and Down".</summary>
    public string? FixedKeys { get; init; }

    /// <summary>A <see cref="Fixed"/> key as the pad's player alone presses it: "D-pad Up and Down".</summary>
    public string? FixedPad { get; init; }

    /// <summary>An action only someone changing the mod needs: the key list leaves it out (#2074).</summary>
    public bool ForDevelopers { get; init; }

    /// <summary>The key works with Ctrl held.</summary>
    public bool WithCtrl { get; init; }

    /// <summary>A key only dev mode acts on: listed so the bindings are all known, never said.</summary>
    public bool Hidden { get; init; }

    /// <summary>Its single pad <see cref="Button"/> can be changed in F2 (#1166: R3 for details, L3 for the battle
    /// status); every other pad binding is a chord and stays fixed there.</summary>
    public bool ButtonRebindable { get; init; }

    /// <summary>Its keyboard <see cref="Key"/> shares a game key that is live where it works by hold or tap
    /// (<see cref="Input.SharedKey"/>, #1739): a game key the game acts on as a tap is no clash, and the key is said
    /// as held ("hold 1").</summary>
    public bool HoldOrTap { get; init; }

    /// <summary>A second keyboard key for the same action, said before <see cref="Key"/>: "F3 or I" (#2319). It has an
    /// entry of its own, marked <see cref="SaidElsewhere"/>, which F2 rebinds.</summary>
    public BoundKey? KeySaidFirst { get; init; }

    /// <summary>The laptop-friendly second key of an F-key action (#2407, <see cref="Input.SecondKey"/>), said after
    /// the F-key: "F1 or slash". It has an entry of its own (<see cref="KeyEntry.WithSecondKeys"/>), which F2 rebinds
    /// and the clash checks read. Where <see cref="KeySaidFirst"/> is set, it is that key's second.</summary>
    public BoundKey? KeySecond { get; init; }

    /// <summary>A second key's own entry (<see cref="KeyEntry.WithSecondKeys"/>): the same action as its F-key's, so
    /// it takes no pad chords and no place of its own in the key list.</summary>
    public bool IsSecondKey { get; init; }

    /// <summary>Another entry says this one's key (<see cref="KeySaidFirst"/>), so the help key and the key lists leave
    /// it out (#2319); it is still bound, rebound and checked for clashes as listed.</summary>
    public bool SaidElsewhere { get; init; }

    /// <summary>"Repeat the last line: R, or X on the pad"; null when nothing is bound to it.</summary>
    public string? Said(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var keys = Keys(settings);
        return keys is null ? null : $"{Does}: {keys}";
    }

    /// <summary>The bindings alone, "R, or X on the pad"; null when nothing is bound.</summary>
    public string? Keys(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (Fixed is not null)
        {
            return Fixed;
        }
        var keyName = KeyboardName(settings);
        var buttonName = PadName(settings);
        return (keyName, buttonName) switch
        {
            (null, null) => null,
            ({ } k, null) => k,
            (null, { } b) => $"{b} on the pad",
            ({ } k, { } b) => $"{k}, or {b} on the pad",
        };
    }

    /// <summary>The binding for one device alone, as the device's player presses it: "F1" on the keyboard, "LT and RT
    /// with Y" on the pad; null when nothing is bound there or the device is unknown (<c>null</c>), so a line names no
    /// button it can't tell. A fixed key is said on the pad
    /// only by its <see cref="FixedPad"/> (#2065, #2066, #2074).</summary>
    public string? KeysOn(ModSettings settings, InputDevice? device)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return device switch
        {
            InputDevice.Keyboard => FixedKeys ?? Fixed ?? KeyboardName(settings),
            InputDevice.Controller => FixedPad ?? (Fixed is null ? PadName(settings) : null),
            _ => null,
        };
    }

    private string? KeyboardName(ModSettings settings)
    {
        var key = Key is null ? 0 : Key.From(settings);
        var own = key == 0 ? null : (HoldOrTap ? "hold " : "") + (WithCtrl ? "Control " : "") + BindingNames.SpokenKey(key);
        var first = KeySaidFirst is null ? 0 : KeySaidFirst.From(settings);
        var second = KeySecond is null ? 0 : KeySecond.From(settings);
        var other = second == 0 ? null : BindingNames.SpokenKey(second);
        string?[] names = KeySaidFirst is null
            ? [own, other]
            : [first == 0 || first == key ? null : BindingNames.SpokenKey(first), other, own];
        var said = names.OfType<string>().Distinct(StringComparer.Ordinal).ToList();
        return said.Count switch
        {
            0 => null,
            1 => said[0],
            _ => $"{string.Join(", ", said.SkipLast(1))} or {said[^1]}",
        };
    }

    private string? PadName(ModSettings settings)
    {
        var button = Button is null ? 0 : Button.From(settings);
        var hold = Hold is null ? 0 : Hold.From(settings);
        return button == 0 || (Hold is not null && hold == 0) ? null : BindingNames.SpokenChord(hold, button);
    }

    /// <summary>Every binding it reads.</summary>
    public IEnumerable<BoundKey> Bindings => new[] { Key, KeySaidFirst, KeySecond, Button, Hold }.OfType<BoundKey>();
}

/// <summary>A mod key and where it works, behind its feature's setting (#868): the help key says it only while
/// <see cref="Feature"/> is on and the player is in one of its <see cref="Places"/>.</summary>
public sealed record KeyEntry(KeyPlaces Places, Enum Feature, ModKey Key)
{
    /// <summary><paramref name="entries"/>, then one entry for each second key (<see cref="ModKey.KeySecond"/>).
    /// </summary>
    public static IReadOnlyList<KeyEntry> WithSecondKeys(params IReadOnlyList<KeyEntry> entries) =>
    [
        .. entries,
        .. entries.Where(entry => entry.Key.KeySecond is not null && entry.Key.KeySaidFirst is null)
            .Select(entry => entry with
            {
                Key = new ModKey($"{entry.Key.Does}, second key", entry.Key.KeySecond) { SaidElsewhere = true, IsSecondKey = true },
            }),
    ];
}
