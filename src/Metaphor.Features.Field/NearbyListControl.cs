using System.Globalization;

namespace Metaphor.Features.Field;

/// <summary>The nearby list's answers (#181, #697, #687, #724): the whole list, a step on or back, the category keys and
/// the dev-mode identify key, each as the line to speak. It keeps the list's category and the thing last stepped to,
/// which
/// the guide key starts the beacon toward while the step is remembered. <see cref="FieldControls"/> takes the reads and
/// speaks the lines.</summary>
internal sealed class NearbyListControl
{
    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly NamesTable names;
    private readonly Func<FieldFeature, bool> isOn;
    private readonly Func<long> milliseconds;
    private readonly Func<double> radius;
    private readonly Action<string>? log;
    private readonly RoutePings? routePings;
    private readonly GateWaits? gates;
    private NearbyCategory category = NearbyCategory.Everything;
    private int position = -1;
    private long steppedAt;
    private BeaconTarget? current;

    /// <summary>The list over what <paramref name="field"/> reads, named by <paramref name="names"/>, within
    /// <paramref name="radius"/> game units read on each use (#931), with the height and compass words while
    /// <paramref name="isOn"/> says so. Each place stepped to is focused on <paramref name="routePings"/> (#831), and
    /// its row ends with what <paramref name="gates"/> says it waits for (#2223).
    /// </summary>
    public NearbyListControl(
        IFieldReads field, NamesTable names, Func<FieldFeature, bool> isOn, Func<long> milliseconds,
        Func<double> radius, Action<string>? log, RoutePings? routePings, GateWaits? gates = null)
    {
        this.gates = gates;
        this.field = field;
        this.names = names;
        this.isOn = isOn;
        this.milliseconds = milliseconds;
        this.radius = radius;
        this.log = log;
        this.routePings = routePings;
    }

    /// <summary>The category the list shows.</summary>
    public NearbyCategory Category
    {
        get
        {
            lock (gate)
            {
                return Current();
            }
        }
    }

    /// <summary>The whole area's doors and exits (#2525), read for <see cref="NearbyCategory.Places"/>, which is there only
    /// while <see cref="FieldFeature.NearbyPlaces"/> is on; no such category when null.</summary>
    public Func<AreaPlaces?>? Places { get; set; }

    private bool PlacesOn => Places is not null && isOn(FieldFeature.NearbyPlaces);

    // Under the gate: the category, Everything once the one it was on is turned off.
    private NearbyCategory Current() =>
        category == NearbyCategory.Places && !PlacesOn ? NearbyCategory.Everything : category;

    /// <summary>The field as read, named by the names table.</summary>
    public FieldView? ReadNamed() => field.Read() is { } view ? names.Apply(view) : null;

    /// <summary>The field and the list of <paramref name="shown"/> as read now, with what a row says after its name; null
    /// when the field can't be read.</summary>
    public (FieldView View, IReadOnlyList<NearbyThing> Things, Func<NearbyThing, string?> Words)? Read(NearbyCategory shown)
    {
        if (shown == NearbyCategory.Places)
        {
            return Places?.Invoke() is { } places
                ? (places.View, Nearby.AllWithin(places.View, radius: double.PositiveInfinity), places.Words)
                : null;
        }
        return ReadNamed() is { } view ? (view, Things(view, shown), Spoken(view)) : null;
    }

    /// <summary>The list of <paramref name="shown"/> within the radius setting, read on each use, without passers-by
    /// while <see cref="FieldFeature.HidePassersBy"/> is on (#1405). Everything leaves enemies out; they stay in
    /// Enemies (#2460, the maintainer's by-ear decision of 2026-12-21: in a dungeon they crowded the list).</summary>
    private IReadOnlyList<NearbyThing> Things(FieldView view, NearbyCategory shown) =>
        Nearby.List(Listed(Shown(view), shown), shown, radius());

    private static FieldView Listed(FieldView view, NearbyCategory shown) => shown == NearbyCategory.Everything
        ? view with { Units = [.. view.Units.Where(unit => unit.Says != NearbyKind.Enemy)] }
        : view;

    /// <summary>Who gives or takes a quest in a view (#2429, <see cref="QuestPeople"/>), read only while
    /// <see cref="FieldFeature.QuestPeople"/> is on; none when null.</summary>
    public Func<FieldView, Func<FieldUnit, QuestRole>?>? QuestRoles { get; set; }

