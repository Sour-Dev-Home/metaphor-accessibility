using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The tips' poll on each input read (#1109): the menus' keys tip is heard once spoken in full, and said again
/// on the next opening when cut off.</summary>
[Trait("Category", "Unit")]
public sealed class TipTicksTests
{
    private static readonly Screen Main = new("Main menu", "RootMenuChoice@ope@ui@app");

    private readonly RecordingAnnouncer said = new();
    private readonly FakeSettingsFile file = new();
    private readonly Progress progress = new();
    private readonly StepClock clock = new();
    private bool open = true;

    private TipStore Tips() => new(() => file.Current, file.Set, progress, clock);

    private void Open(TipStore tips)
    {
        open = true;
        new MenuKeysOnOpen(() => "Keys in menus.", said, () => open, TitleMenuFocus.Screen, tips)
            .Observe(new ScreenEvent(ScreenChange.Entered, Main, Main.ScreenClass, Index: 0));
    }

    private void Frames(TipTicks ticks, bool speaking, TimeSpan forHowLong)
    {
        progress.Speaking = speaking;
        for (var at = TimeSpan.Zero; at <= forHowLong; at += TipStore.PollInterval)
        {
            clock.Advance(TipStore.PollInterval);
            Assert.Equal([7], ticks.Keys([7]));
        }
    }

    [Fact]
    public void TheKeysTipSpokenToTheEndIsHeardAndInputPassesUntouched()
    {
        var tips = Tips();
        var ticks = new TipTicks(tips);
        progress.Speaking = true;
        Open(tips);

        Frames(ticks, speaking: true, TimeSpan.FromSeconds(1));
        Frames(ticks, speaking: false, TipStore.QuietTime);

        Assert.Equal(5, ticks.Pad(0, 5, made: true));
        Assert.True(file.Current.HasHeardTip(MenuKeysOnOpen.TipId));
    }

    [Fact]
    public void TheKeysTipCutOffIsSaidAgainOnTheNextOpening()
    {
        var tips = Tips();
        var ticks = new TipTicks(tips);
        progress.Speaking = true;
        Open(tips);
        Frames(ticks, speaking: true, TimeSpan.FromSeconds(1));
        progress.Cuts++;
        Frames(ticks, speaking: false, TipStore.QuietTime);
        Assert.False(file.Current.HasHeardTip(MenuKeysOnOpen.TipId));

        clock.Advance(TipStore.RetryAfter);
        Open(tips);

        Assert.Equal(["Keys in menus.", "Keys in menus."], said.Said.Select(line => line.Text));
    }

    private sealed class Progress : ISpeechProgress
    {
        public bool? Speaking { get; set; }
        public long Cuts { get; set; }

        public bool? IsSpeaking() => Speaking;
    }

    private sealed class StepClock : TimeProvider
    {
        private long ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => ticks;

        public void Advance(TimeSpan by) => ticks += by.Ticks;
    }
}
