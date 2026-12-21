using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The collectables' keys (#2171), in the settings file's <c>keys.field</c>. Buttons are bits of the game's
/// 16-bit pad mask; keys are Windows virtual-key codes.</summary>
/// <param name="GuideKey">The key that guides to the nearest unopened chest or untaken pickup of the area.</param>
/// <param name="ListKey">The key that says them all.</param>
/// <param name="GuideButtons">The pad chord for <paramref name="GuideKey"/>, or 0 for none.</param>
/// <param name="ListButtons">The pad chord for <paramref name="ListKey"/>, or 0 for none.</param>
public sealed record CollectableBindings(int GuideKey, int ListKey, int GuideButtons, int ListButtons)
{
    /// <summary>F4 (<c>0x73</c>) to guide and F10 (<c>0x79</c>) to list; RB with B (<c>0x2000</c>) and RB with L3
    /// (<c>0x0002</c>) on the pad. The mod's own choices (#2171): the game's default keyboard map gives no action F4 or
    /// F10 (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md, game build 548ddc95…, Steam build 18330018; the
    /// game's window procedure returns before DefWindowProcW for F10, so no window menu opens:
    /// docs/findings/window-proc-typed-text.md), and the digit 0 is the game's Reset Camera. Under RB the sonar and the
    /// area overview use X and Y and the scan R3; B and L3 were free. RB is held back in free roam and the face button
    /// or stick click is hidden while the chord is held.</summary>
    public static CollectableBindings Default { get; } = new(0x73, 0x79, OverviewBindings.Layer | 0x2000, OverviewBindings.Layer | 0x0002);

    /// <summary>The bindings the settings file's <c>keys.field</c> object names, each missing or unusable one the
    /// default.</summary>
    public static CollectableBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(
            settings.Binding("field", "collectablesGuideKey", Default.GuideKey),
            settings.Binding("field", "collectablesListKey", Default.ListKey),
            settings.Binding("field", "collectablesGuideButtons", Default.GuideButtons),
            settings.Binding("field", "collectablesListButtons", Default.ListButtons))
        {
            GuideSecondKey = settings.Binding("field", "collectablesGuideSecondKey", Default.GuideSecondKey),
            ListSecondKey = settings.Binding("field", "collectablesListSecondKey", Default.ListSecondKey),
        };
    }

    /// <summary>The guide key's second binding (#2407, <see cref="SecondKey"/>): comma.</summary>
    public int GuideSecondKey { get; init; } = SecondKey.Comma;

    /// <summary>The list key's second binding (#2407): 5, free in the field.</summary>
    public int ListSecondKey { get; init; } = SecondKey.Five;
}

/// <summary>The chests and items keys (#2171), testing: in free roam, the list key says every unopened chest and untaken
/// pickup of the whole area (<see cref="Collectables.List"/>), and the guide key starts the guidance beep toward the
/// nearest (<see cref="Collectables.Target"/>); auto-walk's key then walks there, as for any guided thing. With none left
/// both say <see cref="Collectables.NoneText"/>. Each key, or its chord's face button, is kept from the game.</summary>
[FeatureSetting<FieldFeature>(FieldFeature.Collectables)]
public sealed class CollectablesControl : IInputControls
{
    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly Func<FieldView, FieldView> names;
    private readonly IAnnouncer announcer;
    private readonly Func<FieldFeature, bool> isOn;
    private readonly Func<CollectableBindings> bindings;
    private readonly Func<BeaconTarget, bool> guideTo;
    private readonly FreeRoamGate roam;
    private readonly KeyPress guidePad = new();
    private readonly KeyPress listPad = new();
    private bool guideHeld;
    private bool listHeld;