    private FieldView Shown(FieldView view) => isOn(FieldFeature.HidePassersBy) ? PassersBy.Without(view) : view;

    // Read as the first row is said, so a category or guide press doesn't read who gives quests.
    private Func<NearbyThing, string?> Spoken(FieldView view)
    {
        Func<NearbyThing, string?>? roles = null;
        return thing => (roles ??= Roles(view))(thing);
    }

    // What a person's row says after their name (#2429): their quest role, or null.
    private Func<NearbyThing, string?> Roles(FieldView view)
    {
        if (QuestRoles is not { } roles || !isOn(FieldFeature.QuestPeople) || roles(Shown(view)) is not { } of)
        {
            return _ => null;
        }
        return thing => thing.Unit.Says == NearbyKind.Person ? QuestPeople.Words(of(thing.Unit)) : null;
    }

    /// <summary>The thing last stepped to, while the step is remembered
    /// (<see cref="FieldControls.StepMemoryMilliseconds"/>), or null.</summary>
    public BeaconTarget? Stepped()
    {
        lock (gate)
        {
            return position >= 0 && milliseconds() - steppedAt <= FieldControls.StepMemoryMilliseconds ? current : null;
        }
    }

    /// <summary>The thing <paramref name="picked"/> was, where it is now, or an answer with neither target nor text when it
    /// is taken, opened or defeated, or one not read while it isn't there, as the game may still be bringing it back
    /// (#2073). It is the unit of its kind with its object id, or for one without an
    /// id (enemies, pickups) one within <see cref="Beacon.ArrivalDistance"/> of where it was. One further from the player
    /// than the units are read counts as still there, and so does an exit that is no door (<see cref="AreaExits"/>), which
    /// no read holds.</summary>
    public ObjectiveAnswer Again(BeaconTarget picked)
    {
        ArgumentNullException.ThrowIfNull(picked);
        if (picked.Unit is { Kind: FieldKind.Examinable, Says: NearbyKind.Exit })
        {
            return new(picked, null);
        }
        if (ReadNamed() is not { } view)
        {
            return ObjectiveAnswer.NotRead;
        }
        var was = picked.Unit;
        double From(float x, float z) => Math.Sqrt(((x - was.X) * (double)(x - was.X)) + ((z - was.Z) * (double)(z - was.Z)));
        var now = view.Units
            .Where(unit => unit.Kind == was.Kind && unit.Id == was.Id &&
                (was.Id is not null || From(unit.X, unit.Z) <= Beacon.ArrivalDistance))
            .MinBy(unit => From(unit.X, unit.Z));
        if (now is null)
        {
            return From(view.X, view.Z) > Nearby.MaxRadius ? new(picked, null) : ObjectiveAnswer.NotRead;
        }
        return new(now.Taken || (now.Opened && !was.Opened) || now.Hp == 0 ? null
            : picked with { Unit = now with { Name = now.Name ?? was.Name }, DoorReachValue = view.DoorReachValue }, null);
    }

    /// <summary>The whole list in the category.</summary>
    public string Whole() => List(0);

    /// <summary>One thing on (<paramref name="by"/> 1) or back (-1) from the last step, or from the nearest (on) or the
    /// farthest (back) once the step is forgotten, wrapping.</summary>
    public string Step(int by) => List(by);

    /// <summary>Moves the list <paramref name="by"/> one category on or back, wrapping, forgets the step, and says the
    /// category and how many things it holds.</summary>
    public string Cycle(int by)
    {
        var count = Enum.GetValues<NearbyCategory>().Length - (PlacesOn ? 0 : 1);
        NearbyCategory now;
        lock (gate)
        {
            category = (NearbyCategory)((((int)Current() + by) % count + count) % count);
            position = -1;
            now = category;
        }
        var word = Nearby.CategoryWord(now);
        if (Read(now) is not var (_, things, _))
        {
            return word;
        }
        return things.Count == 0 ? None(now) : string.Create(CultureInfo.InvariantCulture, $"{word}, {things.Count}{Near(now)}");
    }

    // Places are the whole area's, not only what is near.
    private static string Near(NearbyCategory shown) => shown == NearbyCategory.Places ? "" : " nearby";

