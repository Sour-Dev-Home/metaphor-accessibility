using System.Globalization;

namespace Metaphor.FieldWalk;

/// <summary>Story flags a scheduler slot sets through an engine call, not a script <c>BitOn</c>, so
/// <c>data/calendar/schedule.json</c>'s <c>on</c> leaves them out (#1871). Each slot's script passes the flag as a
/// constant to <c>ElectionRank_Set_flag</c>, whose <c>Election_SetRankByFlag</c> makes the call <c>BitOn</c> makes with
/// that flag, behind a check in protected code that stays unread
/// (docs/findings/chapter3-story-steps-static.md#what-sets-0x118b, game build 548ddc95).</summary>
public static class EngineFlagSets
{
    /// <summary>The script function each slot calls with its flag.</summary>
    public const string Call = "ElectionRank_Set_flag";

    /// <summary>Every slot of the <c>schedule_01_MM</c> scripts that calls <see cref="Call"/> with a constant flag:
    /// the slot's function, its time and the flag.</summary>
    public static readonly IReadOnlyList<(string Function, GameTime At, int Flag)> All =
    [
        ("day_24_asa", new(6, 24, 1), 0x118b),
        ("day_21_hiru", new(7, 21, 3), 0x1218),
        ("day_13_yoru", new(8, 13, 5), 0x121d),
        ("day_12_hiru", new(9, 12, 3), 0x121a),
    ];

    /// <summary><paramref name="slot"/> with the flags it sets through <see cref="Call"/> added to its <c>on</c>; the
    /// slot itself when it is none of <see cref="All"/>'s.</summary>
    /// <exception cref="InvalidDataException">The slot is one of <see cref="All"/>'s but no longer calls
    /// <see cref="Call"/>: the schedule changed, and the list must be read again.</exception>
    public static ScheduleSlot With(ScheduleSlot slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        var flags = All.Where(set => set.At == slot.At).Select(set => set.Flag).ToList();
        if (flags.Count == 0)
        {
            return slot;
        }
        if (!slot.Calls.Contains(Call))
        {
            throw new InvalidDataException($"the schedule's {slot.At} doesn't call {Call}");
        }
        return slot with { On = [.. slot.On, .. flags.Except(slot.On)] };
    }

    /// <summary><paramref name="row"/> ended by the slot that sets its <see cref="StoryRow.EndedBy"/> through
    /// <see cref="Call"/>, in place of the later flag <c>row-setters.json</c> fell back on when no script set it (row
    /// 24's <c>0x118b</c>); any other row as it is.</summary>
    public static StoryRow Retarget(StoryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.Later is null || All.Where(set => set.Flag == row.EndedBy).ToList() is not [var set])
        {
            return row;
        }
        var id = string.Create(CultureInfo.InvariantCulture, $"COMMON/scheduler/script/schedule_01_{set.At.Month:00}.cnut:{set.Function}");
        return row with { Later = null, Setters = [new RowSetter(id, "calendar", null, null, null, [], [], [], When: set.At.ToString())] };
    }
}
