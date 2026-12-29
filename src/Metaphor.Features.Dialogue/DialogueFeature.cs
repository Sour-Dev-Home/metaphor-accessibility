using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>The dialogue project's features, each with its own on/off key in the settings file (#661, #784). A new
/// feature gets a member here with its <see cref="SettingKeyAttribute"/> (a description and an <c>Order</c> unique across
/// the projects), a <c>[FeatureSetting]</c> on its classes and a gate in <see cref="DialogueModule"/>; the architecture
/// test says so when one is missing. A member still waiting for its by-ear check carries <c>Testing = true</c> and is
/// off until the check passes (#783).</summary>
public enum DialogueFeature
{
    /// <summary>Dialogue lines, choices and the dialogue keys (#58, #95).</summary>
    [SettingKey("speech", "dialogue", "Dialogue", Order = 1000, Description = "Dialogue lines and reply choices. Off " +
        "also leaves the repeat and reader keys to the game in dialogue.")]
    Dialogue,

    /// <summary>Skill and condition names said for their tags in a line (#108). Separate from the dialogue while it
    /// is tested; off, a tag says its stand-in.</summary>
    [SettingKey("speech", "termNames", "Term names", Order = 1180, Description = "The skill and " +
        "condition names a line's tags stand for. Off says the tag's stand-in.")]
    TermNames,

    /// <summary>Archetype, enemy, Royal Virtue and item names said for their tags in a line (#108, #83), pinned by the
    /// lines around them but not yet heard. Separate from the term names while it is tested.</summary>
    [SettingKey("speech", "moreTermNames", "More term names", Order = 1181, Description = "The " +
        "Archetype, enemy, Royal Virtue and item names a line's tags stand for. Off, an Archetype or an item says its " +
        "stand-in and the others are left out. Needs `termNames`.")]
    MoreTermNames,

    /// <summary>A Royal Virtue rise saying its virtue and how much it rose (#1720), the amount read from the line's
    /// message variable, not yet heard. Its own setting while it is tested.</summary>
    [SettingKey("speech", "virtueRise", "Virtue rise", Order = 1182, Description = "A Royal Virtue " +
        "rise saying which virtue rose and by how much, such as \"Your Royal Virtue of Courage increased by 2!\". " +
        "Needs `dialogue`.")]
    VirtueRise,

    /// <summary>A name tag whose name can't be read saying "name", reported in dev mode, rather than being dropped
    /// (#107). Separate from the dialogue while it is tested.</summary>
    [SettingKey("speech", "nameStandIn", "Name stand-in", Order = 1183, Description = "A name a " +
        "line's tag stands for that the mod can't read said as \"name\", rather than left out.")]
    NameStandIn,

    /// <summary>Button icons saying the button the screen draws on a controller, and "key" on the keyboard (#109).
    /// Separate from the dialogue while it is tested.</summary>
    [SettingKey("speech", "buttonNames", "Button names", Order = 1185, Description = "A button " +
        "icon in a line said as the controller button it shows, where known, or as \"key\" after keyboard input. " +
        "Needs `termNames`.")]
    ButtonNames,

    /// <summary>A choice saying "Choice, N options", the options spoken as focus moves, not every option up front
    /// (#730). Separate from the dialogue.</summary>
    [SettingKey("speech", "choiceCount", "Choice count", Order = 1190, Description = "A reply choice saying how many " +
        "options there are, with each option said as the focus moves, rather than every option up front. Needs " +
        "`dialogue`.")]
    ChoiceCount,

    /// <summary>A choice's options held until the select window opens, not said at once after the prompt (#744).
    /// Separate from the dialogue while it is tested.</summary>
    [SettingKey("speech", "choiceDelay", "Choice delay", Order = 1200, Description = "A reply " +
        "choice's options waiting until they are on screen, not said straight after the prompt. Needs `dialogue`.")]
    ChoiceDelay,

    /// <summary>A dialogue window closing stopping the line still being spoken (#676). Separate from the dialogue
    /// while it is tested.</summary>
    [SettingKey("speech", "windowCloseStop", "Window close stop", Order = 1210, Description = "A " +
        "closed dialogue window stopping the line still being spoken. Needs `dialogue`.")]
    WindowCloseStop,

    /// <summary>The context keys in dialogue (#879): stop the speech, who is speaking, the line on screen. Its own
    /// setting while it is tested.</summary>
    [SettingKey("speech", "dialogueKeys", "Dialogue keys", Order = 1213, Description = "In " +
        "dialogue, the keys that stop the speech, say who is speaking and say the line on screen, with the reader on " +
        "or off.")]
    DialogueKeys,

    /// <summary>The game's day-count lines and arrival narration, spoken when the window shows them (#908). Its own
    /// setting while it is tested.</summary>
    [SettingKey("speech", "narration", "Narration", Order = 1217, Description = "The day count " +
        "(\"1 day remains\") and the narration that opens a place, said without a speaker, after the line being " +
        "said rather than over it. Needs `dialogue`.")]
    Narration,

    /// <summary>The subtitles of animated cutscenes, said as the movie shows them (#888). Its own setting while it is
    /// tested.</summary>
    [SettingKey("speech", "movieSubtitles", "Movie subtitles", Order = 1218, Description = "The " +
        "subtitles of animated cutscenes, such as the opening movie, said without a speaker, after the line being " +
        "said rather than over it, and only when the voice language differs from the text language (Japanese " +
        "voices with English text); with the same language, or an unknown voice, nothing is said. Needs `dialogue`.")]
    MovieSubtitles,