    /// <summary>The keys of <paramref name="bindings"/> that read <paramref name="field"/>, name it by
    /// <paramref name="names"/>, start guidance with <paramref name="guideTo"/> (false when guidance is off) and speak
    /// through <paramref name="announcer"/>, while <paramref name="isOn"/> says <see cref="FieldFeature.Collectables"/>
    /// is on; it also says whether passers-by are left out (<see cref="FieldFeature.HidePassersBy"/>).</summary>
    public CollectablesControl(
        IFieldReads field, Func<FieldView, FieldView> names, IAnnouncer announcer, Func<FieldFeature, bool> isOn,
        Func<CollectableBindings> bindings, Func<BeaconTarget, bool> guideTo)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(isOn);
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(guideTo);
        this.field = field;
        this.names = names;
        this.announcer = announcer;
        this.isOn = isOn;
        this.bindings = bindings;
        this.guideTo = guideTo;
        roam = new FreeRoamGate(field);
    }

    /// <summary>Takes one read of the pad: a press of either chord in free roam does its job, and the chord's face button
    /// is hidden while held.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var b = bindings();
        var open = isOn(FieldFeature.Collectables) && (b.GuideButtons != 0 || b.ListButtons != 0) && roam.Open();
        var guide = open && b.GuideButtons != 0 && KeyPress.HoldsChord(buttons, b.GuideButtons);
        var list = open && b.ListButtons != 0 && KeyPress.HoldsChord(buttons, b.ListButtons);
        bool doGuide;
        bool doList;
        lock (gate)
        {
            doGuide = guidePad.Update(pad, guide);
            doList = listPad.Update(pad, list);
        }
        Act(doGuide, doList);
        var hidden = (guide ? b.GuideButtons : 0) | (list ? b.ListButtons : 0);
        return buttons & ~(hidden & ~ShoulderTaps.Shoulders);
    }

    /// <summary>Takes one read of the keys: a press of either key in free roam does its job, and the key is hidden.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var b = bindings();
        var guideKey = SecondKey.Of(keys, b.GuideKey, b.GuideSecondKey);
        var listKey = SecondKey.Of(keys, b.ListKey, b.ListSecondKey);
        var guide = guideKey != 0 && keys.Contains(guideKey);
        var list = listKey != 0 && keys.Contains(listKey);
        bool doGuide;
        bool doList;
        lock (gate)
        {
            doGuide = guide && !guideHeld;
            doList = list && !listHeld;
            guideHeld = guide;
            listHeld = list;
        }
        if (!(guide || list) || !isOn(FieldFeature.Collectables) || !roam.Open())
        {
            return keys;
        }
        Act(doGuide, doList);
        return [.. keys.Where(k => !(guide && k == guideKey) && !(list && k == listKey))];
    }

    /// <summary>What the list key says now, or that the area can't be read.</summary>
    public string List() => Read(view => Collectables.List(view, isOn(FieldFeature.ClockHours)))!;

    /// <summary>Starts guidance toward the nearest unopened chest or untaken pickup and returns the line to say instead,
    /// or null when the beacon says "Guiding to" itself.</summary>
    public string? Guide() => Read(view =>
    {
        var left = Collectables.Left(view);
        if (left.Count == 0)
        {
            return Collectables.NoneText;
        }
        if (Collectables.Target(view) is not { } target)
        {
            return $"Already next to {left[0].Unit.Spoken}";
        }
        return guideTo(new BeaconTarget(target.Unit, view.DoorReachValue)) ? null : AutoWalk.GuidanceOffText;
    });

    private void Act(bool guide, bool list)
    {
        if (guide)
        {
            if (Guide() is { } line)
            {
                announcer.Announce(new Announcement(line, Interrupt: true));
            }
        }
        else if (list)
        {
            announcer.Announce(new Announcement(List(), Interrupt: true));
        }
    }

    private string? Read(Func<FieldView, string?> line)
    {
        if (field.Read() is not { } read)
        {
            return "Area not read.";
        }
        var view = names(read);
        return line(isOn(FieldFeature.HidePassersBy) ? PassersBy.Without(view) : view);
    }
}
