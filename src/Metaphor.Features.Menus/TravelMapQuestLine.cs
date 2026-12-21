using System.Globalization;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>The words for a travel destination's quests (#2242), while tested: "quest to hand in: Name",
/// "2 quests in progress: Name, Name", "quest to take: Name", with the game's own quest names.</summary>
public sealed class TravelMapQuestLine(
    Func<bool> on, IMessageByReference messages, Func<ITravelQuests?> quests, Func<int, string?> questName)
{
    // More names than this in one state are only counted, to keep the line short.
    private const int MostNames = 2;

    /// <summary>The line for the destination named <paramref name="name"/>; null while off, for an unknown name and
    /// where no quest is found. With <paramref name="gameCount"/>, the quests the game's panel lists there, any beyond
    /// those found are counted as "other".</summary>
    public string? Line(MessageReference? name, int gameCount = 0)
    {
        if (!on() || name is null || messages.Find(name) is not { } message || quests() is not { } source ||
            source.At(message.Label) is not { Count: > 0 } found)
        {
            return null;
        }
        var parts = found.GroupBy(quest => quest.State).OrderBy(group => group.Key)
            .Select(group => Words(group.Key, [.. group.Select(quest => quest.Quest)])).ToList();
        if (gameCount > found.Count)
        {
            parts.Add(Count(gameCount - found.Count, "other quest"));
        }
        return string.Join("; ", parts);
    }

    private string Words(TravelQuestState state, List<int> ids)
    {
        var what = state switch
        {
            TravelQuestState.HandIn => "to hand in",
            TravelQuestState.InProgress => "in progress",
            _ => "to take",
        };
        var lead = ids.Count == 1 ? $"quest {what}" : $"{Count(ids.Count, "quest")} {what}";
        var names = ids.Count <= MostNames ? ids.Select(questName).OfType<string>().ToList() : [];
        return names.Count == ids.Count && names.Count > 0 ? $"{lead}: {string.Join(", ", names)}" : lead;
    }

    private static string Count(int count, string noun) =>
        string.Create(CultureInfo.InvariantCulture, $"{count} {noun}{(count == 1 ? "" : "s")}");
}
