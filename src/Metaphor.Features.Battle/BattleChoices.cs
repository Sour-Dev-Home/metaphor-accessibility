using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>What a battle hit says (#664, #855): the levels of <see cref="BattleChoices.HitSpeech"/>.</summary>
public enum HitSpeechLevel
{
    /// <summary>The target and the number: "Second enemy, 45". Today's.</summary>
    Summary,

    /// <summary>The number alone, with the hit sound placed left to right by the target's place (#855), so an attack
    /// on every enemy stays short.</summary>
    Numbers,

    /// <summary>The target and the number, and the placed hit sound too.</summary>
    Both,
}

/// <summary>The battle project's choices (#664).</summary>
public static class BattleChoices
{
    /// <summary>What a battle hit says; <c>speech.battleHitSpeech</c>. Needs <c>battleHits</c>.</summary>
    public static SettingChoice HitSpeech { get; } = new(
        "speech", "battleHitSpeech", ["summary", "numbers", "both"], ["summary", "number only", "both"],
        (int)HitSpeechLevel.Summary)
    {
        Spoken = "Battle hit detail",
        Description = "What each battle hit says: summary, the target and the number, \"Second enemy, 45\"; numbers, " +
            "the number alone, with the hit sound placed from the left for the first enemy or party member through " +
            "to the right for the last, so an attack on every enemy stays short; both, the summary with the placed " +
            "sound. Numbers and both are testing: they act as summary unless `battleHitNumbers` is on. Needs " +
            "`battleHits`. With `battleActionLines` on, each line plays the placed sound whatever this says.",
        Order = 1032,
        // "numbers" and "both" are Testing: only with battleHitNumbers on (the maintainer's call of 2026-11-29).
        Gate = BattleFeature.BattleHitNumbers,
        GatedFrom = (int)HitSpeechLevel.Numbers,
    };

    /// <summary>What the party member keys say (#1719, <see cref="PartySlotKeys"/>); <c>speech.battlePartyDetail</c>,
    /// written by their filter keys.</summary>
    public static SettingChoice PartyDetail { get; } = new(
        "speech", "battlePartyDetail", ["all", "hp", "mp", "ailments"],
        ["everything", "HP only", "MP only", "ailments only"], (int)PartyDetailLevel.Everything)
    {
        Spoken = "Party member key detail",
        Description = "What the party member keys (`battlePartyKeys`) say: everything (HP, MP, row and ailments), " +
            "HP only, MP only, or ailments only. Their filter keys change it in a battle and keep it here.",
        Order = 1024,
    };

    /// <summary>The level in force: "numbers" and "both" act as "summary" while <c>battleHitNumbers</c> is off.
    /// </summary>
    public static HitSpeechLevel Level(ModSettings settings) => (HitSpeechLevel)HitSpeech.From(settings);
}