    private static string None(NearbyCategory shown) => shown == NearbyCategory.Everything
        ? "Nothing nearby"
        : $"{Nearby.CategoryWord(shown)}, none{Near(shown)}";

    /// <summary>Logs the nearest thing in the category for a names-table row (#687): the map, its object id, its list
    /// and spoken kind, its position and the kind fields read for it, as numbers; says its id. Dev mode only.
    /// </summary>
    public string Identify()
    {
        if (Read(Category) is not var (view, things, _))
        {
            log?.Invoke("identify unreadable");
            return "Can't read the field";
        }
        if (things is not [var nearest, ..])
        {
            return "Nothing nearby";
        }
        var unit = nearest.Unit;
        log?.Invoke(string.Create(CultureInfo.InvariantCulture,
            $"identify map={Number(view.MapId)} id={unit.Id ?? "?"} list={unit.Kind} kind={unit.Says} at=({unit.X:0.#},{unit.Y:0.#},{unit.Z:0.#}) {unit.Raw}"));
        var text = nearest.Text(clock: isOn(FieldFeature.ClockHours));
        return unit.Id is { } id ? $"Logged {id}, {text}" : $"Logged, no id, {text}";
    }

    // The whole list for by 0, else a step that way.
    private string List(int by)
    {
        var shown = Category;
        if (Read(shown) is not var (view, things, role))
        {
            log?.Invoke("nearby unreadable");
            return "Can't read the field";
        }
        Log(view, things);
        if (things.Count == 0)
        {
            return None(shown);
        }
        if (by == 0)
        {
            var heading = shown == NearbyCategory.Everything ? "" : Nearby.CategoryWord(shown) + ", ";
            var height = isOn(FieldFeature.NearbyHeight);
            var compass = isOn(FieldFeature.Compass);
            var clock = isOn(FieldFeature.ClockHours);
            return string.Create(CultureInfo.InvariantCulture, $"{heading}{things.Count}{Near(shown)}. ") +
                string.Join(". ", things.Select(thing => thing.Text(height, compass, role(thing), clock)));
        }
        int at;
        lock (gate)
        {
            var now = milliseconds();
            var fresh = position < 0 || now - steppedAt > FieldControls.StepMemoryMilliseconds;
            steppedAt = now;
            position = fresh
                ? (by > 0 ? 0 : things.Count - 1)
                : ((position + by) % things.Count + things.Count) % things.Count;
            at = position;
            current = new BeaconTarget(things[at].Unit, view.DoorReachValue);
        }
        routePings?.Focus(things[at].Unit);
        var text = things[at].Text(
            isOn(FieldFeature.NearbyHeight), isOn(FieldFeature.Compass), role(things[at]), isOn(FieldFeature.ClockHours));
        var row = string.Create(CultureInfo.InvariantCulture, $"{at + 1} of {things.Count}. {text}");
        return gates?.For(view, things[at].Unit) is { } waits ? $"{row}. {waits}" : row;
    }

    private void Log(FieldView view, IReadOnlyList<NearbyThing> things)
    {
        if (log is null)
        {
            return;
        }
        var counts = string.Join(',', Enum.GetValues<FieldKind>()
            .Select(kind => string.Create(CultureInfo.InvariantCulture, $"{kind}:{view.Units.Count(unit => unit.Kind == kind)}")));
        log(string.Create(CultureInfo.InvariantCulture,
            $"nearby player=({view.X:0.#},{view.Y:0.#},{view.Z:0.#}) heading={view.Heading:0.###} camera={view.CameraHeading?.ToString("0.###", CultureInfo.InvariantCulture) ?? "?"} pitch={view.CameraPitch?.ToString("0.###", CultureInfo.InvariantCulture) ?? "?"} map={Number(view.MapId)} doorValue={Number(view.DoorReachValue)} units={counts}"));
        foreach (var thing in things)
        {
            var unit = thing.Unit;
            log(string.Create(CultureInfo.InvariantCulture,
                $"nearby kind={unit.Kind} at=({unit.X:0.#},{unit.Y:0.#},{unit.Z:0.#}) distance={thing.Distance:0.#} bearing={thing.Bearing:0.###} reach={thing.InReach} named={unit.Name is not null} id={unit.Id ?? "?"} {unit.Raw}"));
        }
    }

    internal static string Number(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "?";
}
