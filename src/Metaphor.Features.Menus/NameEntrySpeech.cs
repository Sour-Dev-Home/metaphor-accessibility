using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks a name entry screen (#585): its title when the player reaches it, then each character typed or
/// deleted, the confirm step's keys when Enter is pressed, and the game's "name cannot be used" message. The title and the error are the game's own messages, looked up
/// at run time (<see cref="MessageLibrary"/>). Typed characters are the player's name: they go out as private
/// announcements, spoken but never recorded. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 the screen's update shows <c>System_NameEntry_07</c> for the player's own name and
/// <c>System_NameEntry_01</c> for the protagonist's, and <c>System_NameEntry_Error</c> as a kind-1 window line when a
/// name is refused (docs/findings/name-entry-static.md). That the title is up when the first update runs, and that the
/// error reaches the window hook, are <c>[NEEDS VERIFICATION]</c> by ear.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.NameEntry)]
public sealed class NameEntrySpeech : INameEntryObserver, ILineShownObserver, IKeyWatcher, INameEntryScreen
{
    /// <summary>The typing step is up while the screen updated within this long: its update runs once a frame only
    /// while the box takes input (docs/findings/name-entry-static.md), so a few frames' gap means typing ended.</summary>
    public const long TypingMilliseconds = 250;

    /// <summary>The confirm step's hints while a key they name is cleared in Key Configuration.</summary>
    public const string NeutralConfirmHint = "Change the name, or confirm it.";

    /// <summary>Names the keys and pad buttons the confirm step's actions are bound to now (#1506); the defaults' fixed
    /// names when unset.</summary>
    public BoundKeys KeyNames { get; init; } = BoundKeys.Defaults;

    /// <summary>The confirm step's button hints for a pad (#1566): Enter ends typing, then the screen draws Y to change
    /// the name and Menu to confirm by default (heard by the maintainer on #1566, 2026-12-04; the steps' actions 11 and
    /// 6 in docs/findings/name-entry-enter-is-a-window-character.md), said with the buttons bound now (#1506). The
    /// words are the mod's: the drawn hint's message is not resolved.</summary>
    public string PadConfirmHint()
    {
        var change = KeyNames.PadName(GameActions.ChangeName);
        var confirm = KeyNames.PadName(GameActions.Menu);
        return change is KeyWords.Unassigned || confirm is KeyWords.Unassigned
            ? NeutralConfirmHint
            : $"{change} to change the name, {confirm} to confirm.";
    }

    /// <summary>The confirm step's hints for the keyboard, with the keys bound now (#1566): F and Tab by default.
    /// </summary>
    public string KeyboardConfirmHint()
    {
        var change = KeyNames.Name(GameActions.ChangeName);
        var confirm = KeyNames.Name(GameActions.Menu);
        return change is KeyWords.Unassigned or "" || confirm is KeyWords.Unassigned or ""
            ? NeutralConfirmHint
            : $"{change} to change the name, {confirm} to confirm.";
    }

    /// <summary>An Enter pressed this long after the screen's last update isn't on the screen.</summary>
    public const long OnScreenMilliseconds = 1000;

    // Windows' virtual-key code for Enter, which the game's keyboard read lists when held
    // (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
    private const int EnterKey = 0x0D;

    /// <summary>The player's own name entry title.</summary>
    public const string PlayerTitleLabel = "System_NameEntry_07";

    /// <summary>The protagonist's name entry title.</summary>
    public const string ProtagonistTitleLabel = "System_NameEntry_01";

    /// <summary>The message the game shows when it refuses a name.</summary>
    public const string ErrorLabel = "System_NameEntry_Error";

    /// <summary>What is said when the title's message isn't in any compiled file.</summary>
    public const string FallbackTitle = "Name entry";

    /// <summary>An update this long after the last one starts a new visit, so the title is spoken again.</summary>
    public const long VisitGapMilliseconds = 5000;

    // The error's request kind, the first argument of its window request (docs/findings/name-entry-static.md).
    private const int ErrorKind = 1;

    private readonly IMessageLookup messages;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<long> milliseconds;
    private readonly Lock gate = new();
    private long? entry;
    private bool playerName;
    private long lastSeen;
    private string text = "";
    private bool enterHeld;

    public NameEntrySpeech(IMessageLookup messages, IAnnouncer announcer, TextCleaner cleaner, Func<long> milliseconds)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(milliseconds);
        this.messages = messages;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.milliseconds = milliseconds;
    }

    /// <summary>On a new visit, speaks the title, then the box's text if the game filled one in; afterwards speaks what
    /// changed in the box, if anything.</summary>
    public void Observe(NameEntryFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var now = milliseconds();
        List<Announcement> said = [];
        lock (gate)
        {
            var visit = entry != frame.Entry || playerName != frame.PlayerName || now - lastSeen >= VisitGapMilliseconds;
            lastSeen = now;
            if (visit)
            {
                entry = frame.Entry;
                playerName = frame.PlayerName;
                text = frame.Text;
                said.Add(new Announcement(Title(frame.PlayerName), Interrupt: true));
                if (frame.Text.Length > 0)
                {
                    said.Add(new Announcement(frame.Text, Interrupt: false, Private: true));
                }
            }
            else if (frame.Text != text)
            {
                var change = Change(text, frame.Text);
                text = frame.Text;
                if (change is not null)
                {
                    said.Add(new Announcement(change, Interrupt: true, Private: true));
                }
            }
        }
        foreach (var announcement in said)
        {
            announcer.Announce(announcement);
        }
    }

    /// <summary>Whether the screen updated within the last <see cref="OnScreenMilliseconds"/>, so the keys being read
    /// may be the player's name: the keyboard's dev log then gives a count instead of key codes.</summary>
    public bool OnScreen()
    {
        lock (gate)
        {
            return entry is not null && milliseconds() - lastSeen <= OnScreenMilliseconds;
        }
    }

    /// <summary>Whether the prompt up, the last one seen, is the player's own name (the frame's flag).</summary>
    public bool PlayerName()
    {
        lock (gate)
        {
            return playerName;
        }
    }

    /// <summary>Whether the typing step is up: the screen updated within the last <see cref="TypingMilliseconds"/>.
    /// </summary>
    public bool Typing()
    {
        lock (gate)
        {
            return entry is not null && milliseconds() - lastSeen <= TypingMilliseconds;
        }
    }

    /// <summary>How long after the screen's last update its name still answers <see cref="LastName"/>: the
    /// confirmation opened about 1.4 s after Enter in the 2026-12-08 run, and the game's two name prompts were minutes
    /// apart (docs/findings/name-entry-second-prompt-logged.md).</summary>
    public const long NameKeptMilliseconds = 60_000;

    /// <summary>The name last typed, as typed, or null when none: what the name confirmation's <c>&lt;V 0&gt;</c> stands
    /// for (#850). It outlasts the screen, which stops updating once the confirmation opens, for
    /// <see cref="NameKeptMilliseconds"/>, so a later prompt the mod didn't read never gets an earlier prompt's name
    /// (#1789).</summary>
    public string? LastName()
    {
        lock (gate)
        {
            return text.Length == 0 || milliseconds() - lastSeen > NameKeptMilliseconds ? null : text;
        }
    }

    /// <summary>What is said for the name read back while the box is empty.</summary>
    public const string EmptyName = "Empty";

    /// <summary>The name typed so far as it is read back on request (#585), symbols by name, or
    /// <see cref="EmptyName"/>; null when the screen isn't up (<see cref="OnScreen"/>).</summary>
    public string? ReadBack()
    {
        lock (gate)
        {
            if (entry is null || milliseconds() - lastSeen > OnScreenMilliseconds)
            {
                return null;
            }
            return text.Length == 0 ? EmptyName : Spoken(text);
        }
    }

    /// <summary>Says the confirm step's hints with the keyboard's keys when Enter goes down while the screen is up: once
    /// a press, nothing for a held key or away from the screen. The keys reach the game unchanged.</summary>
    public void Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var held = keys.Contains(EnterKey);
        bool pressed;
        lock (gate)
        {
            var up = entry is not null && milliseconds() - lastSeen <= OnScreenMilliseconds;
            pressed = held && !enterHeld && up;
            enterHeld = held;
        }
        if (pressed)
        {
            announcer.Announce(new Announcement(KeyboardConfirmHint(), Interrupt: true));
        }
    }

    /// <summary>Speaks the game's refusal of a name when its window line is shown.</summary>
    public void Observe(LineShown line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (line.Kind == ErrorKind && messages.FindByLabelHash(line.LabelHash) is { Label: ErrorLabel } message &&
            Clean(message.Text) is { Length: > 0 } error)
        {
            announcer.Announce(new Announcement(error, Interrupt: true));
        }
    }

    /// <summary>What to say when the box goes from <paramref name="before"/> to <paramref name="after"/>: the characters
    /// added, or "deleted" and the characters removed, a lone space said as "space"; null when nothing changed. An edit
    /// in the middle is found from the common start and end.</summary>
    public static string? Change(string before, string after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        var start = 0;
        while (start < before.Length && start < after.Length && before[start] == after[start])
        {
            start++;
        }
        var end = 0;
        while (end < before.Length - start && end < after.Length - start &&
               before[before.Length - 1 - end] == after[after.Length - 1 - end])
        {
            end++;
        }
        var added = after[start..(after.Length - end)];
        var removed = before[start..(before.Length - end)];
        if (added.Length > 0)
        {
            return Spoken(added);
        }
        return removed.Length > 0 ? "deleted " + Spoken(removed) : null;
    }

    /// <summary>How a character that isn't a letter or digit is said. A screen reader at its default symbol level drops
    /// a lone punctuation mark, so "/" typed alone was silent (the maintainer, by ear, on #593, 2026-11-21).</summary>
    private static string SymbolName(char character) => character switch
    {
        ' ' => "space",
        '.' => "period",
        ',' => "comma",
        '-' => "hyphen",
        '\'' => "apostrophe",
        '!' => "exclamation mark",
        '?' => "question mark",
        '/' => "slash",
        '\\' => "backslash",
        ':' => "colon",
        ';' => "semicolon",
        '"' => "quote",
        '&' => "ampersand",
        '@' => "at sign",
        '#' => "number sign",
        '$' => "dollar sign",
        '%' => "percent",
        '^' => "caret",
        '*' => "asterisk",
        '+' => "plus",
        '=' => "equals",
        '_' => "underscore",
        '(' => "left parenthesis",
        ')' => "right parenthesis",
        '[' => "left bracket",
        ']' => "right bracket",
        '{' => "left brace",
        '}' => "right brace",
        '<' => "less than",
        '>' => "greater than",
        '~' => "tilde",
        '`' => "grave accent",
        '|' => "vertical bar",
        '·' or '・' => "middle dot",
        _ => UnknownSymbol,
    };

    /// <summary>What is said for a character that is neither a letter nor a digit and isn't in the table.</summary>
    public const string UnknownSymbol = "symbol";

    // Letters and digits as they are; every other character by name, each name set apart by spaces.
    private static string Spoken(string characters)
    {
        if (characters.All(char.IsLetterOrDigit))
        {
            return characters;
        }
        var words = new List<string>();
        var run = new System.Text.StringBuilder();
        foreach (var character in characters)
        {
            if (char.IsLetterOrDigit(character))
            {
                run.Append(character);
                continue;
            }
            if (run.Length > 0)
            {
                words.Add(run.ToString());
                run.Clear();
            }
            words.Add(SymbolName(character));
        }
        if (run.Length > 0)
        {
            words.Add(run.ToString());
        }
        return string.Join(' ', words);
    }

    private string Title(bool player) =>
        Clean(messages.Find(player ? PlayerTitleLabel : ProtagonistTitleLabel)?.Text ?? "") is { Length: > 0 } title
            ? title
            : FallbackTitle;

    // A message's lines, cleaned of tags, empty ones dropped, joined by spaces.
    private string Clean(string message) =>
        string.Join(' ', message.Split('\n').Select(cleaner.Clean).Where(line => line.Length > 0));
}
