using Metaphor.Core.Input;

namespace Metaphor.Core.Tests.Input;

/// <summary>A screen's game keys as the screen keys say them (#1029): in the table's order, each with the key the player
/// bound it to.</summary>
[Trait("Category", "Unit")]
public sealed class GamePromptsTests
{
    private static BoundKeys Live(params (int Action, int Key)[] keys) => new(
        () => keys.ToDictionary(pair => pair.Action, pair => new ActionBinding(0, 0, pair.Key)),
        code => code == 0x0D ? "Enter" : null);

    [Fact]
    public void TheFieldSaysItsKeysInOrderWithTheDefaults()
    {
        Assert.Equal(
            "Game keys in the field. Move: W, A, S and D. Talk or check: E. Map: M. Menu: Tab. Save: 2. Log: B. " +
            "Royal Virtues: 9. Gallica: T. Travellers' Voices: N. Fae Sight: G. Requests: 3. Follower: 1. " +
            "Memorandum: 4. Blade-riding: V. Popularity Ranking: 7.",
            GamePrompts.Field.Line(BoundKeys.Defaults));
    }

    [Fact]
    public void TheFieldsTalkKeyIsTheBarsOwnActionNotConfirm()
    {
        var line = GamePrompts.Field.Line(Live((4, 0x0D), (67, 0x52)));

        Assert.Contains("Talk or check: R.", line);
    }

    [Fact]
    public void DialogueSaysTheMessageWindowsKeys()
    {
        Assert.Equal(
            "Game keys in dialogue. Next line: Space. Auto: X. Log: B. Skip the scene: F.",
            GamePrompts.Dialogue.Line(BoundKeys.Defaults));
    }

    [Fact]
    public void ARebindingIsSaidAsThePlayersKey()
    {
        var line = GamePrompts.Menu.Line(Live((4, 0x0D)));

        Assert.Equal("Game keys in menus. Choose: Enter. Back: C.", line);
    }

    [Fact]
    public void AClearedBindingIsSaidAsUnassigned()
    {
        var line = GamePrompts.Menu.Line(Live((5, ActionBindings.Unbound)));

        Assert.Equal("Game keys in menus. Choose: Space. Back: unassigned.", line);
    }

    [Fact]
    public void AFixedKeyIsSaidAsWritten()
    {
        Assert.Equal(
            "Game keys on the name entry screen. Finish typing the name: Enter.",
            GamePrompts.NameEntryTyping.Line(BoundKeys.Defaults));
    }

    [Fact]
    public void TheNameEntrysConfirmStepSaysItsTwoActions()
    {
        Assert.Equal(
            "Game keys on the name entry screen. Change the name: F. Confirm the name: Tab.",
            GamePrompts.NameEntryConfirm.Line(BoundKeys.Defaults));
    }

    [Fact]
    public void BattleSaysTheCommandWheelsCommandsInItsOrder()
    {
        var line = GamePrompts.Battle.Line(BoundKeys.Defaults);

        Assert.StartsWith("Game keys in a battle. Archetype: E. Melee: F. Guard: H.", line);
        Assert.EndsWith("Formation: Up and Down. Target: Left and Right.", line);
    }

    [Fact]
    public void EveryChapterOneScreenHasKeys()
    {
        Assert.All(GamePrompts.ChapterOne, screen => Assert.NotEmpty(screen.Prompts));
        Assert.Equal(
            ["Field", "Battle", "Dialogue", "Menu", "MainMenu", "Settings", "Points", "ArchetypeTree", "ArchetypeDetails", "TravelMap", "NameEntryTyping",
                "NameEntryConfirm"],
            GamePrompts.ChapterOne.Select(screen => screen.Id));
    }

    private static BoundKeys LivePads(int confirmPad, int cancelPad) => new(
        () => new Dictionary<int, ActionBinding>
        {
            [GameActions.Confirm.Id] = new(confirmPad, 0, 0x20),
            [GameActions.Cancel.Id] = new(cancelPad, 0, 0x43),
        },
        _ => null);

    // #2065: the pad's names come from the live binding, so a swapped Confirm and Cancel is said as it is now.
    [Fact]
    public void TheLineIsInTheLastDevicesNamesAndFollowsASwapOfConfirmAndCancel()
    {
        var swapped = LivePads(confirmPad: 0x2000, cancelPad: 0x4000);

        Assert.Equal("Game keys in menus. Choose: B. Back: A.", GamePrompts.Menu.Line(swapped, InputDevice.Controller));
        Assert.Equal("Game keys in menus. Choose: Space. Back: C.", GamePrompts.Menu.Line(swapped, InputDevice.Keyboard));
    }

