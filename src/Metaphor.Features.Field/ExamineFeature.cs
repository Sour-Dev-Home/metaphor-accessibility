using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The field's things to examine and the names for people, doors and things (#661, #784), each with its own
/// on/off key in the settings file: split from <see cref="FieldFeature"/> to keep that file short (#1858). The settings
/// keys, their order and their defaults are unchanged. <see cref="FieldGates"/>, <see cref="FieldView"/> and
/// <see cref="FieldModule"/> gate on these.</summary>
public enum ExamineFeature
{
    /// <summary>The game's objects (<c>fldGmcObject</c>) in the nearby list and the sonar as things to examine (#949,
    /// <see cref="OptInListsGate"/>).</summary>
    [SettingKey("field", "examineObjects", "Objects to examine", Order = 2410, Description = "The " +
        "nearby list also lists the game's field objects you can act on, those a pickup is tied to, as \"Something to " +
        "examine\" under Examine, and the sonar sounds them as objects. Scenery is left out.")]
    ExamineObjects,

    /// <summary>An opened chest said as a plain object (#1306, <see cref="OpenedChestsGate"/>).</summary>
    [SettingKey("field", "openedChests", "Opened chests as objects", Order = 2420, Description = "A " +
        "chest you have already opened is no longer said as a chest: the nearby list says \"Object\" under Examine, " +
        "it isn't called out in reach, and the sonar still sounds it as an object, since you can still walk into it.")]
    OpenedChests,

    /// <summary>A person the game prompts to check, not talk to, said as something to examine (#949,
    /// <see cref="CheckPromptsGate"/>).</summary>
    [SettingKey("field", "checkPrompts", "Things to check as examine points", Order = 2430,
        Description = "Something the game stores as a person but prompts you to check rather than talk to, such as a " +
        "shop's igniter, is said as \"Something to examine\" under Examine in the nearby list, not as a person. Someone " +
        "the game prompts you to listen to stays with people, said with \"listen\", such as \"Igniter Shopper, listen\".")]
    CheckPrompts,

    /// <summary>A thing to examine named by the game's own examine point beside it (#687, <see cref="ExamineNamesGate"/>).
    /// </summary>
    [SettingKey("field", "examineNames", "Names for things to examine", Order = 2440,
        Description = "A thing to examine in the nearby list is called by the name the game gives the examine point " +
        "beside it, such as \"Shop Igniter\", instead of \"Something to examine\". Names you add to the names table " +
        "still come first.")]
    ExamineNames,

    /// <summary>The map's examine points listed as things to examine (#949, <see cref="ExaminePointsGate"/>).</summary>
    [SettingKey("field", "examinePoints", "Examine points", Order = 2450,
        Description = "The places the game lets you examine, such as a shop window, a flower bed or a building you " +
        "can't enter, are listed under Examine in the nearby list by the game's name for them, even with nothing " +
        "else there, and the sonar plays them as objects.")]
    ExaminePoints,

    /// <summary>A person named by the game's own name for them (#687, <see cref="GameNamesGate"/>).</summary>
    [SettingKey("field", "peopleNames", "Names for people", Order = 2460,
        Description = "A person in the nearby list is called by the name the game gives them, such as their " +
        "trade, instead of \"Person\". Someone the game gives no name is still \"Person\", and names you add to " +
        "the names table still come first.")]
    PeopleNames,

    /// <summary>A door named by where the game says it leads (#687, <see cref="GameNamesGate"/>).</summary>
    [SettingKey("field", "doorNames", "Names for doors", Order = 2470,
        Description = "A door in the nearby list is called by the place the game says it leads to, as \"Door to\" a shop, " +
        "street or room, instead of \"Door\". A door the game gives no name is still \"Door\", and names you add " +
        "to the names table still come first.")]
    DoorNames,

    /// <summary>A door the game gives no name named from our map data of the released chapters (#1619, #2186,
    /// <see cref="DoorDestinationsGate"/>).
    /// </summary>
    [SettingKey("field", "doorDestinations", "Door destinations from map data", Order = 2475,
        Description = "With names for doors on, a door the game gives no name is named by where our map data says it " +
        "leads, such as \"Door to the barracks\". A door the data doesn't know is still \"Door\".")]
    DoorDestinations,

    /// <summary>The next door on the guidance's route said when the game holds it shut (#2056, <see cref="DoorAhead"/>).
    /// </summary>
    [SettingKey("field", "shutDoors", "Shut doors on the way", Order = 2477,
        Description = "While the guidance leads you, says \"Shut door ahead\" when the next door on the way is shut, with " +
        "\"marked locked\" when the game shows it as locked. With what locked doors wait for on, the same line adds it. It is " +
        "said once each time guidance starts, also when the door is where it leads. The way still leads to the door, " +
        "where you open it. Nothing is said about a door the mod can't read.")]
    ShutDoors,

    /// <summary>What a locked door waits for, from the mechanisms data (#2223, <see cref="GateWaits"/>).
    /// </summary>
    [SettingKey("field", "gateWaits", "What locked doors wait for", Testing = true, Order = 2478,
        Description = "In a dungeon, a door you step to in the nearby list, or that comes into reach, is followed by what " +
        "our map data says it waits for, such as \"Waits for a switch, 12 steps north\", \"Opens from one side only\" or " +
        "\"Waits for a chest\". Nothing is added when the data doesn't say, or once the switch or chest it waited for " +
        "is used; an item, a quest or a side is said for as long as the door stays shut.")]
    GateWaits,

    /// <summary>When a door the calendar shuts opens, from the door-hours data (#2208, <see cref="DoorOpenTimes"/>).
    /// </summary>
    [SettingKey("field", "doorHours", "When shut doors open", Testing = true, Order = 2479,
        Description = "A door the calendar keeps shut right now, that you step to in the nearby list or that comes into " +
        "reach, is followed by when it opens, such as \"Shut. Opens at night\", \"Shut. Opens in the daytime\" or " +
        "\"Shut. Opens on the 12th\". With shut doors on the way on, that line adds it too. Nothing is added when our " +
        "data doesn't show the calendar shutting the door.")]
    DoorHours,
}
