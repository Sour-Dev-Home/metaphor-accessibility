using Metaphor.Core.Input;

namespace Metaphor.Core.Tests.Input;

/// <summary>A game action's key named from the game's live bindings (#1504, #1506), with today's fixed names while the
/// map is unread.</summary>
[Trait("Category", "Unit")]
public sealed class BoundKeysTests
{
    private static Dictionary<int, ActionBinding> Live(params (int Action, int Key)[] keys) =>
        keys.ToDictionary(pair => pair.Action, pair => new ActionBinding(0, 0, pair.Key));

    [Fact]
    public void AnUnreadMapSaysTheDefaultKeysFixedName()
    {
        var keys = new BoundKeys(() => null, _ => "layout name");

        Assert.Equal("Space", keys.Name(GameActions.Confirm));
        Assert.Equal("Tab", keys.Name(GameActions.Tactics));
    }

    [Fact]
    public void AnActionsKeyCodeIsTheLiveOneElseTheDefault()
    {
        Assert.Equal(0x09, new BoundKeys(() => null, _ => null).Key(GameActions.Menu));
        var live = new BoundKeys(() => Live((6, 0x4D), (5, ActionBindings.Unbound)), _ => null);
        Assert.Equal(0x4D, live.Key(GameActions.Menu));
        Assert.Equal(ActionBindings.Unbound, live.Key(GameActions.Cancel));
        Assert.Equal(0x20, live.Key(GameActions.Confirm));
    }

    // #2025: a line that must not guess gets the live binding or nothing.
    [Fact]
    public void ALiveNameIsTheDevicesBindingAndNeverADefault()
    {
        var keys = new BoundKeys(
            () => new Dictionary<int, ActionBinding>
            {
                [5] = new(0x1000, 0, 0x51),
                [4] = new(0, 0, ActionBindings.Unbound),
            },
            _ => null);

        Assert.Equal("Q", keys.LiveName(GameActions.Cancel, InputDevice.Keyboard));
        Assert.Equal("Y", keys.LiveName(GameActions.Cancel, InputDevice.Controller));
        Assert.Null(keys.LiveName(GameActions.Cancel, device: null));
        Assert.Null(keys.LiveName(GameActions.Confirm, InputDevice.Keyboard));
        Assert.Null(keys.LiveName(GameActions.Confirm, InputDevice.Controller));
        Assert.Null(keys.LiveName(GameActions.Menu, InputDevice.Keyboard));
        Assert.Null(BoundKeys.Defaults.LiveName(GameActions.Cancel, InputDevice.Controller));
    }

    // #2042: what moves the player sideways, as they have it bound, or nothing.
    [Theory]
    [InlineData(InputDevice.Controller, -2, -2, 0x41, 0x44, "the left stick")]
    [InlineData(InputDevice.Controller, -3, -3, 0x41, 0x44, "the right stick")]
    [InlineData(InputDevice.Controller, -2, -3, 0x41, 0x44, null)]
    [InlineData(InputDevice.Controller, 0, 0, 0x41, 0x44, null)]
    [InlineData(InputDevice.Keyboard, -2, -2, 0x41, 0x44, "A and D")]
    [InlineData(InputDevice.Keyboard, -2, -2, 0x4A, 0x4C, "J and L")]
    [InlineData(InputDevice.Keyboard, -2, -2, ActionBindings.Unbound, 0x44, null)]
    [InlineData(null, -2, -2, 0x41, 0x44, null)]
    public void MovingSidewaysIsNamedAsThePlayerHasItBound(
        InputDevice? device, int leftPad, int rightPad, int leftKey, int rightKey, string? expected)
    {
        var keys = new BoundKeys(
            () => new Dictionary<int, ActionBinding> { [3] = new(leftPad, 0, leftKey), [2] = new(rightPad, 0, rightKey) },
            _ => null);

        Assert.Equal(expected, keys.LiveSideways(device));
    }

    [Theory]
    [InlineData(InputDevice.Controller)]
    [InlineData(InputDevice.Keyboard)]
    public void MovingSidewaysHasNoNameWhileTheBindingsAreUnread(InputDevice device) =>
        Assert.Null(BoundKeys.Defaults.LiveSideways(device));

