using Metaphor.Core.Settings;
using Metaphor.Features.Battle;

namespace Metaphor.Settings.Tests;

/// <summary>#2075: in a battle LB with D-pad Up is the enemy before and LB with D-pad Left the command wheel (they
/// were the other way round). A player's own binding is kept; an old default written out is read as the new one
/// (<see cref="SupersededBindings"/>); a clash with a new default leaves the later action unbound.</summary>
[Trait("Category", "Unit")]
public sealed class SupersededBindingsTests
{
    private const int Up = 0x0010;
    private const int Left = 0x0080;
    private const int Right = 0x0020;

    private static BattleBindings Read(string keys)
    {
        var settings = ModSettings.Parse($$"""{ "keys": { "battle": { {{keys}} } } }""", SettingCatalogue.Empty, _ => { });
        return BattleBindings.From(settings);
    }

    [Fact]
    public void TheDefaultsAreUpForTheEnemyBeforeAndLeftForTheWheel()
    {
        var defaults = BattleBindings.Default;

        Assert.Equal((Up, Left), (defaults.EnemyPreviousButton, defaults.CommandWheelButton));
        Assert.Equal((Up, Left), (Read("").EnemyPreviousButton, Read("").CommandWheelButton));
    }

    [Theory]
    [InlineData("\"enemyPreviousButton\": \"DpadLeft\", \"commandWheelButton\": \"DpadUp\"")] // Reset all keys, the old pair
    [InlineData("\"enemyPreviousButton\": \"DpadLeft\"")]
    [InlineData("\"commandWheelButton\": \"DpadUp\"")]
    public void AnOldDefaultWrittenOutIsReadAsTheNewDefault(string keys)
    {
        var read = Read(keys);

        Assert.Equal((Up, Left), (read.EnemyPreviousButton, read.CommandWheelButton));
    }

    [Theory]
    [InlineData("\"commandWheelButton\": \"DpadRight\"", Up, Right)]
    [InlineData("\"commandWheelButton\": \"none\"", Up, 0)]
    [InlineData("\"enemyPreviousButton\": \"DpadRight\"", Right, Left)]
    [InlineData("\"enemyPreviousButton\": \"DpadLeft\", \"commandWheelButton\": \"none\"", Left, 0)]
    [InlineData("\"enemyPreviousButton\": \"DpadUp\", \"commandWheelButton\": \"DpadLeft\"", Up, Left)]
    public void APlayersOwnBindingIsKept(string keys, int previous, int wheel)
    {
        var read = Read(keys);

        Assert.Equal((previous, wheel), (read.EnemyPreviousButton, read.CommandWheelButton));
    }

    // The player moved every enemy's HP to LB with Left; the wheel's new default is Left too. The later action, the
    // wheel, is left unbound at load (nothing fires twice) and F2 lists the clash.
    [Fact]
    public void APlayersBindingThatNowClashesWithANewDefaultLeavesTheLaterActionUnbound()
    {
        var settings = ModSettings.Parse(
            """{ "keys": { "battle": { "enemyHpButton": "DpadLeft" } } }""", SettingCatalogue.Empty, _ => { })
            .WithTesting(true);

        var clashes = KeyClashes.Find(settings, BattleKeys.All);

        var clash = Assert.Single(clashes);
        Assert.Equal("battle.commandWheelButton", clash.UnboundPath);
        var resolved = BattleBindings.From(settings.WithoutBindings([clash.UnboundPath]));
        Assert.Equal((Left, 0, Up), (resolved.EnemyHpButton, resolved.CommandWheelButton, resolved.EnemyPreviousButton));
        Assert.Empty(KeyClashes.Find(settings.WithoutBindings([clash.UnboundPath]), BattleKeys.All));
    }
}
