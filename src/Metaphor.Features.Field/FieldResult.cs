using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>Says the field Result box's numbers after a field enemy is defeated (#696, the maintainer's Q32 of
/// 2026-11-22): "Result: 47 experience, 23 archetype experience, 92 MAG and 63 money" (money last, as the screen shows it, #1410). The box's own text is set in
/// protected code (docs/findings/field-enemy-strikes-and-notice-static.md), so the rise in the party's money and MAG
/// (<see cref="IBattlePurse"/>) and its units' EXP (<see cref="IPartyExp"/>) stands in for it, as the battle results'
/// line does (#166, #1092). With <see cref="ItemsOn"/>, the box's items follow, "Items: Healing Herb, 2 Copper Ore",
/// from the grants the reward hook read (<see cref="Grants"/>, docs/findings/field-reward-grant-request-static.md); that
/// they are the box's items is <c>[NEEDS VERIFICATION]</c> by ear.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): in the 2026-12-01c Debug log the purse and the units' EXP rose within
/// 40 ms of each field enemy's HP read at 0 (docs/findings/field-kill-rewards-and-strike-battle-start-logged.md); that the
/// rise is the Result box's numbers is <c>[NEEDS VERIFICATION]</c> by ear.
/// <para><see cref="FieldStrikes"/> calls <see cref="Step"/> on each of its reads, telling it whether an enemy's HP
/// reached 0. Each read keeps the numbers as a baseline; a defeat starts a watch from the read before it, which ends once
/// nothing has risen for <see cref="SettleMilliseconds"/> or <see cref="WaitMilliseconds"/> after the defeat, and says
/// what rose by then, if anything.</para></remarks>
[FeatureSetting<FieldFeature>(FieldFeature.FieldResult, FieldFeature.FieldResultItems)]
public sealed class FieldResult
{
    /// <summary>How long the numbers stay still before the rise is said: 500 ms, so two defeats a moment apart make one
    /// line.</summary>
    public const long SettleMilliseconds = 500;

    /// <summary>The longest a watch lasts after a defeat: 3 s. A read after it says only what rose before it.</summary>
    public const long WaitMilliseconds = 3000;

    /// <summary>How long before the defeat's read a grant's items still count as its: 1 s. The grant comes inside the
    /// defeating strike, before the next read sees the HP at 0; an older one was a pickup or another strike's drop.
    /// </summary>
    public const long ItemLeadMilliseconds = 1000;

    /// <summary>What an item without a name in the tables is called.</summary>
    public const string Unnamed = "unnamed item";

    private readonly IBattlePurse purse;
    private readonly IPartyExp? party;
    private readonly IAnnouncer announcer;
    private readonly Func<bool> on;
    private Numbers? previous;
    private Watch? watch;

    /// <summary>A result that reads <paramref name="purse"/> and, when there is one, <paramref name="party"/>, only while
    /// <paramref name="on"/>, and speaks through <paramref name="announcer"/>.</summary>
    public FieldResult(IBattlePurse purse, IPartyExp? party, IAnnouncer announcer, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(purse);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(on);
        this.purse = purse;
        this.party = party;
        this.announcer = announcer;
        this.on = on;
    }

    /// <summary>Takes a read out of free roam: the baseline is dropped, since a battle or a shop may change the purse
    /// before roam reopens; a watch already open keeps what it read.</summary>
    public void Closed() => previous = null;

    /// <summary>Where the lines <see cref="Step"/> returns are said; <see cref="FieldStrikes"/> says them, behind its
    /// free-roam gate.</summary>
    public IAnnouncer Announcer => announcer;

    /// <summary>The items each field reward grant handed out (#696), or none when the hook layer has no grant hook.
    /// </summary>
    public FieldRewardGrants? Grants { get; init; }

    /// <summary>An item ID's name, cleaned, or null when it has none.</summary>
    public Func<int, string?> ItemName { get; init; } = _ => null;

    /// <summary>Whether the items are said (<see cref="FieldFeature.FieldResultItems"/>, testing); read when a line is
    /// made. Off, the grants are still taken, so none is said late once it turns on.</summary>
    public Func<bool> ItemsOn { get; init; } = () => false;

