using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks Key Configuration's "press a key" prompt when a rebind starts (#564): the message the game fetches
/// by one of the prompt serials (<see cref="KeyConfigTable.PromptSerials"/>) while the page has the focus, said once until
/// the page's cursor moves again. The game runs no cursor input while it waits for the key. The page fetches its prompt
/// again when the clash dialog over it closes, before its cursor runs: after No it waits again, so that is said too;
/// after Yes the page's own cursor input follows within milliseconds and its speech cuts the prompt off. A fetch after
/// any other screen is not said. The text is looked up at run time, so nothing here is game content. Safe to call from
/// several threads.</summary>
/// <remarks>On game build 548ddc95 (Steam build 18330018): the choice sets the prompt's serial by device tab when a
/// rebind starts (docs/findings/key-config-bindings-and-capture-static.md), and in the 2026-11-21 session the
/// controller's prompt was fetched after each A press that started a rebind and after each clash dialog closed, and at
/// no other time (docs/raw-sources/key-config-capture-session-2026-11-21.md).</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.Menus, MenusFeature.KeyConfigBindings)]
public sealed class KeyConfigPrompt : IScreenObserver, ISerialResolveObserver, IKeyWatcher
{
    /// <summary>Esc's virtual-key code, which ends a rebind (docs/findings/key-config-bindings-and-capture-static.md).</summary>
    private const int EscapeKey = 0x1B;

    private readonly IMessageBySerial serials;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Lock gate = new();
    private bool onPage;
    private bool said;

    /// <summary>Says the prompt through <paramref name="announcer"/>, its text from <paramref name="serials"/>.</summary>
    public KeyConfigPrompt(IMessageBySerial serials, IAnnouncer announcer, TextCleaner cleaner)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.serials = serials;
        this.announcer = announcer;
        this.cleaner = cleaner;
    }

    /// <summary>Only while Key Configuration has the focus.</summary>
    public bool Listening
    {
        get
        {
            lock (gate)
            {
                return onPage;
            }
        }
    }

    /// <summary>Whether Key Configuration is waiting for a key to bind (#1305): its prompt was fetched and no cursor input
    /// has run since, which the game doesn't while it waits (docs/findings/key-config-bindings-and-capture-static.md,
    /// "No cursor input while waiting"). The press that binds is then not the repeat binding's to take.</summary>
    public bool Waiting
    {
        get
        {
            lock (gate)
            {
                return onPage && said;
            }
        }
    }

    /// <summary>Notes whether Key Configuration has the focus, and that its cursor ran.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        lock (gate)
        {
            if (change.Change != ScreenChange.Left)
            {
                // A yes/no dialog opened over the page (the clash question) keeps it: after No the game waits for a
                // key again and fetches the prompt as the dialog closes.
                onPage = CursorScreens.IdOf(change.ScreenClass) == CursorScreenId.KeyConfig
                    || (onPage && change.ScreenClass == CursorScreens.YesNoDialogClass);
            }
            said = false;
        }
    }

    /// <summary>Esc cancels the rebind (#1753): the page isn't waiting any more, though its cursor hasn't run, and the next
    /// rebind's prompt is said again. [NEEDS VERIFICATION: whether the pad has a cancel button.]</summary>
    public void Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Contains(EscapeKey))
        {
            lock (gate)
            {
                said = false;
            }
        }
    }

    /// <summary>Says a prompt fetched while the page has the focus, once.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (!KeyConfigTable.PromptSerials.Contains(resolve.Serial))
        {
            return;
        }
        lock (gate)
        {
            if (!onPage || said)
            {
                return;
            }
            said = true;
        }
        if (serials.FindBySerial(resolve.Serial) is { } message && cleaner.Clean(message.Text) is { Length: > 0 } text)
        {
            announcer.Announce(new Announcement(text, Interrupt: true));
        }
    }
}
