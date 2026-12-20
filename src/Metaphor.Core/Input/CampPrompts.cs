namespace Metaphor.Core.Input;

/// <summary>The camp menus' and the shop's game keys for the screen keys (#1029). Each screen's choice class returns its
/// guide set (docs/findings/guide-set-by-screen-class-static.md), and the set's worded rows are its prompts, in the
/// table's order, through the player's bindings (docs/findings/camp-screens-prompt-sets-static.md). A row whose sixth
/// field is 2, as every wordless row's is, is left out unless a recording shows it, as the shop's and the follower
/// card's shoulder buttons do (docs/raw-sources/shop-follower-inventory-2026-11-17.md); the follower card's set is
/// known by its prompts, not its class. A screen whose set holds only Confirm and Back has no entry: the general menu
/// line says those. Which rows are drawn at a time is [NEEDS VERIFICATION] by ear per screen. Game build 548ddc95…
/// (Steam build 18330018).</summary>
public static class CampPrompts
{
    // Its own, not GamePrompts', so the two classes' static set-up never waits on the other.
    private static readonly GamePrompt Choose = new("Choose", GameActions.Confirm);
    private static readonly GamePrompt Back = new("Back", GameActions.Cancel);

    private static GamePrompt Shoulders(string does) => new(does, GameActions.ShoulderLeft, GameActions.ShoulderRight);

    /// <summary>Party's member list: set 12. Its Tactics opened the Tactics list in two sessions' logs (the class
    /// finding).</summary>
    public static ScreenPrompts Party { get; } = new("Party", "on the Party screen",
    [
        new("Details", GameActions.Details), Back, new("Change Party", GameActions.Confirm), Shoulders("Formation"),
        new("Tactics", GameActions.PartyTactics),
    ]);

    /// <summary>A member's Status page: set 13.</summary>
    public static ScreenPrompts Status { get; } = new("Status", "on the Status page",
    [
        new("Archetype Details", GameActions.Details), Back, Shoulders("Switch Character"),
        new("Allocate Stats", GameActions.Confirm), new("Royal Virtues", GameActions.RoyalVirtues),
    ]);

    /// <summary>Equipment's member list: set 8.</summary>
    public static ScreenPrompts EquipmentMembers { get; } = new("EquipmentMembers", "on the Equipment screen",
    [
        Choose, Back, new("Archetype Details", GameActions.Details), new("Change Party", GameActions.ScreenAction),
        Shoulders("Formation"),
    ]);

    /// <summary>Equipment's slot list: set 9.</summary>
    public static ScreenPrompts EquipmentSlots { get; } = new("EquipmentSlots", "on the equipment slots",
        [Choose, Back, new("Strongest", GameActions.ScreenAction), new("Archetype Details", GameActions.Details)]);

    /// <summary>Equipment's archetype list: set 11.</summary>
    public static ScreenPrompts EquipmentArchetypes { get; } = new("EquipmentArchetypes", "on the equipment archetypes",
        [Choose, Back, new("Details", GameActions.Details)]);

    /// <summary>The Item screen's archetype pick: set 33.</summary>
    public static ScreenPrompts ItemArchetypes { get; } = new("ItemArchetypes", "on the item's archetype list",
        [Choose, Back, new("Archetype Details", GameActions.Details)]);

    /// <summary>The Calendar: set 25.</summary>
    public static ScreenPrompts Calendar { get; } = new("Calendar", "on the Calendar",
        [Back, new("Travellers' Voices", GameActions.TravellersVoices)]);

    /// <summary>An opened quest: set 19. Its "To Prep Screen" and "To Strategy Room", both on Confirm, are left out:
    /// which one a quest draws, if any in chapter 1, is not known.</summary>
    public static ScreenPrompts QuestDetail { get; } = new("QuestDetail", "on an opened quest",
    [
        Back, new("Jump to Map", GameActions.ScreenAction),
        new("Travellers' Voices", GameActions.TravellersVoices),
    ]);

    /// <summary>The shop's list when it sells: set 102. The 2026-11-17 recording shows its tabs on LB and RB, X Select
    /// and Y Available Archetypes.</summary>
    public static ScreenPrompts ShopSell { get; } = new("ShopSell", "on the shop's Sell list",
    [
        Choose, Back, Shoulders("Switch Tabs"), new("Select", GameActions.ScreenAction),
        new("Available Archetypes or Party Display", GameActions.ShopDisplay),
    ]);

    /// <summary>The shop's list otherwise: set 103, the Sell list's without Select. The getter returns set 107, Back
    /// alone, on a third kind of list that is [NEEDS VERIFICATION].</summary>
    public static ScreenPrompts ShopBuy { get; } = new("ShopBuy", "on the shop's list",
    [
        Choose, Back, Shoulders("Switch Tabs"),
        new("Available Archetypes or Party Display", GameActions.ShopDisplay),
    ]);

    /// <summary>The shop's quantity box: set 106.</summary>
    public static ScreenPrompts ShopQuantity { get; } = new("ShopQuantity", "on the shop's quantity box",
        [Choose, Back, new("Max", GameActions.Max), new("Min", GameActions.Min)]);

    /// <summary>The follower card: set 16, the only set with "Ability Details"; the 2026-11-17 recording shows Y Ability
    /// Details, B Back and LB and RB switching the follower. Set 16's "Go", on Confirm, wasn't seen, so it is left
    /// out.</summary>
    public static ScreenPrompts Followers { get; } = new("Followers", "on the Followers screen",
        [Back, new("Ability Details", GameActions.Details), Shoulders("Switch Character")]);

    /// <summary>Every screen above.</summary>
    public static IReadOnlyList<ScreenPrompts> All { get; } =
    [
        Party, Status, EquipmentMembers, EquipmentSlots, EquipmentArchetypes, ItemArchetypes, Calendar, QuestDetail,
        ShopSell, ShopBuy, ShopQuantity, Followers,
    ];
}
