using Metaphor.Core.Navigation;
using Metaphor.Features.Field;

namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The field's background reads on the context's scheduler (#1871): each source's read waits on the scheduler
/// it is given, so a virtual walk runs it between frames; the game keeps the thread pool.</summary>
[Trait("Category", "Unit")]
public sealed class BackgroundSeamTests
{
    // An archive with none of the files asked for: each read ends at once, finding nothing.
    private static readonly Func<Stream> Empty = () => TestCpk.Archive();

    public static TheoryData<string> Sources => ["icon points", "exits", "examine points", "trigger volumes", "minimap frames", "navmeshes"];

    [Theory]
    [MemberData(nameof(Sources))]
    public void EachSourcesReadWaitsForTheSchedulerItIsGiven(string source)
    {
        var scheduler = new FrameScheduler();
        var loading = Start(source, scheduler);

        Assert.True(loading());
        Assert.Equal(0, scheduler.Ran);
        scheduler.RunPending();

        Assert.False(loading());
        Assert.InRange(scheduler.Ran, 1, int.MaxValue);
    }

    [Fact]
    public void TheGameKeepsTheThreadPoolAndAWalkHandsItsOwn()
    {
        Assert.Same(TaskScheduler.Default, FakeReads.Make().Background);

        using var walk = VirtualField.Start(TestMaps.Corridor);

        Assert.Same(walk.Background, walk.Composed.Context.Background);
    }

    // Starts source's read on scheduler; the returned check says whether it is still running.
    private static Func<bool> Start(string source, TaskScheduler scheduler)
    {
        switch (source)
        {
            case "icon points":
                var points = MapIconPointSource.FromArchive(Empty, _ => { }, scheduler);
                _ = points.For(1, 1);
                return () => points.Loading(1, 1);
            case "exits":
                var exits = FieldExitSource.FromArchive(Empty, _ => { }, scheduler);
                _ = exits.For(1, 1);
                return () => exits.Loading(1, 1);
            case "examine points":
                var examine = ExaminePointSource.FromArchive(Empty, _ => { }, scheduler);
                return () => examine.For(1, 1) is null && scheduler is FrameScheduler { Ran: 0 };
            case "trigger volumes":
                var volumes = TriggerVolumeSource.FromArchive(Empty, _ => { }, scheduler);
                return () => volumes.For(1, 1) is null && scheduler is FrameScheduler { Ran: 0 };
            case "minimap frames":
                var frames = MiniMapFrameSource.FromArchive(Empty, _ => { }, scheduler);
                return () => frames.Loading;
            default:
                var meshes = new NavMeshSource(Empty, _ => { }, background: scheduler);
                var load = meshes.Load(1, 1)!;
                return () => !load.IsCompleted;
        }
    }
}