    // #2101: Back resets the points there, and the general line said only Choose and Back.
    [Fact]
    public void ThePointsScreenSaysHowToPutPointsInAndReset()
    {
        Assert.Equal(
            "Game keys on the points screen. Put a point in: D-pad right. Take one out: D-pad left. Reset stats: B. Confirm: A.",
            GamePrompts.Points.Line(LivePads(0x4000, 0x2000), InputDevice.Controller));
        Assert.Equal(
            "Game keys on the points screen. Put a point in: D. Take one out: A. Reset stats: C. Confirm: Space.",
            GamePrompts.Points.Line(BoundKeys.Defaults));
    }

    [Fact]
    public void AButtonThatCantBeToldIsLeftOutAndNoLineNamesADefault()
    {
        Assert.Null(GamePrompts.Menu.Line(BoundKeys.Defaults, InputDevice.Controller));
        Assert.Null(GamePrompts.Menu.Line(LivePads(0x4000, 0x2000), device: null));
        // Cancel is cleared on the pad: Choose only.
        Assert.Equal("Game keys in menus. Choose: A.", GamePrompts.Menu.Line(LivePads(0x4000, 0), InputDevice.Controller));
    }

    [Fact]
    public void MovementOnAStickAndAKeyThatIsNoActionAreLeftOutOfThePadsLine()
    {
        var stick = new BoundKeys(
            () => Enumerable.Range(0, 93).ToDictionary(id => id, _ => new ActionBinding(-2, 0, 0x41)), _ => null);

        Assert.DoesNotContain("Move", GamePrompts.Field.Line(stick, InputDevice.Controller), StringComparison.Ordinal);
        Assert.Null(GamePrompts.NameEntryTyping.Line(stick, InputDevice.Controller));
        Assert.Equal(
            "Game keys on the name entry screen. Finish typing the name: Enter.",
            GamePrompts.NameEntryTyping.Line(stick, InputDevice.Keyboard));
    }

    // #1029: the tree said only Choose and Back; the game's set 82 also has Details and Skill Inheritance.
    [Fact]
    public void TheArchetypeTreeSaysStudyDetailsAndSkillInheritanceInTheDevicesNames()
    {
        Assert.Equal(
            "Game keys on the Archetype Tree. Study Archetype, or Channel Archetype once studied: Space. Back: C. " +
            "Details: F. Skill Inheritance: H.",
            GamePrompts.ArchetypeTree.Line(BoundKeys.Defaults));
        Assert.Equal(
            "Game keys on the Archetype Tree. Study Archetype, or Channel Archetype once studied: A. Back: B. " +
            "Details: Y. Skill Inheritance: X.",
            GamePrompts.ArchetypeTree.Line(PadsFor(), InputDevice.Controller));
    }

    [Fact]
    public void TheArchetypeTreesDetailsFollowARebinding()
    {
        var line = GamePrompts.ArchetypeTree.Line(PadsFor(details: 0x8000, inheritance: 0x1000), InputDevice.Controller);

        Assert.Contains("Details: X. Skill Inheritance: Y.", line);
    }

    // The page's Rotate is the right stick, a stick the keyboard has no key for, so only the pad says it.
    [Fact]
    public void TheDetailsPageSaysRotateOnThePadOnly()
    {
        Assert.Equal(
            "Game keys on the archetype details page. Archetype Explanation: Y. Rotate: the right stick. Back: B.",
            GamePrompts.ArchetypeDetails.Line(PadsFor(), InputDevice.Controller));
        Assert.Equal(
            "Game keys on the archetype details page. Archetype Explanation: F. Back: C.",
            GamePrompts.ArchetypeDetails.Line(PadsFor(), InputDevice.Keyboard));
        Assert.Equal(
            "Game keys on the archetype details page. Archetype Explanation: F. Back: C.",
            GamePrompts.ArchetypeDetails.Line(PadsFor()));
    }

    [Fact]
    public void RotateIsLeftOutOnThePadOnceItIsNoLongerAStick()
    {
        var line = GamePrompts.ArchetypeDetails.Line(PadsFor(rotate: 0x0400), InputDevice.Controller);

        Assert.DoesNotContain("Rotate", line);
    }

    private static BoundKeys PadsFor(int details = 0x1000, int inheritance = 0x8000, int rotate = -3) => new(
        () => new Dictionary<int, ActionBinding>
        {
            [GameActions.Confirm.Id] = new(0x4000, 0, 0x20),
            [GameActions.Cancel.Id] = new(0x2000, 0, 0x43),
            [GameActions.Details.Id] = new(details, 0, 0x46),
            [GameActions.SkillInheritance.Id] = new(inheritance, 0, 0x48),
            [GameActions.Rotate.Id] = new(rotate, 0, ActionBindings.Unbound),
        },
        _ => null);
}
