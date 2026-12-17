using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The field pauses while the mod's settings menu is open in free roam (#955): slot 4's rate goes to 0.0,
/// forced on the first field frame and unforced after, so the game's own check rewrites it only after a reset; and back
/// to 1.0, forced, once on the first frame it isn't wanted, whichever way it stopped. Each call is recorded as the
/// float the setter reads from <c>xmm1</c>'s low half, then whether it was forced.</summary>
[Trait("Category", "Unit")]
public sealed class SettingsFieldPauseTests
{
    private const string Pause0 = "0 forced";
    private const string Hold0 = "0";
    private const string Back1 = "1 forced";

    private readonly List<string> calls = [];
    private bool settingOn = true;
    private bool menuOpen;
    private bool freeRoam = true;
    private Exception? readFails;

    private SettingsFieldPause Pause() => new(() =>
    {
        if (readFails is not null)
        {
            throw readFails;
        }
        return settingOn && menuOpen && freeRoam;
    });

    private void Record(double rateInXmm1, bool force)
    {
        var bits = BitConverter.DoubleToInt64Bits(rateInXmm1);
        Assert.Equal(0, bits >> 32);
        var rate = BitConverter.Int32BitsToSingle((int)bits);
        var text = rate.ToString(System.Globalization.CultureInfo.InvariantCulture);
        calls.Add(force ? text + " forced" : text);
    }

    [Fact]
    public void PausesForcedOnTheFirstFieldFrameWithTheMenuOpenInFreeRoam()
    {
        var pause = Pause();
        pause.FieldFrame(Record);
        menuOpen = true;
        pause.FieldFrame(Record);

        Assert.Equal([Pause0], calls);
        Assert.True(pause.Paused);
    }

    [Fact]
    public void ReassertsThePauseUnforcedEachLaterFrameSoAResetUnderTheMenuIsUndone()
    {
        var pause = Pause();
        menuOpen = true;
        pause.FieldFrame(Record);
        pause.FieldFrame(Record);
        pause.FieldFrame(Record);

        Assert.Equal([Pause0, Hold0, Hold0], calls);
    }

    [Fact]
    public void DoesNotPauseOutsideFreeRoam()
    {
        var pause = Pause();
        menuOpen = true;
        freeRoam = false;
        pause.FieldFrame(Record);

        Assert.Empty(calls);
        Assert.False(pause.Paused);
    }

    [Fact]
    public void DoesNotPauseWithTheSettingOff()
    {
        var pause = Pause();
        menuOpen = true;
        settingOn = false;
        pause.FieldFrame(Record);

        Assert.Empty(calls);
    }

    [Fact]
    public void LeavesTheRateAloneWhenItNeverPaused()
    {
        var pause = Pause();
        pause.FieldFrame(Record);
        pause.FieldFrame(Record);

        Assert.Empty(calls);
    }

    private SettingsFieldPause Logged(List<string> lines) => new(() => settingOn && menuOpen && freeRoam, lines.Add);

    [Fact]
    public void LogsOnWithTheSlotOnceAndOffOnceNotPerFrame()
    {
        var lines = new List<string>();
        var pause = Logged(lines);
        pause.FieldFrame(Record);
        menuOpen = true;
        pause.FieldFrame(Record);
        pause.FieldFrame(Record);
        Assert.Equal(["field pause: on slot=4"], lines);

        menuOpen = false;
        pause.FieldFrame(Record);
        pause.FieldFrame(Record);

        Assert.Equal(["field pause: on slot=4", "field pause: off"], lines);
    }

    [Fact]
    public void LogsOffWhenFreeRoamEndsUnderTheMenu()
    {
        var lines = new List<string>();
        var pause = Logged(lines);
        menuOpen = true;
        pause.FieldFrame(Record);
        freeRoam = false;
        pause.FieldFrame(Record);

        Assert.Equal(["field pause: on slot=4", "field pause: off"], lines);
    }

    [Fact]
    public void LogsNothingWhenItNeverPaused()
    {
        var lines = new List<string>();
        Logged(lines).FieldFrame(Record);

        Assert.Empty(lines);
    }

    [Fact]
    public void LogsOffOnlyOnceAFailedRestoreSucceeds()
    {
        var lines = new List<string>();
        var pause = Logged(lines);
        menuOpen = true;
        pause.FieldFrame(Record);
        menuOpen = false;
        Assert.Throws<InvalidOperationException>(() => pause.FieldFrame((_, _) => throw new InvalidOperationException()));
        Assert.Equal(["field pause: on slot=4"], lines);

        pause.FieldFrame(Record);

        Assert.Equal(["field pause: on slot=4", "field pause: off"], lines);
    }

    [Fact]
    public void RestoresOnceWhenTheMenuCloses()
    {
        var pause = Pause();
        menuOpen = true;
        pause.FieldFrame(Record);
        menuOpen = false;
        pause.FieldFrame(Record);
        pause.FieldFrame(Record);

        Assert.Equal([Pause0, Back1], calls);
        Assert.False(pause.Paused);
    }

    [Fact]
    public void PausesForcedAgainWhenTheMenuOpensAgain()
    {
        var pause = Pause();
        menuOpen = true;
        pause.FieldFrame(Record);
        menuOpen = false;
        pause.FieldFrame(Record);
        menuOpen = true;
        pause.FieldFrame(Record);

        Assert.Equal([Pause0, Back1, Pause0], calls);
    }

    [Fact]
    public void RestoresWhenTheSettingIsTurnedOffWithTheMenuOpen()
    {
        var pause = Pause();
        menuOpen = true;
        pause.FieldFrame(Record);
        settingOn = false;
        pause.FieldFrame(Record);

        Assert.Equal([Pause0, Back1], calls);
    }

