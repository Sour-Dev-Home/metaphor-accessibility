using Metaphor.Core.Announcements;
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
public sealed class KeyConfigPrompt : IScreenObserver, ISerialResolveObserver
{
    // The yes/no dialog's class on build 548ddc95 (docs/raw-sources/key-config-restore-defaults-session-2026-11-21.md).
    private const string DialogClass = "YesNoChoiceSample@ope@ui@app";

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
                onPage = change.ScreenClass == SettingsPages.KeyConfigClass
                    || (onPage && change.ScreenClass == DialogClass);
            }
            said = false;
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
