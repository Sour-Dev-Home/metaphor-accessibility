using Metaphor.Core.Input;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The question of a yes/no dialog opened under a message-window line (#1578): the last line the window showed,
/// while it still holds one. By-ear session 2026-12-08 (run 2, game build 548ddc95): a battle event's question line
/// came up at 2759456 ms, the window kept it, and the yes/no opened at 2760787 ms with no select window and no scripts'
/// choice, so it said only its answer; the window read empty only after it, at 2760896 ms. Whether every such prompt
/// keeps its line in the window as its yes/no opens is <c>[NEEDS VERIFICATION]</c>. The line is the window's, not
/// what was spoken, so a press that cut its speech, or a voiced line said by name only, doesn't lose it. A scripts'
/// choice says its prompt itself, so <see cref="YesNoDialogFocus"/> takes none there. Safe to call from several
/// threads.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.Menus)]
public sealed class MessageWindowQuestion(IMessageLookup messages) : ILineShownObserver, IWindowInputControls, IYesNoQuestion
{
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

    /// <summary>The last line shown, given once, while the window holds a message; else null.</summary>
    public string? TakeQuestion()
    {
        lock (gate)
        {
            var taken = open ? label : null;
            label = null;
            return taken;
        }
    }

    /// <summary>Hands every press on unchanged.</summary>
    public int Pad(int pad, int buttons, bool made) => buttons;

    /// <summary>Hands every key on unchanged.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys) => keys;
}
