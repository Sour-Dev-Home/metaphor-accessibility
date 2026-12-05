using Metaphor.Core.Settings;

namespace Metaphor.Core.Input;

/// <summary>Where a game action is live and what it does, for the warning when a mod key shares its key (#1207):
/// <see cref="Does"/> and <see cref="Where"/> are the words, <see cref="Places"/> the contexts as the mod's keys name
/// them.</summary>
public sealed record GameKeyUse(GameAction Action, string Does, KeyPlaces Places, string Where);

/// <summary>The game's key actions by the screens they are live on, read from <see cref="GamePrompts"/>: each screen's
/// prompts name its actions (docs/findings/prompt-bar-sets-from-guide-tables.md), and the keys they hold now come from
/// <see cref="BoundKeys"/>, so a rebound game is compared as it is. Which screen each prompt is live on is [NEEDS
/// VERIFICATION] by ear, as <see cref="GamePrompts"/> says. Game build 548ddc95… (Steam build 18330018).</summary>
public static class GameKeyUses
{
    private static readonly (string Id, KeyPlaces Places)[] ScreenPlaces =
    [
        ("Field", KeyPlaces.Field), ("Battle", KeyPlaces.Battle), ("Dialogue", KeyPlaces.Dialogue),
        ("Menu", KeyPlaces.Menu), ("MainMenu", KeyPlaces.Menu), ("Settings", KeyPlaces.Menu),
        ("TravelMap", KeyPlaces.Menu), ("NameEntryConfirm", KeyPlaces.Menu),
    ];

    /// <summary>Every game action use on chapter 1's screens, in screen order.</summary>
    public static IReadOnlyList<GameKeyUse> All { get; } =
    [
        .. from screen in GamePrompts.ChapterOne
           from places in ScreenPlaces.Where(pair => pair.Id == screen.Id).Select(pair => pair.Places)
           from prompt in screen.Prompts
           from action in prompt.Actions
           select new GameKeyUse(action, prompt.Does, places, screen.Where),
    ];

    /// <summary>The game uses of <paramref name="code"/> now, per <paramref name="game"/>'s bindings, that are live in a
    /// place a mod key working in <paramref name="places"/> is, once for each action and screen.</summary>
    public static IReadOnlyList<GameKeyUse> Clashing(int code, KeyPlaces places, BoundKeys game)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (code <= 0 || code == ActionBindings.Unbound)
        {
            return [];
        }
        return
        [
            .. All.Where(use => KeyClashes.Overlap(use.Places, places) && game.Key(use.Action) == code)
                .DistinctBy(use => (use.Does, use.Where)),
        ];
    }

    /// <summary>The game uses whose pad binding now, per <paramref name="game"/> (<see cref="BoundKeys.Pad"/>), clashes
    /// with the pad chord <paramref name="mask"/> (<see cref="KeyClashes.PadsClash"/>: the same buttons, or a single
    /// button inside it), live in a place a mod key working in <paramref name="places"/> is (#1188).</summary>
    public static IReadOnlyList<GameKeyUse> ClashingPad(int mask, KeyPlaces places, BoundKeys game)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (mask <= 0)
        {
            return [];
        }
        return
        [
            .. All.Where(use => KeyClashes.Overlap(use.Places, places) && game.Pad(use.Action) is var pad && pad != 0 &&
                    KeyClashes.PadsClash(pad, mask))
                .DistinctBy(use => (use.Does, use.Where)),
        ];
    }

    /// <summary>"the game's Map in the field", "the game's Choose in menus and the game's Log in dialogue".</summary>
    public static string Said(IReadOnlyList<GameKeyUse> uses) =>
        string.Join(" and ", uses.Take(2).Select(use => $"the game's {use.Does} {use.Where}"));
}