    [Fact]
    public void ARemappedKeyIsNamedForTheLayout()
    {
        var keys = new BoundKeys(() => Live((4, 0x0D)), code => code == 0x0D ? "Enter" : null);

        Assert.Equal("Enter", keys.Name(GameActions.Confirm));
    }

    [Fact]
    public void AKeyTheLayoutCantNameIsSaidByItsFixedName()
    {
        var keys = new BoundKeys(() => Live((82, 0x4B)), _ => null);

        Assert.Equal("K", keys.Name(GameActions.Item));
    }

    [Fact]
    public void AMarkIsSaidAsItsWord()
    {
        var keys = new BoundKeys(() => Live((4, 0xBE)), _ => ".");

        Assert.Equal("Period", keys.Name(GameActions.Confirm));
    }

    [Fact]
    public void AClearedKeyIsUnassigned()
    {
        var keys = new BoundKeys(() => Live((4, ActionBindings.Unbound)), _ => null);

        Assert.Equal("unassigned", keys.Name(GameActions.Confirm));
    }

    [Fact]
    public void AnActionMissingFromTheMapSaysItsDefault()
    {
        var keys = new BoundKeys(() => Live((5, 0x43)), _ => null);

        Assert.Equal("Space", keys.Name(GameActions.Confirm));
    }

    [Fact]
    public void AnUnreadMapSaysTheDefaultPadButtons()
    {
        // docs/raw-sources/action-default-pad-masks-by-log-2026-12-01c.md: Confirm A, Cancel B, Menu on Menu.
        var keys = new BoundKeys(() => null, _ => null);

        Assert.Equal(("A", "B", "Menu"),
            (keys.PadName(GameActions.Confirm), keys.PadName(GameActions.Cancel), keys.PadName(GameActions.Menu)));
    }

    [Fact]
    public void SwappedPadConfirmAndCancelSayTheirNewButtons()
    {
        // #1506: Confirm (4) and Cancel (5) swapped on the pad in Key Configuration.
        var live = new Dictionary<int, ActionBinding> { [4] = new(0x2000, 0, 0x20), [5] = new(0x4000, 0, 0x43) };
        var keys = new BoundKeys(() => live, _ => null);

        Assert.Equal(("B", "A"), (keys.PadName(GameActions.Confirm), keys.PadName(GameActions.Cancel)));
    }

    [Fact]
    public void AButtonDefaultingToYIsYUntilItsActionsAreRebound()
    {
        Assert.Null(new BoundKeys(() => null, _ => null).PadButtonDefaultingTo(0x1000));
        Assert.Equal("Y", new BoundKeys(() => new Dictionary<int, ActionBinding>(), _ => null).PadButtonDefaultingTo(0x1000));
        // Every action defaulting to Y moved to A, the game's mask 0x4000.
        var swapped = new Dictionary<int, ActionBinding>();
        foreach (var action in new[] { 10, 11, 25, 40, 43, 49, 59, 61, 77 })
        {
            swapped[action] = new ActionBinding(0x4000, 0, 0);
        }

        Assert.Equal("A", new BoundKeys(() => swapped, _ => null).PadButtonDefaultingTo(0x1000));
    }

    [Fact]
    public void AClearedPadButtonIsUnassigned()
    {
        // A cleared controller binding is 0 (docs/findings/key-config-bindings-and-capture-static.md).
        var live = new Dictionary<int, ActionBinding> { [4] = new(0, 0, 0x20) };

        Assert.Equal(KeyWords.Unassigned, new BoundKeys(() => live, _ => null).PadName(GameActions.Confirm));
    }

    [Fact]
    public void TheDefaultsAreTheLoggedKeys()
    {
        // docs/raw-sources/action-default-keys-by-log-2026-12-01c.md
        Assert.Equal((4, 0x20), (GameActions.Confirm.Id, GameActions.Confirm.DefaultKey));
        Assert.Equal((82, 0x52), (GameActions.Item.Id, GameActions.Item.DefaultKey));
        Assert.Equal((89, 0x26), (GameActions.FormationUp.Id, GameActions.FormationUp.DefaultKey));
        Assert.Equal((87, 0x27), (GameActions.TargetRight.Id, GameActions.TargetRight.DefaultKey));
    }
}
