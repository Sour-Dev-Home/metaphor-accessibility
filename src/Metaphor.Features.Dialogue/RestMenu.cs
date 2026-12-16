using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>A dungeon's rest area menu (#2041), which opens on arrival and is the area's only way out: "Rest menu" as it
/// opens, after its prompt, and a hint on the row that goes back to the dungeon. Its rows are an ordinary choice's, said
/// by <see cref="ChoiceFocus"/> from the game's message. It is told by the prompt's label, which every dungeon's
/// <c>DNG_G_Saferoom</c> script passes to <c>SafeRoomMenuUI_Open</c>, on game build 548ddc95… (Steam build 18330018,
/// docs/findings/rest-area-menu-is-a-masked-talk-choice-static.md).</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.RestMenu)]
public sealed class RestMenu : IChoiceRequestObserver
{
    /// <summary>What is said as the menu opens; the objective key's "Use the rest menu" names it the same (#1863).
    /// </summary>
    public const string Name = "Rest menu";

    /// <summary>What the row that goes back to the dungeon says after its name.</summary>
    public const string Leaves = "leaves the rest area";

    private const string PromptLabel = "MES_dng_global_safe_intro_000";

    // The message's last line: result 5, after which the script loads the map the player came from (same finding).
    private const int LeavingLine = 5;

    private readonly IAnnouncer announcer;
    private readonly Func<bool> dialogueOn;

    /// <param name="announcer">Where the menu's name is said.</param>
    /// <param name="dialogueOn">Whether the dialogue, whose prompt and rows it goes with, is on; on when omitted.</param>
    public RestMenu(IAnnouncer announcer, Func<bool>? dialogueOn = null)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
        this.dialogueOn = dialogueOn ?? (() => true);
    }

    /// <summary>Says the menu's name after the prompt, without cutting it off. Register after
    /// <see cref="DialogueChoices"/>, whose prompt interrupts.</summary>
    public void Observe(ChoiceRequested choice)
    {
        if (Is(choice) && dialogueOn())
        {
            announcer.Announce(new Announcement(Name, Interrupt: false) { Kind = SpeechKind.Dialogue });
        }
    }

    /// <summary>What the row showing the message's <paramref name="line"/> says after its name; null on every other row
    /// and on other choices.</summary>
    public static string? Hint(ChoiceRequested choice, int line) => Is(choice) && line == LeavingLine ? Leaves : null;

    private static bool Is(ChoiceRequested choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        return choice.PromptLabel == PromptLabel;
    }
}
