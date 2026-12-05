using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Tests.Cues;

/// <summary>The report log names each one-shot cue played and lists the recent ones at F8 marks (#1671).</summary>
[Trait("Category", "Unit")]
public sealed class CueTrailTests : IDisposable
{
    private readonly StringWriter text = new();
    private long now = 10_000;

    public void Dispose() => text.Dispose();

    [Fact]
    public void ACuePlayedIsLoggedWithItsFields()
    {
        var report = new ReportLog(text, () => 0, []);
        var trail = new CueTrail(report, () => now, () => 3);
        var sample = CueSample.FromSamples("enemy-noticed-c.wav", [.. Enumerable.Repeat(0.5f, 441)]);

        trail.Played(Cue.EnemyNoticed, -0.5, 40, sample);

        Assert.Contains(
            "cue name=EnemyNoticed soundSet=C side=left pan=-0.5 volume=40 file=enemy-noticed-c.wav", Written(report),
            StringComparison.Ordinal);
    }

    [Fact]
    public void AMarkListsTheCuesOfTheLastFiveSecondsOnly()
    {
        var report = new ReportLog(text, () => 0, []);
        var trail = new CueTrail(report, () => now, () => 1);
        trail.Played(Cue.EnemyHit, 0, 50, null);
        now += 6000;
        trail.Played(Cue.AllyHit, 0.9, 50, null);
        now += 2000;

        report.Mark(1);

        Assert.Contains("mark cues number=1 last5s=AllyHit@-2.0s", Written(report), StringComparison.Ordinal);
    }

    [Fact]
    public void AMarkWithNoRecentCueSaysNone()
    {
        var report = new ReportLog(text, () => 0, []);
        _ = new CueTrail(report, () => now, () => 1);

        report.Mark(2);

        Assert.Contains("mark cues number=2 last5s=none", Written(report), StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutAReportLogACueIsPlayedAndNothingIsLogged()
    {
        var device = new FakeWaveDevice { Instant = true };
        using (var player = new CuePlayer(device, () => ModSettings.Defaults, _ => { }))
        {
            player.Play(Cue.EnemyHit);
        }

        Assert.Single(device.Opened);
        Assert.Equal("", text.ToString());
    }

    [Fact]
    public void ACuePlayerReportsEachCueItAccepts()
    {
        var report = new ReportLog(text, () => 0, []);
        var trail = new CueTrail(report, () => now, () => 1);
        var device = new FakeWaveDevice { Instant = true };
        using (var player = new CuePlayer(device, () => ModSettings.Defaults, _ => { }, trail))
        {
            player.Play(Cue.EnemyHit, 0.8);
        }

        var written = Written(report);
        Assert.Contains("cue name=EnemyHit soundSet=A side=right", written, StringComparison.Ordinal);
        Assert.Contains("file=none", written, StringComparison.Ordinal);
    }

    [Fact]
    public void HeldTonesAndCuesTurnedOffAreNotLogged()
    {
        var report = new ReportLog(text, () => 0, []);
        var trail = new CueTrail(report, () => now, () => 1);
        var device = new FakeWaveDevice { Instant = true };
        using (var player = new CuePlayer(device, () => ModSettings.Defaults with { SoundCues = false }, _ => { }, trail))
        {
            player.Play(Cue.EnemyHit);
            player.Hold(ToneChannel.Sonar, new HeldTone(440, 0, 50));
        }

        Assert.DoesNotContain("cue name=", Written(report), StringComparison.Ordinal);
    }

    [Fact]
    public void AMarkListsAtMostTheLastFiveCuesAndACentredCueSaysCentre()
    {
        var report = new ReportLog(text, () => 0, []);
        var trail = new CueTrail(report, () => now, () => 1);
        for (var i = 0; i < 8; i++)
        {
            trail.Played(i == 7 ? Cue.AllyHit : Cue.EnemyHit, 0, 50, null);
            now += 100;
        }

        report.Mark(3);

        var written = Written(report);
        Assert.Contains("side=centre", written, StringComparison.Ordinal);
        var marked = written.Split('\n').Single(l => l.Contains("mark cues", StringComparison.Ordinal));
        Assert.Equal(5, marked.Split(',').Length);
    }

    private string Written(ReportLog report)
    {
        Assert.True(report.WaitForWrites(TimeSpan.FromSeconds(10)));
        return text.ToString();
    }
}
