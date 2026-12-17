namespace Metaphor.Core.Messages;

/// <summary>The line the game's message window holds, as the game's own "is this message free" test (<c>0x9ea030</c>)
/// reads it: the line's state, its choice's state, and the count-down to its close, which is -1 until the line is done
/// (docs/findings/early-line-request-is-deferred-static.md, game build 548ddc95… (Steam build 18330018)).</summary>
public readonly record struct WindowLine(int State, int Choice, int Closing)
{
    /// <summary>Where each is in the line's object; <see cref="Length"/> covers them all.</summary>
    public const int StateOffset = 0x48;

    /// <inheritdoc cref="StateOffset"/>
    public const int ClosingOffset = 0x68;

    /// <inheritdoc cref="StateOffset"/>
    public const int ChoiceOffset = 0x78;

    /// <summary>The bytes of the line's object read, from its start.</summary>
    public const int Length = ChoiceOffset + sizeof(int);

    /// <summary>Whether the line is still up: its voice or the player has not finished it, so a line asked for now may
    /// wait seconds for it. False once it is closing, when the next line follows within about 0.1 s.</summary>
    public bool StillUp => (State != 0 || Choice != 0) && Closing < 0;

    /// <summary>The state in <paramref name="line"/>, the first <see cref="Length"/> bytes of a line's object.</summary>
    public static WindowLine From(ReadOnlySpan<byte> line) => new(
        BitConverter.ToInt32(line[StateOffset..]), BitConverter.ToInt32(line[ChoiceOffset..]),
        BitConverter.ToInt32(line[ClosingOffset..]));
}
