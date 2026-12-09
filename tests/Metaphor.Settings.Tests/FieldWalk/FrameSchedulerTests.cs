using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Navigation;
using Metaphor.Features.Field;

namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The walk's frame scheduler and the mod's async reads on it (#1871, #1880's review): an awaited read comes
/// back to the scheduler, and a wait on an unwrapped task goes through <see cref="FrameScheduler.RunUntil"/>, never a
/// blocking <c>Wait</c>.</summary>
[Trait("Category", "Unit")]
public sealed class FrameSchedulerTests
{
    [Fact]
    public async Task MapEdgesFinishesOnTheFrameSchedulerAfterItsNavReadEnds()
    {
        var scheduler = new FrameScheduler();
        var read = new TaskCompletionSource<WalkGraph?>();
        var edges = new MapEdges(_ => (1, 1), (_, _) => read.Task, work => OnAsync(work, scheduler));
        var found = edges.For(7);
        scheduler.RunPending();

        // The nav read ends on a pool thread: the rest of the load must wait for the next frame, not run there.
        await Task.Run(() => read.SetResult(null));

        Assert.False(found.IsCompleted);
        scheduler.RunPending();
        Assert.True(found.IsCompletedSuccessfully);
    }

    [Fact]
    [SuppressMessage("Usage", "xUnit1031", Justification = "The blocking wait is what the test shows fails.")]
    public void ABlockingWaitOnAnUnwrappedTaskNeverRunsItButRunUntilDoes()
    {
        var scheduler = new FrameScheduler();
        var unwrapped = OnAsync(() => Task.FromResult(3), scheduler);

        // The proxy Unwrap returns is no task of the scheduler's, so a wait can't run the work inline: on the walk's
        // thread it would hang for good.
        Assert.False(unwrapped.Wait(50));
        scheduler.RunUntil(unwrapped);

        Assert.True(unwrapped.IsCompletedSuccessfully);
    }

    [Fact]
    public void RunUntilSaysSoWhenNothingQueuedCanFinishTheTask()
    {
        var scheduler = new FrameScheduler();
        var never = new TaskCompletionSource().Task;

        var error = Assert.Throws<InvalidOperationException>(() => scheduler.RunUntil(never));

        Assert.Contains("nothing queued", error.Message, StringComparison.Ordinal);
    }

    // The shape BackgroundRun.OnAsync gives MapEdges in the mod.
    private static Task<T> OnAsync<T>(Func<Task<T>> work, TaskScheduler scheduler) =>
        Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.DenyChildAttach, scheduler).Unwrap();
}
