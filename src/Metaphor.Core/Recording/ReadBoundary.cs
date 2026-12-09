namespace Metaphor.Core.Recording;

/// <summary>Where a game read crosses into the mod (#1872, ADR 0035): the recorded reads' decorators ask it for each
/// value. Recording, it reads the game and writes the value down; replaying, it answers from the recording and never
/// calls the game.</summary>
public interface IReadBoundary
{
    /// <summary>The value of the read <paramref name="name"/> with <paramref name="args"/> (a JSON array, or null for
    /// none); <paramref name="live"/> reads the game.</summary>
    T Read<T>(string name, string? args, Func<T> live);

    /// <summary>As <see cref="Read{T}"/>, for a value that is the player's own (the name they typed, #585): recording,
    /// the mod gets the live value but the recording <paramref name="standIn"/>, made from it.</summary>
    T ReadPrivate<T>(string name, string? args, Func<T> live, Func<T, T> standIn);
}

/// <summary>The boundary while the game runs: each read goes to the game, and its value to the recorder.</summary>
public sealed class RecordingBoundary(IRecorder recorder) : IReadBoundary
{
    /// <inheritdoc/>
    public T Read<T>(string name, string? args, Func<T> live)
    {
        ArgumentNullException.ThrowIfNull(live);
        return recorder.Read(name, args, live());
    }

    /// <inheritdoc/>
    public T ReadPrivate<T>(string name, string? args, Func<T> live, Func<T, T> standIn)
    {
        ArgumentNullException.ThrowIfNull(live);
        ArgumentNullException.ThrowIfNull(standIn);
        var value = live();
        recorder.Read(name, args, standIn(value));
        return value;
    }
}
