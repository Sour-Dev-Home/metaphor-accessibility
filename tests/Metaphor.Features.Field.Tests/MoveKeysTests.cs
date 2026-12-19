using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The game's movement keys auto-walk sends with no controller (#1502): one or two of them per eighth of a turn
/// of the beep's bearing, WASD unless the settings file names others.</summary>
[Trait("Category", "Unit")]
public sealed class MoveKeysTests
{
    private const int W = 0x57;
    private const int A = 0x41;
    private const int S = 0x53;
    private const int D = 0x44;

    // Bearings are left positive (Beacon.Bearing): a quarter turn left is A, a quarter turn right is D.
    [Theory]
    [InlineData(0.0, new[] { W })]
    [InlineData(0.1, new[] { W })]
    [InlineData(Math.PI / 4, new[] { W, A })]
    [InlineData(Math.PI / 2, new[] { A })]
    [InlineData(3 * Math.PI / 4, new[] { S, A })]
    [InlineData(Math.PI, new[] { S })]
    [InlineData(-Math.PI, new[] { S })]
    [InlineData(-3 * Math.PI / 4, new[] { S, D })]
    [InlineData(-Math.PI / 2, new[] { D })]
    [InlineData(-Math.PI / 4, new[] { W, D })]
    [InlineData(2 * Math.PI + 0.1, new[] { W })]
    public void EachEighthOfATurnHasItsKeys(double bearing, int[] keys) =>
        Assert.Equal(keys, MoveKeys.Default.Toward(bearing));

    [Fact]
    public void AnUnboundKeyIsLeftOut() =>
        Assert.Equal([W], (MoveKeys.Default with { Left = 0 }).Toward(Math.PI / 4));

    [Fact]
    public void TheDefaultIsWasd() => Assert.Equal(new MoveKeys(W, A, S, D), MoveKeys.From(ModSettings.Defaults));

    [Fact]
    public void TheSettingsFileCanNameOtherKeys()
    {
        var settings = ModSettings.Parse(
            """{"keys":{"field":{"moveUpKey":"Up","moveLeftKey":"Left","moveDownKey":"Down","moveRightKey":"Right"}}}""",
            SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>())), _ => { });

        Assert.Equal(new MoveKeys(0x26, 0x25, 0x28, 0x27), MoveKeys.From(settings));
    }
}
