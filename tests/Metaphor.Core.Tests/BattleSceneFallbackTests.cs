using Metaphor.Core.Battle;

namespace Metaphor.Core.Tests;

// #1254: the Trove Imitec battle of the 2026-12-01 log read class=none for the whole battle (the field scene was gone,
// 1,012,348 to 1,266,699 ms), while the battle package's update kept running (its log lines at 1,012,374 to
// 1,264,783 ms). A battle with no field scene counts as a battle while the package update has run lately.
public class BattleSceneFallbackTests
{
    private long now = 1_012_348;

    private BattleHeartbeat Heartbeat() => new(() => now);

    [Fact]
    public void NoFieldSceneWithThePackageRunningIsABattle()
    {
        var heartbeat = Heartbeat();
        now = 1_012_374;
        heartbeat.Beat();
        now = 1_012_464;

        Assert.True(BattleScene.IsBattle(null, heartbeat.Running()));
    }

    [Fact]
    public void NoFieldSceneWithoutThePackageIsNoBattle()
    {
        // The title screen before the first load: class=none from 7,138 ms and no package update until 165,589 ms.
        now = 7_138;

        Assert.False(BattleScene.IsBattle(null, Heartbeat().Running()));
    }

    [Fact]
    public void ThePackageStoppingEndsTheBattle()
    {
        var heartbeat = Heartbeat();
        now = 1_264_783;
        heartbeat.Beat();
        now = 1_264_783 + BattleHeartbeat.RunningForMilliseconds + 1;

        Assert.False(BattleScene.IsBattle(null, heartbeat.Running()));
    }

    [Fact]
    public void AFieldSceneThatIsNotTheBattleSceneStaysNoBattle()
    {
        // A field scene read wins over the package: only a missing scene falls back to it.
        Assert.False(BattleScene.IsBattle("fldScene_Idle@fld@app", packageRunning: true));
        Assert.False(BattleScene.IsBattle("fldScene_LoadResource@fld@app", packageRunning: true));
        Assert.True(BattleScene.IsBattle("fldScene_CmdBattle@fld@app", packageRunning: false));
    }
}
