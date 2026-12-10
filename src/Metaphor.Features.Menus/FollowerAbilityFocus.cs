using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks a follower's ability list (#1917): on entering it "Abilities" and the focused row, then each move's
/// row, each cutting off the last: the ability's name, the rank that brings it, "locked" while the follower's rank is
/// below it, then the position ("Kind Words, rank 3, locked, 2 of 8"). Each part is left out when it isn't known. Safe to
/// call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the list, <c>CooperationSkillMenuChoice</c>, fills its rows rank 1
/// to 8, slot 0 to 2, skipping empty slots, for the follower it keeps (<see cref="ChoiceIdRows.FollowerAbilities"/>, read
/// as the screen's shown value). The ability names are <c>Abilityname_&lt;follower&gt;_&lt;rank&gt;_&lt;n&gt;</c>
/// (docs/findings/follower-rank-up-splash-fetches-logged.md), so row k is named by the follower's k-th label in rank and
/// number order. That the labels are exactly the filled slots, and that the follower is numbered as in the labels, are
/// <c>[NEEDS VERIFICATION]</c> (docs/findings/follower-abilities-akademeia-party-synthesis-rows-static.md): the feature
/// is tested.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.FollowerAbilities)]
public sealed class FollowerAbilityFocus : IScreenObserver
{
    /// <summary>What a row says while the follower's rank is below the ability's.</summary>
    public const string Locked = "locked";

    /// <summary>The ability list, by its owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("Abilities", ChoiceIdRows.FollowerAbilities.ScreenClass);

    private const string NamePrefix = "Abilityname_";

    // The ability names start with a follower icon, which says nothing the name doesn't (as FollowerRankUpNotice).
    private const string FollowerIcon = "<FOLLOWER_ICON>";

    private readonly MessageSerials serials;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;

    public FollowerAbilityFocus(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.serials = serials;
        this.announcer = announcer;
        this.cleaner = cleaner;
    }

    /// <summary>The followers' ranks from the game data; none, no row says "locked".</summary>
    public IFollowerRanks? Ranks { get; init; }

    /// <summary>Speaks the focus when the list is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change == ScreenChange.Left || change.Index < 0)
        {
            return;
        }
        var heading = change.Change == ScreenChange.Entered ? $"{Screen.Name}, " : "";
        string? name = null;
        string? rank = null;
        string? locked = null;
        if (change.Shown is { } follower && Ability(follower, change.Index) is { } ability)
        {
            name = Text(ability.Serial);
            rank = $"rank {ability.Rank}";
            locked = Ranks?.RankOf(follower) is { } now && now < ability.Rank ? Locked : null;
        }
        announcer.Announce(new Announcement(heading + change.Positioned(name, rank, locked), Interrupt: true));
    }

    // The follower's index-th ability name, in rank then number order, with its rank; null when the names file isn't
    // kept or the follower has fewer.
    private (int Serial, int Rank)? Ability(int follower, int index)
    {
        var prefix = string.Create(CultureInfo.InvariantCulture, $"{NamePrefix}{follower:00}_");
        var found = new List<(int Rank, int Number, int Serial)>();
        for (var position = 0; serials.SerialAt(MessageSerials.AbilityNames, position) is { } serial; position++)
        {
            if (serials.FindBySerial(serial)?.Label is { } label
                && label.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && label[prefix.Length..].Split('_') is [var rankText, var numberText]
                && int.TryParse(rankText, NumberStyles.None, CultureInfo.InvariantCulture, out var rank)
                && int.TryParse(numberText, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                found.Add((rank, number, serial));
            }
        }
        if (index >= found.Count)
        {
            return null;
        }
        var row = found.OrderBy(ability => ability.Rank).ThenBy(ability => ability.Number).ElementAt(index);
        return (row.Serial, row.Rank);
    }

    private string? Text(int serial) =>
        serials.FindBySerial(serial)?.Text is { } raw
            && cleaner.Clean(raw.Replace(FollowerIcon, "", StringComparison.Ordinal)) is { Length: > 0 } text
            ? text
            : null;
}
