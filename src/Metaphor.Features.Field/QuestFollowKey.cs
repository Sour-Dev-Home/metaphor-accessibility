using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The follow key on the game's quest list (#2240): P, or the field's hold buttons (LB) with X, follows the
/// highlighted quest with O, or goes back to the story when it is the one followed (<see cref="FollowedQuest.Toggle"/>),
/// and says the answer. It acts only while the quest list (<see cref="IQuestListFocus"/>) names a highlighted quest, and
/// keeps its key and its button from the game only then; elsewhere every read passes unchanged, so the game's own confirm
/// and keys keep their jobs. A press is an up-to-down edge on any pad or the keyboard. Any of the game's threads may call
/// it.</summary>
/// <remarks>X is <c>0x8000</c> and LB <c>0x0400</c> in the game's pad mask on build 548ddc95
/// (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md). No other mod key in a menu is LB with X: the travel map's are
/// LB with D-pad Down, Up and Menu. LB is held back from the game while the list is up (the module's shoulder hold), so
/// the chord never reaches it; what X does in the quest list on its own is [NEEDS VERIFICATION], and it is hidden only
/// while the chord is held.</remarks>
[FeatureSetting<FieldFeature>(FieldFeature.FollowQuest)]
public sealed class QuestFollowKey : IInputControls
{
    /// <summary>P (<c>0x50</c>).</summary>
    public const int DefaultKey = 0x50;

    /// <summary>X (<c>0x8000</c>), with the field's hold buttons.</summary>
    public const int DefaultButton = 0x8000;

    private readonly Lock gate = new();
    private readonly KeyPress press = new();
    private readonly Func<IQuestListFocus?> focus;
    private readonly FollowedQuest follow;
    private readonly Func<ModSettings> settings;
    private readonly IAnnouncer speech;

    /// <param name="focus">The quest list's highlighted quest, asked at each read; null while the menus provide none.
    /// </param>
    /// <param name="follow">The quest followed.</param>
    /// <param name="settings">The settings in force, read at each read: the key, button and hold bindings.</param>
    /// <param name="speech">Where the answer is said.</param>
    public QuestFollowKey(
        Func<IQuestListFocus?> focus, FollowedQuest follow, Func<ModSettings> settings, IAnnouncer speech)
    {
        this.focus = focus ?? throw new ArgumentNullException(nameof(focus));
        this.follow = follow ?? throw new ArgumentNullException(nameof(follow));
        this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
        this.speech = speech ?? throw new ArgumentNullException(nameof(speech));
    }

    /// <summary>The hold buttons to keep from the game now: the chord's, while the quest list is up.</summary>
    public int HeldButtons()
    {
        var now = settings();
        var hold = FieldKeys.HoldButtons.From(now);
        return hold != 0 && FieldKeys.FollowQuestButton.From(now) != 0 && Up() ? hold & ShoulderTaps.Holdable : 0;
    }

    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var now = settings();
        var hold = FieldKeys.HoldButtons.From(now);
        var button = FieldKeys.FollowQuestButton.From(now);
        var held = hold != 0 && button != 0 && (buttons & (hold | button)) == (hold | button);
        return Read(pad, held) ? buttons & ~button : buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var key = FieldKeys.FollowQuestKey.From(settings());
        var held = key != 0 && keys.Contains(key);
        return Read(KeyPress.KeyboardSource, held) ? [.. keys.Where(each => each != key)] : keys;
    }

    // Records what the source holds, acts on a press, and says whether to keep the held binding from the game: while
    // the list is up.
    private bool Read(int source, bool held)
    {
        bool pressed;
        lock (gate)
        {
            pressed = press.Update(source, held);
        }
        if (!held || focus()?.Focused() is not { } quest)
        {
            return false;
        }
        if (pressed)
        {
            speech.Announce(new Announcement(follow.Toggle(quest.Quest, quest.Name), Interrupt: true) { Kind = SpeechKind.Key });
        }
        return true;
    }

    private bool Up() => focus()?.Focused() is not null;
}
