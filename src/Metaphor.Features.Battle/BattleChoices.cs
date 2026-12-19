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

/// <summary>How an action line gives its hits' results (#2284): the levels of <see cref="BattleChoices.HitResult"/>.
/// </summary>
public enum HitResultLevel
{
    /// <summary>Words only, "weak", "missed": today's.</summary>
    Words,

    /// <summary>The action's most notable result as a sound after its hit sound, and its words left out where the sound
    /// says all they said (<see cref="ActionLineText"/>).</summary>
    Sounds,

    /// <summary>The sound and every word, for learning the sounds.</summary>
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

    /// <summary>How an action line gives its hits' results (#2284); <c>speech.battleHitResult</c>. Needs
    /// <c>battleActionLines</c>.</summary>
    public static SettingChoice HitResult { get; } = new(
        "speech", "battleHitResult", ["words", "sounds", "both"], ["words", "sounds", "both"],
        (int)HitResultLevel.Words)
    {
        Spoken = "Hit results",
        Description = "How an action line gives what its hits came to: words, \"weak\", \"missed\"; sounds, one " +
            "short sound after the hit sound for the action's most notable result (weak, then critical, nulled, " +
            "resist, missed), leaving out the words when the sound says all of them, when every target came to the " +
            "same result; both, the sound and the words, to learn the sounds. \"Hear the sounds\" plays each. Sounds " +
            "and both are testing: they act as words unless `battleHitSounds` is on. Needs `battleActionLines`.",
        Order = 1029,
        Gate = BattleFeature.BattleHitSounds,
        GatedFrom = (int)HitResultLevel.Sounds,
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

    /// <summary>The hit result level in force: "sounds" and "both" act as "words" while <c>battleHitSounds</c> is off.
    /// </summary>
    public static HitResultLevel ResultLevel(ModSettings settings) => (HitResultLevel)HitResult.From(settings);
}
