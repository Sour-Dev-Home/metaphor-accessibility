using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The first battle's tip (#1099): said once, queued, only once a battle is on, and naming the wheel's keys as
/// bound now and the hold time as set.</summary>
[Trait("Category", "Unit")]
public sealed class FirstBattleTipTests
{
    private readonly RecordingAnnouncer said = new();
    private readonly ManualTime time = new();
    private readonly Scene scene = new();
    private string? file;

    private ModSettings Current => ModSettings.Parse(file, SettingCatalogue.Empty, _ => { });

    private bool Write(IReadOnlyList<string> path, string value)
    {
        file = SettingsText.Set(file, path, value);
        return file is not null;
    }

    private FirstBattleTip Tip() =>
        new(scene, new TipStore(() => Current, Write), () => Current, said, time);

    private void Frames(FirstBattleTip tip, long milliseconds)
    {
        for (var at = 0L; at < milliseconds; at += 50)
        {
            time.Advance(50);
            tip.Pad(0, 0, made: true);
        }
    }

    [Fact]
    public void NothingIsSaidOutsideABattle()
    {
        var tip = Tip();

        Frames(tip, 3_000);

        Assert.Empty(said.Said);
    }

    // #2490: held back by a voice, it is said only if the battle still runs.
    [Fact]
    public void ItFitsOnlyInABattle()
    {
        scene.On = true;
        Frames(Tip(), 3_000);
        var tip = Assert.Single(said.Said).Tip!;

        Assert.True(tip.Fits());
        scene.On = false;
        Assert.False(tip.Fits());
    }

    [Fact]
    public void TheFirstBattleSaysTheWheelQueuedAndOnlyOnce()
    {
        var tip = Tip();
        scene.On = true;

        Frames(tip, 3_000);
        scene.On = false;
        Frames(tip, 3_000);
        scene.On = true;
        Frames(tip, 3_000);

        var line = Assert.Single(said.Said);
        Assert.False(line.Interrupt);
        Assert.Equal(
            "In battle, F6 or 9, or LB with D-pad left on the pad says the command wheel, and so does holding R3 for 400 " +
            "milliseconds.", line.Text);
    }

    [Fact]
    public void ALaterLaunchDoesNotSayItAgain()
    {
        scene.On = true;
        Frames(Tip(), 3_000);

        Frames(Tip(), 3_000);

        Assert.Single(said.Said);
    }

    [Fact]
    public void TheTipNamesTheCurrentBindingsAndHoldTime()
    {
        file = """
            { "keys": { "battle": { "commandWheelKey": "G", "commandWheelButton": "none",
              "commandWheelHoldButton": "LS" } }, "limits": { "battle": { "commandWheelHold": 700 } } }
            """;
        var tip = Tip();
        scene.On = true;

        Frames(tip, 3_000);

        Assert.Equal(
            "In battle, G or 9 says the command wheel, and so does holding L3 for 700 milliseconds.",
            Assert.Single(said.Said).Text);
    }

    private sealed class Scene : IBattleScene
    {
        public bool On { get; set; }

        public bool InBattle() => On;
    }
}
