using Metaphor.Core.Input;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The question of a yes/no dialog opened under a message-window line (#1578), while the window still holds
/// one. By-ear session 2026-12-08 (run 2, game build 548ddc95): a battle event's line came up at 2759456 ms, the window
/// kept it, and the yes/no opened at 2760787 ms with no select window and no scripts' choice, so it said only its
/// answer; the window read empty only after it, at 2760896 ms. That yes/no is taken to be the event script's
/// <c>MsgSystemConfirm</c> (<c>[NEEDS VERIFICATION]</c> on screen), whose question label no line request carries, so under a battle event's line the question is that event's confirm
/// label (docs/findings/battle-event-confirm-question-static.md). Under any other line it is the last line the window
/// showed; whether every such prompt keeps its line in the window as its yes/no opens is <c>[NEEDS VERIFICATION]</c>.
/// The line is the window's, not what was spoken, so a press that cut its speech, or a voiced line said by name only,
/// doesn't lose it. A scripts' choice says its prompt itself, so <see cref="YesNoDialogFocus"/> takes none there. Safe
/// to call from several threads.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.Menus)]
public sealed class MessageWindowQuestion(IMessageLookup messages) : ILineShownObserver, IWindowInputControls, IYesNoQuestion
{
    // Each battle event script's MsgSystemConfirm question label, by the prefix of that event's line labels. Read from
    // the scripts of game build 548ddc95 (docs/findings/battle-event-confirm-question-static.md).
    private static readonly (string LinePrefix, string Question)[] BattleEventConfirms =
    [
        ("MES_BE_0602_", "CommandBattle_GALICAText_02"),
        ("MES_BE_0606_", "CommandBattle_GALICAText_03"),
        ("MES_BE_0616_", "CommandBattle_GALICAText_04"),
        ("MES_BE_0628_", "CommandBattle_GALICAText_05"),
        ("MES_BE_0635_", "CommandBattle_GALICAText_02"),
    ];

    private readonly Lock gate = new();
    private string? label;
    private bool open; // The last window read held a message.

    /// <summary>Keeps the label of a dialogue line (kind 0) the window shows.</summary>
    public void Observe(LineShown line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (line.Kind == 0 && messages.FindByLabelHash(line.LabelHash) is { } message)
        {
            lock (gate)
            {
                label = message.Label;
            }
        }
    }

    /// <summary>Forgets the line when the window closes: a read of 0 or of an unknown message after one that held a
    /// message. A read that was already closed keeps it, as a line can come before the read that sees its window open.
    /// </summary>
    public void WindowRead(long? currentMessage)
    {
        lock (gate)
        {
            if (open && currentMessage is null or 0)
            {
                label = null;
            }
            open = currentMessage is not (null or 0);
        }
    }

    /// <summary>The question, given once, while the window holds a message: under a battle event's line, that event's
    /// confirm label when its message is known; else the last line shown. Null when the window holds none.</summary>
    public string? TakeQuestion()
    {
        string? taken;
        lock (gate)
        {
            taken = open ? label : null;
            label = null;
        }
        return taken is null ? null : ConfirmOf(taken) ?? taken;
    }

    // The confirm question of the battle event a line belongs to, when its message is known; else null.
    private string? ConfirmOf(string line)
    {
        foreach (var (prefix, question) in BattleEventConfirms)
        {
            if (line.StartsWith(prefix, StringComparison.Ordinal))
            {
                return messages.Find(question) is null ? null : question;
            }
        }
        return null;
    }

    /// <summary>Hands every press on unchanged.</summary>
    public int Pad(int pad, int buttons, bool made) => buttons;

    /// <summary>Hands every key on unchanged.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys) => keys;
}
