using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle;

/// <summary>The battle's own objective (#2024), as the game picks it for the box at the top right of the screen: while
/// the mission kind is <see cref="BattleKind"/>, the highest set story flag of <see cref="FirstFlag"/> to
/// <see cref="LastFlag"/> names a row of <c>Mission_Battle_Data.bin</c>, and flag <c>0x3b0b + n</c>'s row is the MD5 of
/// <c>MissionText_Battle_n</c> for all 61 rows (read offline, game build 548ddc95…, Steam build 18330018;
/// docs/findings/battle-objective-from-the-battle-flags.md). The kind is <see cref="BattleKind"/> in a battle with no
/// objective too (logged); there no flag is set, as the game clears them all when a battle loads and only that battle's
/// script sets its own. It isn't checked that the game's box is there to show the objective.</summary>
public sealed class BattleObjective(
    Func<int?> missionKind, Func<int, bool?> storyFlag, IMessageLookup messages, TextCleaner cleaner)
{
    /// <summary>The mission kind whose objective is the battle's: 1 is the field's and 2 the dungeon's.</summary>
    public const int BattleKind = 3;

    /// <summary>The flag that starts <c>MissionText_Battle_01</c>.</summary>
    public const int FirstFlag = 0x3b0c;

    /// <summary>The flag that starts <c>MissionText_Battle_61</c>, where the game's scan starts.</summary>
    public const int LastFlag = 0x3b48;

    private readonly Func<int?> missionKind = missionKind ?? throw new ArgumentNullException(nameof(missionKind));
    private readonly Func<int, bool?> storyFlag = storyFlag ?? throw new ArgumentNullException(nameof(storyFlag));
    private readonly IMessageLookup messages = messages ?? throw new ArgumentNullException(nameof(messages));
    private readonly TextCleaner cleaner = cleaner ?? throw new ArgumentNullException(nameof(cleaner));

    /// <summary>The objective's label now, or null when the battle has none or a read failed.</summary>
    public string? Label()
    {
        if (missionKind() != BattleKind)
        {
            return null;
        }
        for (var flag = LastFlag; flag >= FirstFlag; flag--)
        {
            switch (storyFlag(flag))
            {
                case null:
                    return null; // A higher flag unread: a lower one may not be the one shown.
                case true:
                    return string.Create(CultureInfo.InvariantCulture, $"MissionText_Battle_{flag - FirstFlag + 1:00}");
            }
        }
        return null;
    }

    /// <summary>What <paramref name="label"/>'s objective says, "Objective: " and the game's own words, or null when its
    /// message isn't known.</summary>
    public string? Says(string label) =>
        messages.Find(label) is { } message && cleaner.Clean(message.Text)?.Trim() is { Length: > 0 } text
            ? $"Objective: {text}"
            : null;

    /// <summary>What the objective says now, or null when there is none.</summary>
    public string? Now() => Label() is { } label ? Says(label) : null;
}
