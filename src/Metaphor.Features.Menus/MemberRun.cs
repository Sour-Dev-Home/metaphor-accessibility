using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>A camp character list's member names (#215, #218), as the Item screen's target list takes them (#216): a
/// run of <see cref="MessageSerials.CharacterNames"/> serials fetched with <see cref="NameFlags"/>, one per row after
/// row 0 in row order, row 0 being the protagonist, whose name isn't a message. A fetch of any other message ends the
/// run, and the next member starts a new one. That the Skill and Party lists fetch their members this way is
/// <c>[NEEDS VERIFICATION]</c> by ear: no logged session of build 548ddc95 (Steam 18330018) recorded their fetches
/// (docs/findings/camp-skill-party-status-tactics-screens-static.md leaves the row order open). Safe to use from
/// several threads.</summary>
internal sealed class MemberRun
{
    /// <summary>The flags the Item and Equipment lists fetch a member's name with on build 548ddc95
    /// (docs/raw-sources/item-equipment-menus-message-log-2026-11-22.md); the camp Skill and Party lists' are
    /// <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int NameFlags = 9;

    private readonly Lock gate = new();
    private readonly List<int> run = [];
    private bool open;
    private int? last;

    /// <summary>The member last fetched, or null before any.</summary>
    public int? Last
    {
        get
        {
            lock (gate)
            {
                return last;
            }
        }
    }

    /// <summary>Whether <paramref name="resolve"/> fetched a member's name.</summary>
    public static bool IsMember(MessageSerials serials, SerialResolved resolve)
    {
        ArgumentNullException.ThrowIfNull(serials);
        return resolve.Flags == NameFlags && serials.InFile(resolve.Serial, MessageSerials.CharacterNames);
    }

    /// <summary>Takes a fetch: a member's name adds to the run, any other ends it. True for a member's name.</summary>
    public bool Fetched(MessageSerials serials, SerialResolved resolve)
    {
        var member = IsMember(serials, resolve);
        lock (gate)
        {
            if (!member)
            {
                open = false;
                return false;
            }
            if (!open)
            {
                run.Clear();
                open = true;
            }
            if (!run.Contains(resolve.Serial))
            {
                run.Add(resolve.Serial);
            }
            last = resolve.Serial;
            return true;
        }
    }

    /// <summary>The serial of row <paramref name="row"/>'s member: row n is the run's n-th, row 0 none.</summary>
    public int? At(int row)
    {
        lock (gate)
        {
            return row >= 1 && row <= run.Count ? run[row - 1] : null;
        }
    }
}
