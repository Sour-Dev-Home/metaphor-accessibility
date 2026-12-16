namespace Metaphor.Core;

/// <summary>Runs an archive read off the game's thread, on the scheduler the composition hands over
/// (<see cref="Features.FeatureContext.Background"/>): exactly <c>Task.Run</c> on the thread pool in the game. A replay
/// (#1991) hands one it runs between entries, so a table is there at the same entry on every run.</summary>
public static class BackgroundLoad
{
    /// <summary>Runs <paramref name="load"/> on <paramref name="background"/>, the thread pool when null.</summary>
    public static Task Run(TaskScheduler? background, Action load) => Task.Factory.StartNew(
        load, CancellationToken.None, TaskCreationOptions.DenyChildAttach, background ?? TaskScheduler.Default);

    /// <summary>Runs <paramref name="load"/>, which gives a value, on <paramref name="background"/>.</summary>
    public static Task<T> Run<T>(TaskScheduler? background, Func<T> load) => Task.Factory.StartNew(
        load, CancellationToken.None, TaskCreationOptions.DenyChildAttach, background ?? TaskScheduler.Default);
}
