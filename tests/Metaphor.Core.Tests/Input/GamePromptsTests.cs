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
            ["Field", "Battle", "Dialogue", "Menu", "MainMenu", "Settings", "TravelMap", "NameEntryTyping",
                "NameEntryConfirm"],
            GamePrompts.ChapterOne.Select(screen => screen.Id));
    }
}
