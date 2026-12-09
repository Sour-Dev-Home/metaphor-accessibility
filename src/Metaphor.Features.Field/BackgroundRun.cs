namespace Metaphor.Features.Field;

/// <summary>The field's background reads on <see cref="Core.Features.FeatureContext.Background"/> (#1871), in the
/// shapes their sources take. On <see cref="TaskScheduler.Default"/> each is exactly <c>Task.Run</c>: the thread pool,
/// no child tasks attached.</summary>
internal static class BackgroundRun
{
    /// <summary>Runs work returning a value on <paramref name="scheduler"/>.</summary>
    public static Func<Func<T>, Task<T>> On<T>(TaskScheduler scheduler) =>
        work => Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.DenyChildAttach, scheduler);

    /// <summary>Runs work returning a task on <paramref name="scheduler"/>, unwrapped.</summary>
    public static Func<Func<Task<T>>, Task<T>> OnAsync<T>(TaskScheduler scheduler) =>
        work => Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.DenyChildAttach, scheduler).Unwrap();

    /// <summary>Runs work with no value on <paramref name="scheduler"/>.</summary>
    public static Func<Action, Task> Actions(TaskScheduler scheduler) =>
        work => Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.DenyChildAttach, scheduler);
}
