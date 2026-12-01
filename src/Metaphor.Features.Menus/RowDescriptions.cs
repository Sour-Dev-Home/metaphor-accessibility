using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>Pairs a list row's name with its description by the label they share, not by the order the game fetched
/// them in: <c>ItemName_X</c> with <c>ItemText_X</c>, <c>WeaponName_X</c> with <c>WeaponText_X</c>, and so on. Build
/// 548ddc95 (Steam build 18330018): a session message-log.txt resolve line shows <c>ItemName_JOUKA_002</c> and
/// <c>ItemText_JOUKA_002</c>; the equipment prefixes are in docs/findings/equipment-tables-names-and-stats.md. That every
/// item label pairs this way is <c>[NEEDS VERIFICATION]</c>. A description the game never fetched, or fetched out of
/// order, silences that one row and no other (#197).</summary>
internal sealed class RowDescriptions(MessageSerials serials)
{
    private const string NameMark = "Name_";
    private const string TextMark = "Text_";

    private readonly Dictionary<string, int> byLabel = [];
    private readonly Lock gate = new();

    /// <summary>Notes a fetched description under its label. One whose label is unknown or isn't a description's is
    /// ignored.</summary>
    public void Described(int description)
    {
        if (serials.FindBySerial(description)?.Label is { } label && label.Contains(TextMark, StringComparison.Ordinal))
        {
            lock (gate)
            {
                byLabel[label] = description;
            }
        }
    }

    /// <summary>The serial of the description fetched for the row named <paramref name="name"/>, or null when none was
    /// or the name's label isn't known.</summary>
    public int? Of(int name)
    {
        if (serials.FindBySerial(name)?.Label is not { } label)
        {
            return null;
        }
        var at = label.IndexOf(NameMark, StringComparison.Ordinal);
        if (at < 0)
        {
            return null;
        }
        var wanted = string.Concat(label.AsSpan(0, at), TextMark, label.AsSpan(at + NameMark.Length));
        lock (gate)
        {
            return byLabel.TryGetValue(wanted, out var description) ? description : null;
        }
    }
}
