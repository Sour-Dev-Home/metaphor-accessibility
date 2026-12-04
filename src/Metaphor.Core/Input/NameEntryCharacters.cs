namespace Metaphor.Core.Input;

/// <summary>The characters the mod's on-screen keyboard (#870) hands the name entry screen, ADR 0028's <c>WM_CHAR</c>
/// row: each is one character message to the game's window, the path a real key's typing takes
/// (docs/findings/name-entry-enter-is-a-window-character.md, game build 548ddc95, Steam 18330018). The game's text
/// handler appends a printable character, deletes the last on <see cref="Backspace"/> and ends typing on
/// <see cref="Enter"/>. A character goes out only while its setting is on and the screen's typing step is up, and only
/// from the short list a name is typed from (<see cref="Allowed"/>). The hook layer attaches the sender once its hook on
/// the game's window is live, which the loader does only on a build the hook names, so on any other build nothing is
/// ever sent. Holds no character: what is posted is the player's name, which is never kept or logged here.</summary>
public sealed class NameEntryCharacters
{
    /// <summary>The character the game's handler takes as deleting the last one: Backspace, code 8.</summary>
    public const char Backspace = '\b';

    /// <summary>The character the game's handler takes as the end of typing: Enter, code 0x0D.</summary>
    public const char Enter = '\r';

    private readonly Func<bool> typing;
    private readonly Func<bool> on;
    private Func<char, bool>? send;

    /// <summary>Posts while <paramref name="on"/> (its setting) and <paramref name="typing"/> (the name entry's typing
    /// step is up) both say so.</summary>
    public NameEntryCharacters(Func<bool> typing, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(typing);
        ArgumentNullException.ThrowIfNull(on);
        this.typing = typing;
        this.on = on;
    }

    /// <summary>Whether a sender is attached, so a post can reach the game.</summary>
    public bool Attached => Volatile.Read(ref send) is not null;

    /// <summary>Whether <paramref name="character"/> may be posted: an ASCII letter or digit, a space, a dash, an
    /// apostrophe or a full stop (the keyboard's keys), <see cref="Backspace"/> or <see cref="Enter"/>.</summary>
    public static bool Allowed(char character) =>
        char.IsAsciiLetterOrDigit(character) || character is ' ' or '-' or '\'' or '.' or Backspace or Enter;

    /// <summary>Called by the hook layer once its hook on the game's window is live: <paramref name="sender"/> posts one
    /// character message and says whether it went out.</summary>
    public void Attach(Func<char, bool> sender)
    {
        ArgumentNullException.ThrowIfNull(sender);
        Volatile.Write(ref send, sender);
    }

    /// <summary>Posts <paramref name="character"/> to the game and says whether it went out: never one not
    /// <see cref="Allowed"/>, nor while the setting is off, the typing step isn't up or no sender is attached.</summary>
    public bool Post(char character) =>
        Allowed(character) && on() && typing() && Volatile.Read(ref send) is { } sender && sender(character);
}
