using Metaphor.Core.Announcements;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The area overview's keys (#2169), in the settings file's <c>keys.field</c>. Buttons are bits of the game's
/// 16-bit pad mask; keys are Windows virtual-key codes.</summary>
/// <param name="Key">The key that says the overview.</param>
/// <param name="DetailsKey">The field's "tell me more" key (<see cref="FieldMoreKey"/>, #1037): the area's description,
/// then the doors and exits one by one.</param>
/// <param name="Buttons">The pad chord for <paramref name="Key"/>, or 0 for none.</param>
/// <param name="DetailsButtons">The pad chord for <paramref name="DetailsKey"/>, or 0 for none.</param>
public sealed record OverviewBindings(int Key, int DetailsKey, int Buttons, int DetailsButtons)
{
    /// <summary>The RB layer's button, held back in free roam (<see cref="FieldShoulderHold"/>) and never hidden.</summary>
    public const int Layer = 0x0800;

    /// <summary>6 (<c>0x36</c>) for the overview and F3 (<c>0x72</c>) for its details, as the menus' and dialogue's
    /// details key; RB with Y (<c>0x1000</c>) and RB with X (<c>0x8000</c>) on the pad. The mod's own choices (#2169):
    /// every letter the game's default map leaves free (O, P, U, Y and Z, by the table below) is the mod's already
    /// (<see cref="FieldBindings"/>, <see cref="StickBindings"/>, <see cref="SonarBindings"/>), and the game's default
    /// keyboard map gives no action 6 or F3 (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md, game build
    /// 548ddc95…, Steam build 18330018; action 94 is missing from it, so that it isn't either is [NEEDS VERIFICATION]).
    /// Under RB the D-pad, View, Menu and R3 are the mod's, A is left alone (a slipped chord should not confirm), and Y
    /// and X were free; the masks are docs/raw-sources/pad-and-keyboard-state-2026-11-16.md's. RB is held back in free
    /// roam and the face button is hidden while the chord is held, so the game sees neither.</summary>
    public static OverviewBindings Default { get; } = new(0x36, 0x72, Layer | 0x1000, Layer | 0x8000);

    /// <summary>The bindings the settings file's <c>keys.field</c> object names, each missing or unusable one the
    /// default.</summary>
    public static OverviewBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(
            settings.Binding("field", "overviewKey", Default.Key),
            settings.Binding("field", "overviewDetailsKey", Default.DetailsKey),
            settings.Binding("field", "overviewButtons", Default.Buttons),
            settings.Binding("field", "overviewDetailsButtons", Default.DetailsButtons))
        {
            DetailsSecondKey = settings.Binding("field", "overviewDetailsSecondKey", Default.DetailsSecondKey),
        };
    }

    /// <summary>The details key's second binding (#2407, <see cref="SecondKey"/>): period.</summary>
    public int DetailsSecondKey { get; init; } = SecondKey.Period;
}

/// <summary>The area overview key (#2169), on by default since the door list passed by ear on 2026-12-30 (#2526): in free roam, a press says a short overview of the whole map
/// (<see cref="AreaOverview.Summary"/>), and the key, or its chord's face button, is kept from the game. The doors and
/// exits one by one (<see cref="Details"/>) are said by the field's "tell me more" key (<see cref="FieldMoreKey"/>,
/// #1037) after the area's description.</summary>
[FeatureSetting<FieldFeature>(FieldFeature.AreaOverview)]
public sealed class AreaOverviewControl : IInputControls
{
    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly Func<FieldView, FieldView> names;
    private readonly IAnnouncer announcer;
    private readonly Func<FieldFeature, bool> isOn;
    private readonly Func<bool> openedKnown;
    private readonly Func<OverviewBindings> bindings;
    private readonly VisitedExits visited;
    private readonly FreeRoamGate roam;
    private readonly KeyPress summaryPad = new();
    private bool summaryHeld;

