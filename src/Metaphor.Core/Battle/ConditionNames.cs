using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Battle;

/// <summary>A condition bit's name in the game's own words (#164), for battle's <c>NewConditions</c> and the Status
/// page (#156): the bit's id in the game's condition table, less one, is its position in
/// <c>BadStatus_Message_1.msg</c> (Poison, Malady, Paralysis and on). Null for a bit the table doesn't hold or while
/// the file isn't kept. Safe to call from several threads.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): the table is <see cref="Steam18330018"/>, read by its id in the
/// game's own effect and condition-test code (docs/findings/battle-condition-ids-and-names-static.md). Two conditions
/// show the position is the id less one: knocked out and the start stun. Every other bit's name is
/// <c>[NEEDS VERIFICATION]</c> by ear.</remarks>
public sealed class ConditionNames
{
    /// <summary>The game's condition table from id 1 on, each id's mask: <c>.udata</c> <c>0x17c5504</c> on build
    /// 548ddc95… (Steam build 18330018), id 0 being the empty mask before it.</summary>
    public static IReadOnlyList<int> Steam18330018 { get; } =
        [0x1, 0x2, 0x4, 0x8, 0x10, 0x20, 0x1000, 0x2000, 0x4000, 0x8000, 0x10000, 0x20000, 0x80000, 0x40000];

    private static readonly TextCleaner Plain = new(TextCleanerRules.None);
    private readonly MessageFilePositions messages;
    private readonly IReadOnlyList<int> table;

    /// <summary>Names from <paramref name="messages"/>, which must keep <see cref="GameTerms.ConditionFile"/>, by
    /// <paramref name="table"/> (<see cref="Steam18330018"/> when none is given).</summary>
    public ConditionNames(MessageFilePositions messages, IReadOnlyList<int>? table = null)
    {
        ArgumentNullException.ThrowIfNull(messages);
        this.messages = messages;
        this.table = table ?? Steam18330018;
    }

    /// <summary>The name of the condition whose mask is <paramref name="mask"/>, a single bit, or null.</summary>
    public string? Name(int mask)
    {
        var position = -1;
        for (var i = 0; i < table.Count; i++)
        {
            if (table[i] == mask)
            {
                position = i;
                break;
            }
        }
        if (position < 0 || messages.Find(GameTerms.ConditionFile, position) is not { } message)
        {
            return null;
        }
        var name = Plain.Clean(message.Text);
        return name.Length == 0 ? null : name;
    }
}
