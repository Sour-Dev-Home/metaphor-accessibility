using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Says a menu screen's prompt once when it opens (#907, ADR 0023): "Which item?" after the Item screen's name
/// and focused row, "Change whose gear?" after the Equipment screen's, "Whose skill?" after the Skill screen's and
/// "Who shall join you in battle?" after the Party screen's. The prompt is the system file's message by its label,
/// looked up when said, and queues after the screen's own line. Safe to call from several threads.</summary>
/// <remarks>The labels (docs/findings/chapter1-silent-text-audit-logged.md, item 7, build 548ddc95, Steam build
/// 18330018): <c>MainMenu_Item_01</c>, <c>MainMenu_Equip_01</c>, <c>MainMenu_Skill_01</c> and <c>MainMenu_Party_18</c>
/// were fetched in chapter 1 sessions and not spoken. Item's list and Equipment's character list are the ones the audit
/// pairs with "Which item?" and "Change whose gear?". The Skill character list fetches <c>MainMenu_Skill_01</c> just
/// before its first cursor record (docs/raw-sources/camp-skill-party-prompts-message-log-2026-11-29.md), and the Party
/// list <c>MainMenu_Party_18</c> as it opens (docs/raw-sources/camp-party-tactics-message-log-2026-11-29.md). The prompt
/// is said again on each entry, also on coming back from Status, Tactics or the Skill list; whether the game shows it
/// again then is <c>[NEEDS VERIFICATION]</c> by ear.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.MenuPrompts)]
public sealed class SubScreenPrompts : IScreenObserver
{
    // Screen class to the prompt's label.
    private static readonly Dictionary<string, string> Labels = new(StringComparer.Ordinal)
    {
        [ItemFocus.List.ScreenClass] = "MainMenu_Item_01",
        [EquipmentFocus.Characters.ScreenClass] = "MainMenu_Equip_01",
        [SkillFocus.Characters.ScreenClass] = "MainMenu_Skill_01",
        [PartyFocus.Party.ScreenClass] = "MainMenu_Party_18",
    };

    private readonly IMessageLookup messages;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;

    public SubScreenPrompts(IMessageLookup messages, IAnnouncer announcer, TextCleaner cleaner)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.messages = messages;
        this.announcer = announcer;
        this.cleaner = cleaner;
    }

    /// <summary>Says the prompt when one of the mapped screens is entered; nothing on a focus move or a leave.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Change != ScreenChange.Entered || !Labels.TryGetValue(change.ScreenClass, out var label)
            || messages.Find(label) is not { } message || cleaner.Clean(message.Text) is not { Length: > 0 } text)
        {
            return;
        }
        announcer.Announce(new Announcement(text, Interrupt: false));
    }
}