    /// <summary>The keys of <paramref name="bindings"/> that read <paramref name="field"/>, name it by
    /// <paramref name="names"/>, mark doors gone through from <paramref name="visited"/> and speak through
    /// <paramref name="announcer"/>, while <paramref name="isOn"/> says <see cref="FieldFeature.AreaOverview"/> is on;
    /// it also says whether passers-by are left out (<see cref="FieldFeature.HidePassersBy"/>).
    /// <paramref name="openedKnown"/> says whether a chest's opened state is read (the opened-chests setting).</summary>
    public AreaOverviewControl(
        IFieldReads field, Func<FieldView, FieldView> names, IAnnouncer announcer, Func<FieldFeature, bool> isOn,
        Func<bool> openedKnown, Func<OverviewBindings> bindings, VisitedExits visited)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(isOn);
        ArgumentNullException.ThrowIfNull(openedKnown);
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(visited);
        this.field = field;
        this.names = names;
        this.announcer = announcer;
        this.isOn = isOn;
        this.openedKnown = openedKnown;
        this.bindings = bindings;
        this.visited = visited;
        roam = new FreeRoamGate(field);
    }

    /// <summary>Adds the overview's keys on <paramref name="keys"/> to <paramref name="context"/>, over
    /// <paramref name="field"/> named by <paramref name="names"/>, with the doors gone through kept in the config
    /// folder (<see cref="VisitedExits"/>) and marked as the player goes (<see cref="ExitVisits"/>), only while
    /// <see cref="KeepsVisits"/>. <paramref name="shopSpots"/> gives a map's people-table spots, for its shopkeepers
    /// (<see cref="FieldFeature.AreaOverviewShops"/>), and <paramref name="exits"/> the exits that aren't doors.</summary>
    public static AreaOverviewControl AddTo(
        FeatureContext context, IFieldReads field, NamesTable names, Func<OverviewBindings> keys,
        Func<int, IReadOnlyList<PersonPlacement>> shopSpots, AreaExits exits)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(names);
        var settings = context.Settings;
        var log = context.Log;
        var visited = VisitedExits.Load(context.ConfigFolder, problem => log?.FieldRead(problem));
        var control = new AreaOverviewControl(
            field, names.Apply, context.Output(FieldFeature.AreaOverview).Now, feature => settings.Current.IsOn(feature),
            () => settings.Current.IsOn(ExamineFeature.OpenedChests), keys, visited)
        {
            Visits = new ExitVisits(
                field, visited, () => KeepsVisits(feature => settings.Current.IsOn(feature)), context.Clock,
                log is null ? null : log.FieldRead, names.Apply)
            {
                Exits = exits,
            },
            ShopSpots = shopSpots,
            Exits = exits,
        };
        context.AddControls(control);
        return control;
    }

    /// <summary>Whether the doors gone through are marked: while the overview or the nearby list's places (#2525) say them.
    /// </summary>
    public static bool KeepsVisits(Func<FieldFeature, bool> isOn)
    {
        ArgumentNullException.ThrowIfNull(isOn);
        return isOn(FieldFeature.AreaOverview) || isOn(FieldFeature.NearbyPlaces);
    }

    /// <summary>What marks the doors gone through, polled on each read of the keys; none when null.</summary>
    public ExitVisits? Visits { get; init; }

    /// <summary>A map's people-table spots, read for its shopkeepers only while
    /// <see cref="FieldFeature.AreaOverviewShops"/> is on (<see cref="AreaShopkeepers"/>); none when null.</summary>
    public Func<int, IReadOnlyList<PersonPlacement>>? ShopSpots { get; init; }

    /// <summary>The area's exits that aren't doors (#2526), counted and listed with the doors; none when null.</summary>
    public AreaExits? Exits { get; init; }

    /// <summary>The kind of shop a door of a map leads to (#2526, <see cref="ShopKinds"/>), said in the door list; none when
    /// null.</summary>
    public Func<int, FieldUnit, string?>? ShopKind { get; set; }

    /// <summary>Who gives or takes a quest in a view (#2429, <see cref="QuestPeople"/>), read only while
    /// <see cref="FieldFeature.QuestPeople"/> is on; none when null.</summary>
    public Func<FieldView, Func<FieldUnit, QuestRole>?>? QuestRoles { get; set; }

    /// <summary>Takes one read of the pad: a press of the chord in free roam says the overview, and the chord's face
    /// button is hidden while held.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var chord = bindings().Buttons;
        var held = chord != 0 && isOn(FieldFeature.AreaOverview) && KeyPress.HoldsChord(buttons, chord) && roam.Open();
        bool say;
        lock (gate)
        {
            say = summaryPad.Update(pad, held);
        }
        Say(say);
        return held ? buttons & ~(chord & ~OverviewBindings.Layer) : buttons;
    }

    /// <summary>Takes one read of the keys: polls <see cref="Visits"/>, then a press of the key in free roam says the
    /// overview, and the key is hidden.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        Visits?.Poll();
        var key = bindings().Key;
        var held = key != 0 && keys.Contains(key);
        bool say;
        lock (gate)
        {
            say = held && !summaryHeld;
            summaryHeld = held;
        }
        if (!held || !isOn(FieldFeature.AreaOverview) || !roam.Open())
        {
            return keys;
        }
        Say(say);
        return [.. keys.Where(k => k != key)];
    }

    /// <summary>What the overview key says now, or that the area can't be read.</summary>
    public string Summary() => Read(view =>
        AreaOverview.Summary(view, Visited(view), openedKnown(), Shopkeepers(view), Quests(view)));

    /// <summary>The doors and exits one by one, as the field's "tell me more" key says them after the area
    /// (<see cref="FieldMoreKey"/>), or that the area can't be read.</summary>
    public string Details() => Read(view => AreaOverview.Details(
        view, Visited(view), isOn(FieldFeature.ClockHours), Kinds(view)));

    /// <summary>The whole area's doors and exits with their words, for the nearby list (#2525); null when the area can't be
    /// read.</summary>
    public AreaPlaces? Places()
    {
        if (Whole() is not { } view)
        {
            return null;
        }
        var (kind, seen) = (Kinds(view), Visited(view));
        return new(
            view with { Units = [.. view.Units.Where(ExitVisits.IsDoor)] },
            thing => (kind?.Invoke(thing.Unit) is { } shop ? shop + ", " : "") +
                (AreaOverview.IsVisited(view, thing, seen) ? "visited" : "not visited"));
    }

    private Func<FieldUnit, string?>? Kinds(FieldView view) =>
        ShopKind is { } kind && (view.MapId ?? field.MapId()) is { } map ? unit => kind(map, unit) : null;

    private void Say(bool summary)
    {
        if (summary)
        {
            announcer.Announce(new Announcement(Summary(), Interrupt: true));
        }
    }

    private string Read(Func<FieldView, string> line)
    {
        if (Whole() is not { } view)
        {
            return "Area not read.";
        }
        return line(isOn(FieldFeature.HidePassersBy) ? PassersBy.Without(view) : view);
    }

    // The whole area, not the 60 steps a poll reads (#2526), named and with its exits.
    private FieldView? Whole()
    {
        if (field.ReadArea() is not { } read)
        {
            return null;
        }
        var view = names(read);
        return Exits?.With(view) ?? view;
    }

    private Func<FieldUnit, bool>? Shopkeepers(FieldView view) =>
        ShopSpots is { } spots && isOn(FieldFeature.AreaOverviewShops) && (view.MapId ?? field.MapId()) is { } map
            ? AreaShopkeepers.Of(spots(map), view.Units)
            : null;

    private Func<FieldUnit, QuestRole>? Quests(FieldView view) =>
        QuestRoles is { } roles && isOn(FieldFeature.QuestPeople) ? roles(view) : null;

    private Func<FieldUnit, bool> Visited(FieldView view) =>
        (view.MapId ?? field.MapId()) is { } map ? unit => visited.Visited(map, unit.X, unit.Z) : _ => false;
}
