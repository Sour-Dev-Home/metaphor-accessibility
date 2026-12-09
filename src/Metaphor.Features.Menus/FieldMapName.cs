using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>What the map name hook calls on <see cref="FieldMapName"/>: a port the recording decorates (#1872).
/// </summary>
public interface IFieldMapName
{
    /// <inheritdoc cref="FieldMapName.Shown"/>
    string? Shown(int id, string? placeName = null);
}

/// <summary>Speaks the field map's name strip (#586): when the strip is set to a place, the name the game composed for
/// that place, such as "region, area". The name is remembered by the place's id, so a strip set again without being
/// composed again says it too; a place whose name was never read says nothing. The name is said once per real area
/// change, as a queued <see cref="StatusLine"/> (#1485): not again for the place just said, nor for another place of
/// the same name. Safe to call from several threads.
/// </summary>
/// <remarks>On build 548ddc95 the strip (<c>field::map::Name</c>) stores the place's id, then composes its name from
/// three messages in code the mod can't read; the text comes from the composed result as far as a probe finds it, which
/// is not yet seen in play (docs/findings/travel-map-destination-text-static.md). Dev mode's probe only logs it
/// (#1788), so every build says the name "where am I" knows for the id instead
/// (docs/findings/field-map-strip-set-place-release-static.md).
/// </remarks>
[FeatureSetting<MenusFeature>(MenusFeature.PlaceNames, MenusFeature.FieldMapPlace)]
public sealed class FieldMapName : IFieldMapName
{
    /// <summary>The most places remembered; past it the names are forgotten and read again.</summary>
    public const int MaxPlaces = 512;

    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly IAnnouncer? place;
    private readonly Dictionary<int, string> names = [];
    private readonly Lock gate = new();
    private int? lastId;
    private string? lastName;

    /// <summary>A strip that says composed names through <paramref name="announcer"/>, and with no composed name the
    /// place's own name given to <see cref="Shown"/> through <paramref name="place"/>, when there is one (#586).</summary>
    public FieldMapName(IAnnouncer announcer, TextCleaner cleaner, IAnnouncer? place = null)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.place = place;
    }

    /// <summary>The game composed the name of place <paramref name="id"/>; <paramref name="text"/> is what was read from
    /// it, or null when nothing was.</summary>
    public void Composed(int id, string? text)
    {
        if (text is null || cleaner.Clean(text) is not { Length: > 0 } name)
        {
            return;
        }
        lock (gate)
        {
            if (names.Count >= MaxPlaces && !names.ContainsKey(id))
            {
                names.Clear();
            }
            names[id] = name;
        }
    }

    /// <summary>The strip was set to place <paramref name="id"/>, whose own name the mod knows as
    /// <paramref name="placeName"/> (null when unknown). Returns what was said, or null.</summary>
    public string? Shown(int id, string? placeName = null)
    {
        string? name;
        lock (gate)
        {
            name = names.GetValueOrDefault(id);
        }
        var output = announcer;
        if (name is null)
        {
            if (place is null || placeName is null || cleaner.Clean(placeName) is not { Length: > 0 } own)
            {
                return null;
            }
            (name, output) = (own, place);
        }
        lock (gate)
        {
            // #1485: once per real area change. Game build 548ddc95, the Debug message log of the 2026-12-04 by-ear
            // session (loading the Forsaken Tower save): "map strip id=371" at 1653658 ms, again at 1658947 ms as a
            // scene ended, then "id=372" with the same name at 1667788 ms. A line dropped unsaid is said next time.
            var again = id == lastId || string.Equals(name, lastName, StringComparison.Ordinal);
            (lastId, lastName) = (id, name);
            if (again)
            {
                return null;
            }
        }
        // A low-priority status line: queued behind what is being said, never cutting it, kept until its turn.
        output.Announce(StatusLine.Of(name, StatusLine.Area, lasting: true) with { OnDropped = () => Forget(id) });
        return name;
    }

    // The area line for <paramref name="id"/> was dropped unsaid (a stop, or a later area in its place): the next
    // showing of that place says it.
    private void Forget(int id)
    {
        lock (gate)
        {
            if (lastId == id)
            {
                (lastId, lastName) = (null, null);
            }
        }
    }
}
