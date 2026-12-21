using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The command wheel read aloud (#252, the maintainer's decision of 2026-11-24): C on the keyboard says the
/// wheel's keyboard keys, LB held with D-pad Left or R3 held (#1094) its pad buttons, each hidden from the game in a
/// battle only; an R3 tap reaches the game.</summary>
[Trait("Category", "Unit")]
public sealed class CommandWheelTests
{
    private const int KeyC = 0x75;
    private const int Lb = 0x0400;
    private const int Left = 0x0080;
    private const int Down = 0x0040;
    private const int R3 = 0x0004;
    private const int A = 0x4000;

    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly Scene scene = new() { On = true };
    private readonly CommandWheel wheel;

    public CommandWheelTests() => wheel = new CommandWheel(scene, announcer, () => BattleBindings.Default, time);

    [Fact]
    public void TheDefaultsAreCAndLbWithLeftClearOfTheGamesAndTheModsBattleKeys()
    {
        // The game's battle keys read aloud on 2026-11-22 (Q, H, F, E, Tab, N, T, 1 to 5), and the mod's H, K, J, L, M, I.
        int[] taken = [0x51, 0x48, 0x46, 0x45, 0x09, 0x4E, 0x54, 0x31, 0x32, 0x33, 0x34, 0x35, 0x4B, 0x4A, 0x4C, 0x4D, 0x49];
        var defaults = BattleBindings.Default;

        Assert.Equal(KeyC, defaults.CommandWheelKey);
        Assert.DoesNotContain(defaults.CommandWheelKey, taken);
        Assert.Equal(Left, defaults.CommandWheelButton);
        Assert.Equal(Lb, defaults.EnemyHoldButtons);
        Assert.DoesNotContain(defaults.CommandWheelButton, new[] { defaults.EnemyNextButton, defaults.EnemyHpButton });
        // Left was the enemy before's chord until #2075 swapped it with the wheel's Up.
        Assert.Equal(0x0010, defaults.EnemyPreviousButton);
        Assert.DoesNotContain(defaults.CommandWheelButton, new[] { defaults.EnemyPreviousButton });
    }

    [Fact]
    public void InABattleCSaysTheKeyboardsKeysAndIsHidden()
    {
        var handed = wheel.Keys([KeyC]);

        Assert.Empty(handed);
        var said = announcer.Said.Single();
        Assert.True(said.Interrupt);
        // The defaults while the game's map is unread (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md).
        Assert.Equal("Archetype E, Melee F, Guard H, Synthesis Q, Item R, Pass N, Retry 1, Analyse T, Assist 5, " +
            "Status 2, Auto Battle 3, Tactics Tab, Formation Up and Down, Target Left and Right", said.Text);
    }

    [Fact]
    public void TheKeyboardLineFollowsTheGamesBindings()
    {
        // #1504: Item (input action 82) rebound from R to K, Tactics (84) to Q.
        var live = new Dictionary<int, ActionBinding> { [82] = new(0x0008, 0, 0x4B), [84] = new(0x0400, 0, 0x51) };
        var remapped = new CommandWheel(scene, announcer, () => BattleBindings.Default, time)
        {
            KeyNames = new BoundKeys(() => live, _ => null),
        };

        remapped.Keys([KeyC]);

        var said = announcer.Said.Single().Text;
        Assert.Contains("Item K, ", said, StringComparison.Ordinal);
        Assert.Contains("Tactics Q, ", said, StringComparison.Ordinal);
        Assert.StartsWith("Archetype E, ", said, StringComparison.Ordinal);
    }

    [Fact]
    public void InABattleLbWithLeftSaysThePadsButtonsAndHidesOnlyLeft()
    {
        Assert.Equal(Lb, wheel.Pad(0, Lb, made: true));
        Assert.Empty(announcer.Said);

        var handed = wheel.Pad(0, Lb | Left, made: true);

        Assert.Equal(Lb, handed);
        Assert.Equal(CommandWheel.PadLine, announcer.Said.Single().Text);
        Assert.StartsWith("Archetype Y, Melee X, Guard B, Synthesis A", announcer.Said.Single().Text);
    }

    // docs/raw-sources/button-defaults-by-ear-2026-11-30.md: Item is the Menu button and Pass RB by default (#1094).
    [Fact]
    public void ThePadLineSaysItemsAndPasssDefaultButtons()
    {
        Assert.Contains("Synthesis A, Item Menu, Pass RB, Retry L3", CommandWheel.PadLine);
    }

    [Fact]
    public void HeldDownItSpeaksOnce()
    {
        wheel.Pad(0, Lb | Left, made: true);
        wheel.Pad(0, Lb | Left, made: true);
        wheel.Keys([KeyC]);
        wheel.Keys([KeyC]);

        Assert.Equal(2, announcer.Said.Count);
    }

    [Fact]
    public void OutsideABattleBothReachTheGame()
    {
        scene.On = false;

        Assert.Equal([KeyC], wheel.Keys([KeyC]));
        Assert.Equal(Lb | Left, wheel.Pad(0, Lb | Left, made: true));
        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void LeftAloneOrWithDownIsNotTheChord()
    {
        Assert.Equal(Left, wheel.Pad(0, Left, made: true));
        Assert.Equal(Lb | Left | Down, wheel.Pad(0, Lb | Left | Down, made: true));
        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void ItsHoldKeepsLbFromTheGameInABattleOnly()
    {
        Assert.Equal(Lb, wheel.HeldShoulders());

        scene.On = false;

        Assert.Equal(0, wheel.HeldShoulders());
    }

    [Fact]
    public void AnUnboundChordHoldsNothing()
    {
        var unbound = new CommandWheel(
            scene, announcer, () => BattleBindings.Default with { CommandWheelButton = 0 }, time);

        Assert.Equal(0, unbound.HeldShoulders());
        Assert.Equal(Lb | Left, unbound.Pad(0, Lb | Left, made: true));
        Assert.Empty(announcer.Said);
    }

    // #1094: R3 is the game's auto-battle, so a tap reaches the game on release and a hold says the wheel's pad buttons.
    // The pad reads go through an input frame with the shoulder taps, as in the game.
    [Fact]
    public void InABattleAnR3TapReachesTheGameOnReleaseAndSaysNothing()
    {
        var game = Framed(wheel);

        Assert.Equal(0, game(R3));
        time.Advance(CommandWheel.HoldMilliseconds - 1);
        Assert.Equal(0, game(R3));

        Assert.Equal(R3, game(0));
        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void InABattleR3HeldSaysThePadsButtonsOnceAndNeverReachesTheGame()
    {
        var game = Framed(wheel);

        Assert.Equal(0, game(R3));
        time.Advance(CommandWheel.HoldMilliseconds);
        Assert.Equal(0, game(R3));
        time.Advance(200);
        Assert.Equal(0, game(R3));
        Assert.Equal(CommandWheel.PadLine, announcer.Said.Single().Text);

        var released = new[] { game(0), game(0), game(0) };
        time.Advance(200);
        Assert.Equal([0, 0, 0, 0], [.. released, game(0)]);
        Assert.Single(announcer.Said);
    }

    [Fact]
    public void OutsideABattleR3ReachesTheGameAtOnceAndSaysNothing()
    {
        scene.On = false;
        var game = Framed(wheel);

        Assert.Equal(R3, game(R3));
        time.Advance(CommandWheel.HoldMilliseconds);
        Assert.Equal(R3, game(R3));
        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void AChordWithR3SaysNothing()
    {
        var game = Framed(wheel);

        game(R3);
        game(R3 | A);
        time.Advance(CommandWheel.HoldMilliseconds);
        game(R3 | A);

        Assert.Empty(announcer.Said);
    }

    // In a battle menu R3 is the details button, so a hold there says nothing over the details.
    [Fact]
    public void AnR3HoldInAMenuSaysNothing()
    {
        var inMenu = new CommandWheel(scene, announcer, () => BattleBindings.Default, time) { MenuOpen = () => true };

        inMenu.Pad(0, R3, made: true);
        time.Advance(CommandWheel.HoldMilliseconds);
        inMenu.Pad(0, R3, made: true);

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void ALongerHoldTimeMakesTheOldHoldATap()
    {
        var timed = new CommandWheel(scene, announcer, () => BattleBindings.Default, time) { HoldTime = () => 600 };
        var game = Framed(timed);

        game(R3);
        time.Advance(CommandWheel.HoldMilliseconds);
        game(R3);

        Assert.Empty(announcer.Said);
        Assert.Equal(R3, game(0));
    }

    [Fact]
    public void TheHoldTimeIsASettingOf400MsByDefault()
    {
        Assert.Equal(R3, BattleBindings.Default.CommandWheelHoldButton);
        Assert.Equal(400, CommandWheel.HoldLimit.From(ModSettings.Defaults));
        Assert.Equal(("battle", "commandWheelHold"), (CommandWheel.HoldLimit.Group, CommandWheel.HoldLimit.Name));
        Assert.True(CommandWheel.HoldLimit.Min > 0 && CommandWheel.HoldLimit.Max >= 1000);
    }

    [Fact]
    public void AnUnboundHoldButtonHoldsNothing()
    {
        var unbound = new CommandWheel(
            scene, announcer, () => BattleBindings.Default with { CommandWheelHoldButton = 0 }, time);

        Assert.Equal(0, unbound.HeldButtons());
        Assert.Equal(R3, Framed(unbound)(R3));
    }

    private Func<int, int> Framed(CommandWheel framed)
    {
        var taps = new ShoulderTaps(
            [framed.HeldShoulders, framed.HeldButtons], () => time.GetUtcNow().ToUnixTimeMilliseconds());
        var frame = new InputFrame(new NoGame(), new MenuScreens([]), [framed], null, null, null, taps: taps);
        return buttons => frame.Pad(0, buttons, made: true).Buttons;
    }

    private sealed class Scene : IBattleScene
    {
        public bool On { get; set; }

        public bool InBattle() => On;
    }

    private sealed class NoGame : IGameInputState
    {
        public long? DialogueWindow() => null;

        public bool MenusOpen() => false;
    }

    // #2407: 9, the command wheel's second key.
    [Fact]
    public void InABattleNineSaysTheWheelAsF6Does()
    {
        Assert.Empty(wheel.Keys([0x39]));

        Assert.Single(announcer.Said);
    }

    // #2407: 9, the command wheel's second key.
    [Fact]
    public void InABattleNineSaysTheWheelAsF6Does()
    {
        Assert.Empty(wheel.Keys([0x39]));

        Assert.Single(announcer.Said);
    }
}
