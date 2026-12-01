using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says the item a battle's item banner shows (#1272): a kind 1 <c>BattleMessageShow</c> banner's id is an item
/// ID (docs/findings/battle-affinity-discovery-from-move-banner.md, build 548ddc95…, Steam build 18330018), said as the
/// item's name, queued before the item's hits. The name is the one the item list said for that ID when the row was
/// focused (<see cref="Core.Menus.BattleItemNames"/>), so an item never focused says nothing. The list says the name as
/// the player moves to it and nothing is said as the item is used (the 2026-11-30 transcript), so this line repeats
/// nothing; a banner shown again within <see cref="RepeatMilliseconds"/> (the 2026-11-22 log shows two per use) is said
/// once. That the id matches the focused row's ID is <c>[NEEDS VERIFICATION]</c> by ear. Safe to call from several
/// threads.</summary>
[FeatureSetting<BattleFeature>(BattleFeature.BattleItemBanners)]
public sealed class ItemBanners
{
    /// <summary>The banner kind that names an item by its ID.</summary>
    public const int ItemKind = 1;

    /// <summary>How long the same item stays unsaid after it was last said.</summary>
    public const long RepeatMilliseconds = 1000;

    private readonly Func<int, string?> nameOf;
    private readonly IAnnouncer announcer;
    private readonly Func<long> clock;
    private readonly Lock gate = new();
    private int lastId;
    private long? lastAt;

    /// <param name="nameOf">An item ID's name, or null when none was learned.</param>
    /// <param name="announcer">Where the name goes, queued.</param>
    /// <param name="clock">Milliseconds, for the repeat window.</param>
    public ItemBanners(Func<int, string?> nameOf, IAnnouncer announcer, Func<long> clock)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(clock);
        this.nameOf = nameOf;
        this.announcer = announcer;
        this.clock = clock;
    }

    /// <summary>An item banner showed item <paramref name="id"/>.</summary>
    public void Used(int id)
    {
        if (nameOf(id) is not { Length: > 0 } name)
        {
            return;
        }
        var now = clock();
        lock (gate)
        {
            if (lastId == id && lastAt is { } at && now - at < RepeatMilliseconds)
            {
                return;
            }
            lastId = id;
            lastAt = now;
        }
        announcer.Announce(new Announcement(name, Interrupt: false));
    }
}
