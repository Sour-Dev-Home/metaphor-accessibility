using Metaphor.Core.Settings;

namespace Metaphor.Core.Input;

/// <summary>Where a game action is live and what it does, for the warning when a mod key shares its key (#1207):
/// <see cref="Does"/> and <see cref="Where"/> are the words, <see cref="Places"/> the contexts as the mod's keys name
/// them. <see cref="Held"/> marks a key the game holds or repeats, which a mod key never shares (#1739).</summary>
public sealed record GameKeyUse(GameAction Action, string Does, KeyPlaces Places, string Where, bool Held = false);

/// <summary>How a mod key's binding shares with the game's keys where it works (#1739, the maintainer's decisions of
/// 2026-12-06).</summary>
public enum KeyShare
{
    /// <summary>No game key there: the mod key acts at once.</summary>
    Free,

    /// <summary>Only keys the game acts on as a tap: held past the hold time it is the mod's, tapped the game's.</summary>
    HoldOrTap,

    /// <summary>A key the game holds or repeats (movement, cursor cycling): never shared, so never the mod's.</summary>
    NeverShared,
}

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

    /// <summary>A battle's keys that are on no prompt bar (#1739): Confirm and Cancel (Common, Space and C, pad A and B)
    /// choose and back out of its command lists, and the movement keys (Common, W, A, S and D) move their cursor, so
    /// they are held. Their defaults are from docs/raw-sources/action-default-keys-by-log-2026-12-01c.md, and both are
    /// on Key Configuration's Common tab, live everywhere; which of them a battle's lists read is
    /// <c>[NEEDS VERIFICATION]</c> by ear. Game build 548ddc95… (Steam build 18330018).</summary>
    private static readonly GameKeyUse[] BattleOffBar =
    [
        new(GameActions.Confirm, "Choose", KeyPlaces.Battle, "in a battle"),
        new(GameActions.Cancel, "Back", KeyPlaces.Battle, "in a battle"),
        .. new[] { GameActions.MoveW, GameActions.MoveA, GameActions.MoveS, GameActions.MoveD }.Select(action =>
            new GameKeyUse(action, "Move the cursor", KeyPlaces.Battle, "in a battle", Held: true)),
        // The menus move their cursor on the same Common keys, held as well: the same source, the same
        // [NEEDS VERIFICATION]. Their tab keys aren't matched to actions yet ([NEEDS VERIFICATION], #1739).
        .. new[] { GameActions.MoveW, GameActions.MoveA, GameActions.MoveS, GameActions.MoveD }.Select(action =>
            new GameKeyUse(action, "Move the cursor", KeyPlaces.Menu, "in menus", Held: true)),
    ];

    /// <summary>Every game action use on chapter 1's screens, in screen order, then a battle's keys off its bar.
    /// </summary>
    public static IReadOnlyList<GameKeyUse> All { get; } =
    [
        .. from screen in GamePrompts.ChapterOne
           from places in ScreenPlaces.Where(pair => pair.Id == screen.Id).Select(pair => pair.Places)
           from prompt in screen.Prompts
           from action in prompt.Actions
           select new GameKeyUse(action, prompt.Does, places, screen.Where, prompt.Held),
        .. BattleOffBar,
    ];

    /// <summary>How <paramref name="uses"/>, a key's clashing game uses, share it: none is <see cref="KeyShare.Free"/>,
    /// any held one <see cref="KeyShare.NeverShared"/>, else <see cref="KeyShare.HoldOrTap"/>.</summary>
    public static KeyShare Share(IReadOnlyList<GameKeyUse> uses)
    {
        ArgumentNullException.ThrowIfNull(uses);
        return uses.Count == 0 ? KeyShare.Free
            : uses.Any(use => use.Held) ? KeyShare.NeverShared
            : KeyShare.HoldOrTap;
    }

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
