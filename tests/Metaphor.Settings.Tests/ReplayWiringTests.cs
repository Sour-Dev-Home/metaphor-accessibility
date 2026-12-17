using Metaphor.Core.Messages;
using Metaphor.Core.Settings;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>What the composed mod hands its parts so a replay can run them (#1991): the scheduler for archive reads, and
/// the mod's clock.</summary>
[Trait("Category", "Unit")]
public sealed class ReplayWiringTests
{
    // ReplayFidelityTests tests each source on its own; this is what the composed mod gives them. A table the thread pool reads
    // lands at a different entry in each replay.
    [Fact]
    public void EveryArchiveReadTheComposedModStartsIsOnTheGivenScheduler()
    {
        var scheduler = new FrameScheduler();
        var elsewhere = 0;
        var here = 0;
        ReplayFidelityTests.Record([], composed =>
        {
            foreach (var control in composed.Context.Controls)
            {
                _ = control.Pad(0, 0, true);
                _ = control.Keys([]);
            }
            composed.Events.Compiled(new MessageFileCompiled(
                "field/f100.msg", 7, "@MES_a\n{\n<NS>Ada<NE>\n<PVOICE \"a\">The gate is open.\n<WAIT>\n}\n"));
            composed.Events.Requested(new LineRequested(0, "MES_a"));
            composed.Events.Shown(new LineShown(0, MessageLibrary.LabelHash("MES_a")));
            _ = composed.Context.ItemName(1);
            scheduler.RunPending();
        }, reads => reads with
        {
            Background = scheduler,
            VoiceLanguage = () => VoiceLanguage.English,
            OpenArchive = () =>
            {
                _ = TaskScheduler.Current == scheduler ? Interlocked.Increment(ref here) : Interlocked.Increment(ref elsewhere);
                return TestCpk.Archive();
            },
        }, testing: true);

        Assert.Equal((14, 0), (here, elsewhere));
    }

    // Timed by the system's clock, these would answer by how fast the replay runs.
    [Fact]
    public void ThePopUpsAndRewardGrantsAreTimedByTheModsClock()
    {
        var now = 1000L;
        ReplayFidelityTests.Record([], composed =>
        {
            var tutorials = composed.Context.Find<TutorialPopups>()!;
            var stories = composed.Context.Find<StoryPopups>()!;
            var asked = 0;
            Assert.True(Asks(() => _ = tutorials.OnScreen), "tutorials");
            Assert.True(Asks(() => _ = stories.OnScreen), "stories");
            Assert.True(Asks(() => composed.Context.FieldRewardGrants.Granted(new([new(1, 1)]))), "grants");

            bool Asks(Action act)
            {
                asked = clockReads;
                act();
                return clockReads > asked;
            }
        }, reads => reads with
        {
            Clock = () =>
            {
                clockReads++;
                return now;
            },
        });
    }

    private int clockReads;
}