    /// <summary>Takes one field read at <paramref name="now"/>; <paramref name="defeated"/> when an enemy's HP reached 0
    /// in it. Returns the line to say, or null.</summary>
    public string? Step(long now, bool defeated)
    {
        if (!on())
        {
            (previous, watch) = (null, null);
            return null;
        }
        if (watch is { } late && now - late.StartedAt > WaitMilliseconds)
        {
            watch = null;
            previous = Read();
            return Finished(late, Says(late.Before, late.Last));
        }
        var current = Read();
        if (watch is null && defeated)
        {
            watch = new Watch(previous ?? current, now) { Last = current, ChangedAt = now };
        }
        if (watch is not { } open)
        {
            previous = current;
            return null;
        }
        if (!Same(current, open.Last))
        {
            (open.Last, open.ChangedAt) = (current, now);
        }
        if (now - open.ChangedAt < SettleMilliseconds)
        {
            return null;
        }
        watch = null;
        previous = current;
        return Finished(open, Says(open.Before, open.Last));
    }

    /// <summary>What <paramref name="items"/> say, each named by <paramref name="nameOf"/>: "Items: Healing Herb, 2
    /// Copper Ore"; null when there are none. A count of 1 or less isn't said.</summary>
    public static string? Says(IReadOnlyList<FieldRewardItem> items, Func<int, string?> nameOf)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(nameOf);
        if (items.Count == 0)
        {
            return null;
        }
        return "Items: " + string.Join(", ", items.Select(item =>
        {
            var name = nameOf(item.ItemId) ?? Unnamed;
            return item.Count > 1 ? string.Create(CultureInfo.InvariantCulture, $"{item.Count} {name}") : name;
        }));
    }

    // The watch's numbers line, then the items granted from just before its defeat; the items alone when nothing rose.
    private string? Finished(Watch done, string? numbers)
    {
        var granted = Grants?.Take(done.StartedAt - ItemLeadMilliseconds) ?? [];
        var items = ItemsOn() ? Says(granted, ItemName) : null;
        return (numbers, items) switch
        {
            (_, null) => numbers,
            (null, _) => "Result. " + items,
            _ => numbers + ". " + items,
        };
    }

    /// <summary>What a rise of <paramref name="exp"/>, <paramref name="archetypeExp"/>, <paramref name="money"/> and
    /// <paramref name="mag"/> says, or null when nothing rose.</summary>
    public static string? Says(int exp, int archetypeExp, int money, int mag)
    {
        var parts = new List<string>();
        void Add(int rise, string what)
        {
            if (rise > 0)
            {
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"{rise} {what}"));
            }
        }
        Add(exp, "experience");
        Add(archetypeExp, "archetype experience");
        Add(mag, "MAG");
        Add(money, "money");
        return parts.Count switch
        {
            0 => null,
            1 => "Result: " + parts[0],
            _ => "Result: " + string.Join(", ", parts[..^1]) + " and " + parts[^1],
        };
    }

    private static string? Says(Numbers before, Numbers after)
    {
        var (exp, archetypeExp) = before.Units is { } then && after.Units is { } later
            ? PartyExp.Awarded(then, later)
            : (0, 0);
        return Says(exp, archetypeExp, Rise(before.Money, after.Money), Rise(before.Mag, after.Mag));
    }

    private static int Rise(int? before, int? after) => before is { } then && after is { } now ? now - then : 0;

    private Numbers Read() => new(purse.Money(), purse.Mag(), party is null ? null : PartyExp.Read(party));

    private static bool Same(Numbers a, Numbers b) =>
        a.Money == b.Money && a.Mag == b.Mag &&
        (a.Units is null ? b.Units is null : b.Units is not null && a.Units.Count == b.Units.Count &&
            a.Units.All(pair => b.Units.TryGetValue(pair.Key, out var exp) && exp == pair.Value));

    private sealed record Numbers(int? Money, int? Mag, Dictionary<int, UnitExp>? Units);

    private sealed class Watch(Numbers before, long startedAt)
    {
        public Numbers Before { get; } = before;

        public long StartedAt { get; } = startedAt;

        public required Numbers Last { get; set; }

        public required long ChangedAt { get; set; }
    }
}
