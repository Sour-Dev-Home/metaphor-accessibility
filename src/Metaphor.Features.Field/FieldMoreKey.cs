using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;
using Metaphor.Core.Input;

namespace Metaphor.Features.Field;

/// <summary>The field's "tell me more" key (#1037, the maintainer's decision of 2026-12-19): F3, the details key of the
/// menus and dialogue, or RB with X (<see cref="OverviewBindings.DetailsKey"/>, <see
/// cref="OverviewBindings.DetailsButtons"/>). In free roam a press says the area's description (<see
/// cref="AreaDescriptionControl.Line"/>) while <see cref="FieldFeature.AreaDescription"/> is on, then its doors and
/// exits (<see cref="AreaOverviewControl.Details"/>) while <see cref="FieldFeature.AreaOverview"/> (testing) is, and
/// the key, or the chord's face button, is kept from the game. With <see cref="FieldFeature.AreaDescription"/> off, or
/// out of free roam, it reaches the game. The pad keeps RB with X: R3 alone, the details button in dialogue and menus,
/// is the game's Reset Camera in the field, which the tilt warning tells the player to press (<see
/// cref="TiltWarning"/>, #828).
/// <para>One key whose line falls back through what is in front of the player is Unseen Desire's describe key, Y: the
/// Persona 5 Royal accessibility mod by Haru (<c>AquaRose7/unseen-desire</c>, GPL-3.0, commit
/// <c>a849efc9baa7fd12f665f66d782ebe139b64c199</c>, <c>p5r.accessibility/Components/Describe/Describers.cs</c>,
/// <c>DescribeKeys.Speak</c>; docs/raw-sources/unseen-desire-look-keys-2026-12-19.md). The idea only; no code or text is
/// copied.</para></summary>
[FeatureSetting<FieldFeature>(FieldFeature.AreaDescription, FieldFeature.AreaOverview)]
public sealed class FieldMoreKey : IInputControls
{
    private readonly Lock gate = new();
    private readonly IAnnouncer announcer;
    private readonly Func<FieldFeature, bool> isOn;
    private readonly Func<OverviewBindings> bindings;
    private readonly Func<string> area;
    private readonly Func<string> doors;
    private readonly FreeRoamGate roam;
    private readonly KeyPress padPress = new();
    private bool keyHeld;

    /// <summary>The key of <paramref name="bindings"/> that says <paramref name="area"/>'s line, then
    /// <paramref name="doors"/>', through <paramref name="announcer"/>, each while <paramref name="isOn"/> says its
    /// setting is, in <paramref name="field"/>'s free roam.</summary>
    public FieldMoreKey(
        IFieldReads field, IAnnouncer announcer, Func<FieldFeature, bool> isOn, Func<OverviewBindings> bindings,
        Func<string> area, Func<string> doors)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(isOn);
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(doors);
        this.announcer = announcer;
        this.isOn = isOn;
        this.bindings = bindings;
        this.area = area;
        this.doors = doors;
        roam = new FreeRoamGate(field);
    }

    /// <summary>Takes one read of the pad: a press of the chord in free roam says the lines, and the chord's last
    /// button is hidden while held; the RB layer never is.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var chord = bindings().DetailsButtons;
        var held = chord != 0 && KeyPress.HoldsChord(buttons, chord) && Works() && roam.Open();
        bool pressed;
        lock (gate)
        {
            pressed = padPress.Update(pad, held);
        }
        if (pressed)
        {
            Say();
        }
        return held ? buttons & ~(chord & ~OverviewBindings.Layer) : buttons;
    }

    /// <summary>Takes one read of the keys: a press of the key in free roam says the lines, and the key is hidden.
    /// </summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var live = bindings();
        var key = SecondKey.Of(keys, live.DetailsKey, live.DetailsSecondKey);
        var held = key != 0 && keys.Contains(key);
        bool pressed;
        lock (gate)
        {
            pressed = held && !keyHeld;
            keyHeld = held;
        }
        if (!held || !Works() || !roam.Open())
        {
            return keys;
        }
        if (pressed)
        {
            Say();
        }
        return [.. keys.Where(k => k != key)];
    }

    // The key's list entry is behind areaDescription (FieldKeys), so the key is too: a key the help and the clash check
    // leave out never acts.
    private bool Works() => isOn(FieldFeature.AreaDescription);

    // The area first, cutting what was being said; the doors after it.
    private void Say()
    {
        var first = true;
        foreach (var line in Lines())
        {
            announcer.Announce(new Announcement(line, Interrupt: first));
            first = false;
        }
    }

    private IEnumerable<string> Lines()
    {
        yield return area();
        if (isOn(FieldFeature.AreaOverview))
        {
            yield return doors();
        }
    }
}