    [Fact]
    public void RestoresWhenFreeRoamEndsUnderTheMenuAsABattleOrSceneChangeEndsIt()
    {
        var pause = Pause();
        menuOpen = true;
        pause.FieldFrame(Record);
        freeRoam = false;
        pause.FieldFrame(Record);

        Assert.Equal([Pause0, Back1], calls);
    }

    [Fact]
    public void RestoresOnTheFirstFieldFrameBackWhenTheMenuClosedWhileTheFieldWasNotTicking()
    {
        // A battle or another scene stops the field's idle frame; the menu closes meanwhile. The first idle frame back
        // restores the rate before the game's own frame reads it.
        var pause = Pause();
        menuOpen = true;
        pause.FieldFrame(Record);
        menuOpen = false;
        freeRoam = false;
        pause.FieldFrame(Record);

        Assert.Equal([Pause0, Back1], calls);
    }

    [Fact]
    public void RestoresWhenTheWantedReadThrows()
    {
        var pause = Pause();
        menuOpen = true;
        pause.FieldFrame(Record);
        readFails = new InvalidOperationException("unreadable");

        Assert.Throws<InvalidOperationException>(() => pause.FieldFrame(Record));
        Assert.Equal([Pause0, Back1], calls);
        Assert.False(pause.Paused);
    }

    [Fact]
    public void AFailedRestoreIsTriedAgainOnTheNextFrame()
    {
        var pause = Pause();
        menuOpen = true;
        pause.FieldFrame(Record);
        menuOpen = false;

        Assert.Throws<InvalidOperationException>(() => pause.FieldFrame((_, _) => throw new InvalidOperationException()));
        Assert.True(pause.Paused);
        pause.FieldFrame(Record);

        Assert.Equal([Pause0, Back1], calls);
        Assert.False(pause.Paused);
    }

    // One crowd step of a 60th of a second, as the hook asks: held is exactly 0, not held the same bits back.
    private static bool Held(SettingsFieldPause pause)
    {
        var frame = SettingsFieldPause.InLowHalf(1f / 60f);
        var bits = BitConverter.DoubleToInt64Bits(pause.CrowdStepSeconds(frame));
        Assert.Contains(bits, new[] { 0L, BitConverter.DoubleToInt64Bits(frame) });
        return bits == 0;
    }

    private static int HeldSteps(SettingsFieldPause pause, int steps) =>
        Enumerable.Range(0, steps).Count(_ => Held(pause));

    [Fact]
    public void HoldsEachCrowdStepWhileFieldFramesKeepThePause()
    {
        var pause = Pause();
        menuOpen = true;
        for (var frame = 0; frame < 200; frame++)
        {
            pause.FieldFrame(Record);
            Assert.True(Held(pause));
        }
    }

    [Fact]
    public void HoldsNoCrowdStepBeforeThePauseOrWithTheSettingOff()
    {
        var pause = Pause();
        Assert.False(Held(pause));
        pause.FieldFrame(Record);
        Assert.False(Held(pause));
        menuOpen = true;
        settingOn = false;
        pause.FieldFrame(Record);

        Assert.False(Held(pause));
    }

    [Theory]
    [InlineData("menu closes")]
    [InlineData("setting off")]
    [InlineData("free roam ends")]
    public void LetsTheCrowdGoOnTheFieldFrameThatEndsThePause(string how)
    {
        var pause = Pause();
        menuOpen = true;
        pause.FieldFrame(Record);
        menuOpen = how != "menu closes";
        settingOn = how != "setting off";
        freeRoam = how != "free roam ends";
        pause.FieldFrame(Record);

        Assert.False(Held(pause));
    }

    [Fact]
    public void LetsTheCrowdGoByItselfWhenTheFieldFrameStopsUnderTheMenu()
    {
        // A battle, a scene or a map change, or the field frame's hook failing: no field frame comes to end the pause,
        // and the menu still says it is open.
        var pause = Pause();
        menuOpen = true;
        pause.FieldFrame(Record);

        Assert.Equal(SettingsFieldPause.CrowdStepsPerFrame, HeldSteps(pause, 1000));
        Assert.False(Held(pause));
    }

    [Fact]
    public void LetsTheCrowdGoWhenTheWantedReadThrowsOrTheRateCallFails()
    {
        var pause = Pause();
        menuOpen = true;
        pause.FieldFrame(Record);
        readFails = new InvalidOperationException("unreadable");
        Assert.Throws<InvalidOperationException>(
            () => pause.FieldFrame((_, _) => throw new InvalidOperationException()));

        Assert.False(Held(pause));
    }

    [Fact]
    public void LogsHowManyCrowdStepsItHeldAsThePauseEnds()
    {
        var lines = new List<string>();
        var pause = Logged(lines);
        menuOpen = true;
        pause.FieldFrame(Record);
        HeldSteps(pause, 3);
        menuOpen = false;
        pause.FieldFrame(Record);
        menuOpen = true;
        pause.FieldFrame(Record);
        menuOpen = false;
        pause.FieldFrame(Record);

        Assert.Equal(
            [
                "field pause: on slot=4", "field pause: off", "field pause: crowd steps held=3",
                "field pause: on slot=4", "field pause: off",
            ],
            lines);
    }

    [Theory]
    [InlineData(0f, 0L)]
    [InlineData(1f, 0x3F80_0000L)]
    public void ARateTravelsAsADoubleHoldingTheFloatsBitsInItsLowHalf(float rate, long bits)
    {
        Assert.Equal(bits, BitConverter.DoubleToInt64Bits(SettingsFieldPause.InLowHalf(rate)));
    }
}