    /// <summary>The game's message log read line by line as the player moves through it (#685). Its own setting while
    /// it is tested.</summary>
    [SettingKey("speech", "messageLog", "Message log", Order = 1215, Description = "The game's " +
        "message log, the backlog of recent dialogue, saying each line's speaker, words and position as you move " +
        "through it.")]
    MessageLog,

    /// <summary>Speaker names kept per scene (#1408): a voiced line names its speaker only the first time they talk in
    /// the scene, an unvoiced line only when the speaker changes, and the window closing between lines is no change.
    /// The scene ends when free roam comes back (<see cref="SceneEnds"/>). Its own setting while it is tested.</summary>
    [SettingKey("speech", "speakerOncePerScene", "Speaker once per scene", Order = 1216,
        Description = "In a voiced scene, each speaker named only the first time they talk; in an unvoiced one, " +
        "only when the speaker changes, not again after the dialogue box closes between lines. A scene ends when " +
        "you can walk freely again. Needs `dialogue`.")]
    SpeakerOncePerScene,

    /// <summary>Scene descriptions from the scene cards (#1563, ADR 0027, ADR 0031): a scene's summary, its box
    /// descriptions on the details key, and a movie's card and recap (<see cref="SceneDescriptions"/>). Its own
    /// setting while it is tested.</summary>
    [SettingKey("speech", "sceneDescriptions", "Scene descriptions", Order = 1214,
        Description = "Described cutscenes, where the mod has a description for the scene: a short summary as " +
        "the scene opens when it starts in a silence long enough for it, else after the scene's first unvoiced line; " +
        "the description of what is on screen when you press the details key (F3, or R3 on the pad) during " +
        "the scene, where the game does not get that key unless a menu is open or two minutes pass with no line; and a movie's recap on " +
        "the details key after it, with its description before it plays only when the movie does not pause for its " +
        "descriptions (`movieCuePauses`). With nothing to read, the key plays a short, quiet knock (`sounds.nothingToRead`). " +
        "The repeat key reads a description again. Needs `dialogue`.")]
    SceneDescriptions,

    /// <summary>Movie pauses at described moments (#1018, #822's design, <see cref="MovieCueDescriptions"/>): a movie's
    /// essential <c>cue</c> entries pause it at their time and say the description, its detail ones only when the details
    /// key asks (#2489), with no card said before it (#2160), and Confirm resumes it (the taught way,
    /// decided on #1018), as does the details key; while it waits the game gets no input (<see cref="MovieHoldKeys"/>). On
    /// since the chapter 1 descriptions were judged with it (#2493).</summary>
    [SettingKey("speech", "movieCuePauses", "Movie description pauses", Order = 1250,
        Description = "In an animated cutscene with descriptions, the movie waits at each essential described " +
        "moment while its description is read, with no summary before it. It does not wait at a minor detail: press the " +
        "details key (F3, or R3 on the pad) while the movie plays to pause it and hear the latest one since it last " +
        "waited. The movie goes on when you press Confirm (Enter or Space, or A on the pad) or the details key, or by " +
        "itself after a minute. While it waits no other press reaches the game; to skip the movie, let it go on, " +
        "then press Menu or Escape. Needs `sceneDescriptions`.")]
    MovieCuePauses,

    /// <summary>A dungeon's rest area menu said as "Rest menu", and its row that goes back to the dungeon said to leave
    /// (#2041, <see cref="Dialogue.RestMenu"/>). Passed by ear 2026-12-17.</summary>
    [SettingKey("speech", "restMenu", "Rest menu", Order = 1251, Description = "A dungeon's rest area " +
        "menu saying \"Rest menu\" when it opens, and \"leaves the rest area\" on the row that goes back to the dungeon. " +
        "Off, its rows are said as any choice's. Needs `dialogue`.")]
    RestMenu,

    /// <summary>A line the game asks for while the one before it is still up, said when it shows rather than at the request
    /// (#1759, <see cref="EarlyLine"/>). Testing until heard in the game.</summary>
    [SettingKey("speech", "lineWhenShown", "Line when shown", Testing = true, Order = 1252, Description = "A dialogue " +
        "line the game prepares early, while the line before it is still up, said when it appears and not seconds " +
        "before. Needs `dialogue`.")]
    LineWhenShown,

    /// <summary>The flag key for scene descriptions (#1021, <see cref="DescriptionFlags"/>): a press during or right
    /// after a description logs a flag on it to the report log. Testing, for testers' feedback.</summary>
    [SettingKey("speech", "descriptionFlags", "Description flags", Order = 1247,
        Description = "The flag key (8) for scene descriptions: press it during or up to 30 seconds after a " +
        "description to note it in the report log for fixing. Once is too long, twice wrong, three times missing " +
        "something, four times too early, five times too late, six times clears the flag. Needs `sceneDescriptions`.")]
    DescriptionFlags,

    /// <summary>The repeat binding says the loot screen's item description again (#1305). Its own setting while it is
    /// tested.</summary>
    [SettingKey("speech", "repeatLoot", "Repeat loot description", Order = 1248,
        Description = "The repeat key (R, or X on the pad) says a chest's item description again, for up to 30 " +
        "seconds after the loot screen said it. The game still gets the key. Needs `dialogue`.")]
    RepeatLoot,

    /// <summary>The repeat binding says a menu's focused row again (#1305). Its own setting while it is tested.</summary>
    [SettingKey("speech", "repeatRow", "Repeat focused row", Order = 1249,
        Description = "The repeat key (R, or X on the pad) says the focused row of a menu again, Key Configuration " +
        "included, but not while Key Configuration waits for a key to bind. The game still gets the key. On an " +
        "opened quest, where the game's Jump to Map is on the same button, it says nothing; R, or the key you set, " +
        "still repeats there. Needs `dialogue`.")]
    RepeatRow,
}
