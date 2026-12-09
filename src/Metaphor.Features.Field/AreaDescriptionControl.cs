using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The area description key (#698): in free roam, a press says the current map's hand-written description
/// (<see cref="AreaDescriptions"/>), or the place's name when the map has none, and the key is kept from the game. The
/// idea comes from Arcana, the Persona 3 Reload accessibility mod (<c>ChipsAhoiMcCoy/arcana</c>, Zlib, <c>main</c> at
/// <c>ed3b005f86b1cde27e30ab299ae91af3d974c988</c>, release v0.5.0 at <c>eae8dbd</c>, the README's "Points of
/// interest" and the area descriptions it ships); no text or code is copied.</summary>
[FeatureSetting<FieldFeature>(FieldFeature.AreaDescription)]
public sealed class AreaDescriptionControl : IInputControls
{
    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly IAnnouncer announcer;
    private readonly Func<FieldFeature, bool> isOn;
    private readonly Func<int> key;
    private readonly AreaDescriptions descriptions;
    private readonly Func<int?, string?> placeName;
    private readonly FreeRoamGate roam;
    private readonly KeyPress padPress = new();
    private bool keyHeld;

    /// <summary>A key, <paramref name="key"/>, that reads <paramref name="field"/>'s map id, says its description from
    /// <paramref name="descriptions"/> or else <paramref name="placeName"/>'s name for it through
    /// <paramref name="announcer"/>, while <paramref name="isOn"/> says <see cref="FieldFeature.AreaDescription"/> is
    /// on.</summary>
    public AreaDescriptionControl(
        IFieldReads field, IAnnouncer announcer, Func<FieldFeature, bool> isOn, Func<int> key,
        AreaDescriptions descriptions, Func<int?, string?> placeName)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(isOn);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(descriptions);
        ArgumentNullException.ThrowIfNull(placeName);
        this.field = field;
        this.announcer = announcer;
        this.isOn = isOn;
        this.key = key;
        this.descriptions = descriptions;
        this.placeName = placeName;
        roam = new FreeRoamGate(field);
    }

    /// <summary>The pad chord (#1787): <see cref="Hold"/>'s buttons held, then <see cref="Button"/>'s, each read on every
    /// read and 0 for none. None when omitted.</summary>
    public Func<int> Hold { get; init; } = () => 0;

    /// <summary>The chord's last button, hidden from the game while the chord is held in free roam.</summary>
    public Func<int> Button { get; init; } = () => 0;

    /// <summary>Takes one read of the pad: a press of the chord in free roam says the area, as the key does, and its
    /// last button is hidden while held.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        var hold = Hold();
        var button = Button();
        if (!made || hold == 0 || button == 0)
        {
            return buttons;
        }
        var held = KeyPress.HoldsChord(buttons, hold | button) && isOn(FieldFeature.AreaDescription) && roam.Open();
        bool pressed;
        lock (gate)
        {
            pressed = padPress.Update(pad, held);
        }
        if (pressed)
        {
            announcer.Announce(new Announcement(Line(), Interrupt: true));
        }
        return held ? buttons & ~button : buttons;
    }

    /// <summary>Takes one read of the keys: a press of the key in free roam says the area and is hidden.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var bound = key();
        var held = bound != 0 && keys.Contains(bound);
        bool pressed;
        lock (gate)
        {
            pressed = held && !keyHeld;
            keyHeld = held;
        }
        if (!held || !isOn(FieldFeature.AreaDescription) || !roam.Open())
        {
            return keys;
        }
        if (pressed)
        {
            announcer.Announce(new Announcement(Line(), Interrupt: true));
        }
        return [.. keys.Where(k => k != bound)];
    }

    /// <summary>What the key says now: the description, else the place's name, else that the place isn't known.
    /// </summary>
    public string Line()
    {
        var map = field.MapId();
        return (map is { } id ? descriptions.Of(id) : null) ?? placeName(map) ?? "Place not known yet";
    }
}
