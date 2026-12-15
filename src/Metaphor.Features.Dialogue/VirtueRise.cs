using System.Globalization;
using System.Text.RegularExpressions;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Dialogue;

/// <summary>A Royal Virtue rise line with its virtue and amount filled in (#1720): "Your Royal Virtue of Courage
/// increased by 2!". The idea comes from Unseen Desire, the Persona 5 Royal accessibility mod (GPL-3.0, source on
/// request), 0.2.0 release notes as the maintainer recorded it on #1720; that excerpt isn't yet in
/// docs/raw-sources/unseen-desire-0.2.0-2026-12-06.md <c>[NEEDS VERIFICATION]</c>. No code was read. The rise lines'
/// labels, <c>System_Reward_param_00n</c> (amount <c>&lt;V 0&gt;</c>) and <c>System_Reward_param_e_00n</c>
/// (<c>&lt;V 4&gt;</c>), are from a Debug session's message-log dump of the compiled files (2026-11-22, build
/// 548ddc95…; search it for <c>@System_Reward_param</c>) and uncited in a finding <c>[NEEDS VERIFICATION]</c>; each
/// line's amount is read from the slot its own tag names. Virtue <c>n</c> of <c>&lt;CHAR_PARAM n 2&gt;</c> is the message <c>PcParam_0{n+1}</c>
/// (docs/findings/placeholder-tags-name-file-positions.md). The amount is the int the line's own slot holds as it is
/// shown, <c>[NEEDS VERIFICATION]</c> (<see cref="MessageVariables"/>).</summary>
public static partial class VirtueRise
{
    private const string LabelPrefix = "System_Reward_param_";
    private const int Virtues = 5;

    /// <summary>Whether <paramref name="message"/> is a rise line.</summary>
    public static bool Is(GameMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return message.Label.StartsWith(LabelPrefix, StringComparison.Ordinal);
    }

    /// <summary>The rise line's text with its virtue's name and its amount in place of their tags, each left as it is
    /// when unknown (the cleaner then drops it, the amount with its "by"); null when <paramref name="message"/> isn't
    /// a rise line.</summary>
    public static string? Fill(GameMessage message, IReadOnlyList<int?>? numbers, IMessageLookup messages)
    {
        ArgumentNullException.ThrowIfNull(messages);
        if (!Is(message))
        {
            return null;
        }
        var named = VirtueTag().Replace(message.Text, tag =>
        {
            var n = int.Parse(tag.Groups[1].Value, CultureInfo.InvariantCulture);
            return n < Virtues && messages.Find($"PcParam_0{n + 1}")?.Text.Trim() is { Length: > 0 } name
                ? name
                : tag.Value;
        });
        return Amount().Replace(named, tag =>
        {
            var n = int.Parse(tag.Groups[1].Value, CultureInfo.InvariantCulture);
            return numbers is not null && n < numbers.Count && numbers[n] is int amount && amount > 0
                ? amount.ToString(CultureInfo.InvariantCulture)
                : tag.Value;
        });
    }

    [GeneratedRegex(@"<CHAR_PARAM (\d) 2>")]
    private static partial Regex VirtueTag();

    [GeneratedRegex(@"<V (\d)>")]
    private static partial Regex Amount();
}
