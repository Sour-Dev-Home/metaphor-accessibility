using Metaphor.Core.Announcements;
using Metaphor.Core.Logging;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Field;

/// <summary>What the message and map name hooks call on <see cref="FieldPlace"/>: a port the recording decorates
/// (#1872).</summary>
public interface IFieldPlace
{
    /// <inheritdoc cref="FieldPlace.LookedUp"/>
    void LookedUp(int entry, int label, int? mapId);

    /// <inheritdoc cref="FieldPlace.Name"/>
    string? Name(int? mapId);
}

/// <summary>The place name "where am I" says (#181): the names the game looked up in <c>MapName.msg</c> since the map
/// changed. On game build 548ddc95… (Steam build 18330018) a <c>GetMessageByLabelIndex</c> call with message id 3 is a
/// <c>MapName.msg</c> lookup (entry 3 of the message-file table) whose label index is the message's position in the
/// file, and the game makes them when the arrival banner or the map strip shows
/// (docs/findings/field-nearby-unit-names-static.md). [NEEDS VERIFICATION]: that the first lookups after the map id
/// changes name the place arrived at, region before area, and not a place the travel map browses. So it keeps the first
/// <see cref="MaxNames"/> distinct ones after each change; with no map id read, the last ones. A save load looks up only
/// the region (#742), so the map's own name from the map table (<see cref="FieldTables"/>) follows the lookups when it
/// isn't among them (docs/findings/field-map-and-objective-tables-static.md). Safe to call from several threads.
/// </summary>
public sealed class FieldPlace : IMessageFileObserver, IFieldPlace
{
    /// <summary>The message-file table's entry for <c>MapName.msg</c>, as a lookup's message id names it.</summary>
    public const int MapNameEntry = 3;

    /// <summary>The most names "where am I" joins: a region and an area.</summary>
    public const int MaxNames = 2;

    private const string MapNameFile = "message/MapName.msg";

    private readonly TextCleaner cleaner;
    private readonly Func<int, string?> mapNameHash;
    private readonly UnknownValues unknowns;
    private readonly Func<bool> tablesLoaded;
    private readonly Lock gate = new();
    private readonly List<int> labels = [];
    private GameMessage[] names = [];
    private Dictionary<string, GameMessage> byHash = [];
    private int? map;

    /// <summary>A place that cleans names with <paramref name="cleaner"/> and finds a map's own name's label hash with
    /// <paramref name="mapNameHash"/> (null, or a null hash, when unknown). A map id with no name in the table is
    /// reported to <paramref name="unknowns"/> once per id, but only while <paramref name="tablesLoaded"/> says the table
    /// has loaded: until then every map reads as unknown (#843).</summary>
    public FieldPlace(
        TextCleaner cleaner, Func<int, string?>? mapNameHash = null, UnknownValues? unknowns = null, Func<bool>? tablesLoaded = null)
    {
        ArgumentNullException.ThrowIfNull(cleaner);
        this.cleaner = cleaner;
        this.mapNameHash = mapNameHash ?? (_ => null);
        this.unknowns = unknowns ?? UnknownValues.None;
        this.tablesLoaded = tablesLoaded ?? (() => false);
    }

    /// <summary>Map <paramref name="mapId"/>'s own name from <c>MapName.msg</c>, as <see cref="Name"/> adds it (#2224: a
    /// lift's stop); null until the game has compiled the file, or for a map it doesn't name.</summary>
    public string? NameOf(int mapId)
    {
        if (mapNameHash(mapId) is not { } hash)
        {
            return null;
        }
        lock (gate)
        {
            return byHash.TryGetValue(hash, out var own) && cleaner.Clean(own.Text) is { Length: > 0 } name ? name : null;
        }
    }

    /// <summary>Keeps <c>MapName.msg</c>'s messages in file order when the game compiles it.</summary>
    public void Observe(MessageFileCompiled file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.Source is null || file.Path is null ||
            !string.Equals(MessageSerials.FromMessageFolder(file.Path), MapNameFile, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        GameMessage[] messages = [.. MessageLibrary.Parse(file.Source)];
        var hashed = new Dictionary<string, GameMessage>();
        foreach (var message in messages)
        {
            hashed.TryAdd(MessageLibrary.LabelHash(message.Label), message);
        }
        lock (gate)
        {
            names = messages;
            byHash = hashed;
        }
    }

    /// <summary>The game looked up label <paramref name="label"/> of message <paramref name="entry"/> while the map's id
    /// read <paramref name="mapId"/> (null when unread).</summary>
    public void LookedUp(int entry, int label, int? mapId)
    {
        if (entry != MapNameEntry || label < 0)
        {
            return;
        }
        lock (gate)
        {
            if (mapId is null)
            {
                labels.Remove(label);
                labels.Add(label);
                if (labels.Count > MaxNames)
                {
                    labels.RemoveAt(0);
                }
                return;
            }
            if (mapId != map)
            {
                map = mapId;
                labels.Clear();
            }
            if (labels.Count < MaxNames && !labels.Contains(label))
            {
                labels.Add(label);
            }
        }
    }

    /// <summary>The place's name, such as "Region, Area", or null when none is known for <paramref name="mapId"/> (null
    /// when unread, which takes the names kept whatever the map).</summary>
    public string? Name(int? mapId)
    {
        lock (gate)
        {
            // Lookups made on another map say nothing of this one.
            var said = mapId is not null && map is not null && mapId != map
                ? []
                : labels
                    .Where(label => label < names.Length)
                    .Select(label => cleaner.Clean(names[label].Text))
                    .Where(text => text is { Length: > 0 })
                    .ToList();
            var ownHash = (mapId ?? map) is { } id ? mapNameHash(id) : null;
            if (ownHash is null && (mapId ?? map) is { } unknownId && tablesLoaded())
            {
                unknowns.Report("map", unknownId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            if (ownHash is { } hash && byHash.TryGetValue(hash, out var own) &&
                cleaner.Clean(own.Text) is { Length: > 0 } area && said.Count < MaxNames && !said.Contains(area))
            {
                said.Add(area);
            }
            return said.Count == 0 ? null : string.Join(", ", said);
        }
    }
}
