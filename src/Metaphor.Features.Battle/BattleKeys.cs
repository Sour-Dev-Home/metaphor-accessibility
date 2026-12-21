using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>The battle project's keys, for the help key and the settings menu's key list (#868, #754). Every binding
/// <see cref="BattleBindings.From"/> reads is here, with its default from <see cref="BattleBindings.Default"/>; a test
/// fails when one isn't.</summary>
public static class BattleKeys
{
    private static readonly BattleBindings Defaults = BattleBindings.Default;

    // #1725: with the enemy list on, the next key says the targeted enemy only.
    private const string NextEnemy = "Targeted enemy's HP and affinities, or the next enemy";

    /// <summary>Every key the project lists, all in a battle, each behind the setting that gates its control.</summary>
    public static IReadOnlyList<KeyEntry> All { get; } = KeyEntry.WithSecondKeys(
    [
        new(KeyPlaces.Battle, BattleFeature.BattleHits, new(
            "Say each party member's HP and the enemies hit so far",
            new("battle", "statusKey", Defaults.StatusKey), new("battle", "statusButtons", Defaults.StatusButtons))
        {
            // L3 alone, so F2 can change it (#1166).
            ButtonRebindable = true,
        }),
        new(KeyPlaces.Battle, BattleFeature.BattleHpMp, new(
            "Say each party member's HP and MP", new("battle", "hpMpKey", Defaults.HpMpKey),
            new("battle", "hpMpButtons", Defaults.HpMpButtons))),
        new(KeyPlaces.Battle, BattleFeature.BattleEnemyKeys, new(
            NextEnemy, new("battle", "enemyNextKey", Defaults.EnemyNextKey))),
        new(KeyPlaces.Battle, BattleFeature.BattleEnemyKeys, new(
            "Enemy before", new("battle", "enemyPreviousKey", Defaults.EnemyPreviousKey))),
        new(KeyPlaces.Battle, BattleFeature.BattleEnemyKeys, new(
            "Every enemy's HP", new("battle", "enemyHpKey", Defaults.EnemyHpKey))),
        // #1037: F3 is "tell me more" as in the menus, dialogue and field; on the pad it is the look's own chord, so the
        // look's entry says both keys and the chord once (#2319).
        new(KeyPlaces.Battle, BattleFeature.BattleEnemyLooks, new(
            "What the enemy looks like", new("battle", "enemyLookKey", Defaults.EnemyLookKey),
            new("battle", "enemyLookButton", Defaults.EnemyLookButton), Hold)
        {
            KeySaidFirst = new("battle", "detailsKey", Defaults.DetailsKey),
            KeySecond = new("battle", "detailsSecondKey", Defaults.DetailsSecondKey),
        }),
        new(KeyPlaces.Battle, BattleFeature.BattleEnemyLooks, new(
            "Tell me more: what the enemy looks like", new("battle", "detailsKey", Defaults.DetailsKey),
            new("battle", "enemyLookButton", Defaults.EnemyLookButton), Hold)
        {
            SaidElsewhere = true,
            KeySecond = new("battle", "detailsSecondKey", Defaults.DetailsSecondKey),
        }),
        new(KeyPlaces.Battle, BattleFeature.BattleEnemyPad, new(
            NextEnemy, Button: new("battle", "enemyNextButton", Defaults.EnemyNextButton), Hold: Hold)),
        new(KeyPlaces.Battle, BattleFeature.BattleEnemyPad, new(
            "Enemy before", Button: new("battle", "enemyPreviousButton", Defaults.EnemyPreviousButton), Hold: Hold)),
        new(KeyPlaces.Battle, BattleFeature.BattleEnemyPad, new(
            "Every enemy's HP", Button: new("battle", "enemyHpButton", Defaults.EnemyHpButton), Hold: Hold)),
        new(KeyPlaces.Battle, BattleFeature.BattleCommandWheel, new(
            "Say the command wheel's commands and their keys", new("battle", "commandWheelKey", Defaults.CommandWheelKey),
            new("battle", "commandWheelButton", Defaults.CommandWheelButton), Hold)
        {
            KeySecond = new("battle", "commandWheelSecondKey", Defaults.CommandWheelSecondKey),
        }),
        // #1094: held, not pressed, since a tap goes to the game's auto-battle.
        new(KeyPlaces.Battle, BattleFeature.BattleCommandWheel, new(
            "Hold to say the command wheel's commands and their buttons",
            Button: new("battle", "commandWheelHoldButton", Defaults.CommandWheelHoldButton))),
        // #1719: a key and an LB chord per party slot, and the pair that picks what they say; the keys share 1 to 3
        // with the game by hold or tap (#1739).
        .. Enumerable.Range(0, 4).Select(slot => new KeyEntry(KeyPlaces.Battle, BattleFeature.BattlePartyKeys, new(
            $"Say party member {slot + 1}", PartyKeyBindings.SlotKeys[slot], PartyKeyBindings.SlotButtons[slot], Hold)
        {
            HoldOrTap = true,
        })),
        new(KeyPlaces.Battle, BattleFeature.BattlePartyKeys, new(
            "Party member keys: next detail", PartyKeyBindings.NextKey, PartyKeyBindings.NextButton, Hold)),
        new(KeyPlaces.Battle, BattleFeature.BattlePartyKeys, new(
            "Party member keys: detail before", PartyKeyBindings.PreviousKey, PartyKeyBindings.PreviousButton, Hold)),
    ]);

    private static BoundKey Hold => new("battle", "enemyHoldButtons", Defaults.EnemyHoldButtons);
}
