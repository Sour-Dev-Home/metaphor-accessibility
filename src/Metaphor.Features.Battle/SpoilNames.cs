using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle;

/// <summary>Names a won battle's spoils (#166): the results screen's record gives each item's ID
/// (<see cref="BattleSpoils"/>), named by the item tables (the constructor's <c>nameOf</c>,
/// docs/findings/item-tag-numbers-are-item-ids.md). An ID the tables don't name (a kind they don't hold, or while they
/// load) takes the item or equipment name the game fetched by serial within <see cref="WatchMilliseconds"/> of the
/// screen's line fill, in the order fetched, once each. Safe to call from several threads.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): the fill gives each item row its ID through <c>0xb26210</c>, whose
/// name lookup runs through code the disassembler doesn't read (docs/findings/battle-results-screen-spoils-static.md).
/// That it fetches the names by serial as the fill runs, in the rows' order, is <c>[NEEDS VERIFICATION]</c>: a Debug
/// build logs what was heard. When the names heard don't match the items one for one, none of them is used.</remarks>
public sealed class SpoilNames : ISerialResolveObserver
{
    /// <summary>How long after the fill starts a name is heard: the fill runs in one call.</summary>
    public const long WatchMilliseconds = 100;

    /// <summary>What an item is called whose name wasn't heard.</summary>
    public const string Unnamed = "unnamed item";

    private readonly MessageSerials serials;
    private readonly TextCleaner cleaner;
    private readonly Func<long> clock;
    private readonly Func<int, string?> nameOf;
    private readonly Lock gate = new();
    private readonly List<string> names = [];
    private readonly HashSet<int> heard = [];
    private long? watchedFrom;

    /// <summary>Names by <paramref name="nameOf"/> (an item ID's uncleaned name, null when unknown), else from
    /// <paramref name="serials"/>, cleaned by <paramref name="cleaner"/>, timed by <paramref name="clock"/> in
    /// milliseconds.</summary>
    public SpoilNames(MessageSerials serials, TextCleaner cleaner, Func<long> clock, Func<int, string?> nameOf)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(nameOf);
        this.serials = serials;
        this.cleaner = cleaner;
        this.clock = clock;
        this.nameOf = nameOf;
    }

    /// <summary>What <paramref name="spoils"/> say, each named by its ID, else by the names heard in the last watch.
    /// </summary>
    public string? Says(IReadOnlyList<BattleSpoil> spoils)
    {
        ArgumentNullException.ThrowIfNull(spoils);
        return Says(spoils, Names(), id => nameOf(id) is { } name && cleaner.Clean(name) is { Length: > 0 } clean
            ? clean
            : null);
    }

    /// <summary>Only during a watch.</summary>
    public bool Listening
    {
        get
        {
            lock (gate)
            {
                return Watching(clock());
            }
        }
    }

    /// <summary>The screen's fill is about to run: forget the last names and hear new ones.</summary>
    public void Watch()
    {
        lock (gate)
        {
            names.Clear();
            heard.Clear();
            watchedFrom = clock();
        }
    }

    /// <summary>An item or equipment name fetched in a watch is kept, once.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (!(serials.InFile(resolve.Serial, MessageSerials.ItemNames) ||
              serials.InFile(resolve.Serial, MessageSerials.EquipmentNames)))
        {
            return;
        }
        lock (gate)
        {
            if (!Watching(clock()) || !heard.Add(resolve.Serial))
            {
                return;
            }
        }
        if (serials.TextOf(resolve.Serial, cleaner) is { } text)
        {
            lock (gate)
            {
                names.Add(text);
            }
        }
    }

    /// <summary>The names heard in the last watch, in order.</summary>
    public IReadOnlyList<string> Names()
    {
        lock (gate)
        {
            return [.. names];
        }
    }

    /// <summary>What <paramref name="spoils"/> say, each named by <paramref name="byId"/>, else by
    /// <paramref name="heard"/> when it holds one name for each: "Spoils: Healing Herb, 2 Copper Ore"; null when there
    /// are none. A count of 1 or 0 isn't said.</summary>
    public static string? Says(
        IReadOnlyList<BattleSpoil> spoils, IReadOnlyList<string> heard, Func<int, string?>? byId = null)
    {
        ArgumentNullException.ThrowIfNull(spoils);
        ArgumentNullException.ThrowIfNull(heard);
        if (spoils.Count == 0)
        {
            return null;
        }
        var named = heard.Count == spoils.Count;
        var parts = spoils.Select((spoil, index) =>
        {
            var name = byId?.Invoke(spoil.ItemId) ?? (named ? heard[index] : Unnamed);
            return spoil.Count > 1 ? string.Create(CultureInfo.InvariantCulture, $"{spoil.Count} {name}") : name;
        });
        return "Spoils: " + string.Join(", ", parts);
    }

    private bool Watching(long now) => watchedFrom is { } from && now - from <= WatchMilliseconds;
}
