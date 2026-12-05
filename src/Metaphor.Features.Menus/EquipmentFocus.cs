using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the camp Equipment screen's focus (#217): on entering the character list, "Equipment" and the
/// position, then each move's position ("n of total", or "n" when the game's count can't be read), each cutting off the
/// last, on the characters, the slots, a slot's items and the swap's characters. A character row adds the member's name
/// and archetype, the specific one when the list fetched it (<see cref="ClassNames"/>, #857), row 0 the protagonist's typed name (<see cref="ProtagonistName"/>), since his isn't a message; slot row
/// 0 says the archetype, rows 1 to 4 their label and the item worn in it; entering the swap says its question first.
/// Names come from the block the game fetches for the focused character between the move's cursor records. A slot's
/// item list names its rows from the equipment names the game fetches for the rows coming into view (#923, see
/// <see cref="ViewRows"/>). The swap's row says the member whose character ID the hook read for it (#1105,
/// <see cref="EquipSwapMembers"/>, the ID's numbering <c>[NEEDS VERIFICATION]</c>), since the swap fetches no name. The
/// item list's worn row, the one it opens on until a sort, adds <see cref="Equipped"/>. A worn item's effect, fetched just before its
/// name (<see cref="EffectFlags"/>), follows its description on the details key and, when short, its stats on the slot
/// line; an accessory's isn't said, its description says it (#217). A sort says "Sorted by Hit" and the like first
/// (<see cref="EquipmentSortLabels"/>, #1368). Safe to call from several threads.</summary>
/// <remarks>Classes on build 548ddc95 (docs/raw-sources/screen-class-session-2026-11-17.md): the characters, slots,
/// items and swap, in that order. The block (docs/raw-sources/item-equipment-menus-message-log-2026-11-22.md): the
/// member's <c>CharaName.msg</c> serial (flags 9), the archetype's <c>ATCategoryName.msg</c> serial (flags 8), then each
/// slot's label followed by its worn item's <c>Equip_Message_1.msg</c> name (flags 8)
/// (docs/findings/equipment-character-archetype-serials-static.md). The protagonist's block has no member, and
/// Gallica's no archetype and no slot labels: only her name and worn items (2026-11-23 session, build 0c122d3, Steam
/// 18330018: <c>CharaName_PC11_Gallica</c> then four equipment names, where the archetype-led block kept Basilio's, #216).
/// So any member or archetype fetched after a cursor record starts the next block, and a worn item fills the slot of its
/// kind (<see cref="EquipmentKinds"/>), the slots' order.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.EquipmentMenu)]
public sealed class EquipmentFocus : IScreenObserver, ISerialResolveObserver, ICursorObserver, IScreenDetails
{
    /// <summary>The character list, by its owner's class on build 548ddc95.</summary>
    public static Screen Characters { get; } = new("Equipment", "EquipCharaSelChoice@ope@ui@app");

    /// <summary>The slot list.</summary>
    public static Screen Slots { get; } = new("Equipment slots", "EquipPartsChoice@ope@ui@app");

    /// <summary>The list of items for a slot.</summary>
    public static Screen Items { get; } = new("Equipment items", "EquipMenuItemList@ope@ui@app");

    /// <summary>The characters a swap can go to.</summary>
    public static Screen Swap { get; } = new("Equipment swap", "EquipSwapCharaSelChoice@ope@ui@app");

    /// <summary>All the Equipment screens.</summary>
    public static IReadOnlyList<Screen> Screens { get; } = [Characters, Slots, Items, Swap];

    // The slot rows 1 to 4 are System_General_30 to _33, serials 1511 to 1514 in System_Message.msg, which the game fetches
    // after each character's archetype name (docs/findings/item-equipment-menu-names-from-resolves.md).
    private const int FirstSlotSerial = 1511;
    private const int SlotRows = 4;

    // The flags the block fetches the member's name, and the archetype's and worn items' names, with.
    private const int MemberFlags = 9;
    private const int NameFlags = 8;

    /// <summary>The flags a worn item's description is fetched with, after its name (#907,
    /// docs/findings/item-equipment-menu-names-from-resolves.md).</summary>
    public const int DescriptionFlags = 7;

    /// <summary>The flags the block fetches a worn item's effect with (Equip_Message_3.msg), just before the item's
    /// name: the Equipment block on 2026-12-04 (docs/findings/equipment-effect-serials.md).</summary>
    public const int EffectFlags = 6;

    // The accessory slot row: an accessory's description already says its effect (Dodger Ring's on 2026-12-04, #217;
    // that every accessory's does is [NEEDS VERIFICATION]).
    private const int AccessoryRow = 4;

    // The longest effect the slot line says, in words; a longer one is left to the details key (#217).
    private const int SlotLineEffectWords = 6;

    /// <summary>Whether the details key says a worn item's description, from its setting; on when not given.</summary>
    public Func<bool> DescriptionsOn { get; init; } = () => true;

    // The swap's question, MainMenu_Equip_25 (serial 1478, System_Message.msg), which the game fetches as the swap opens
    // (docs/raw-sources/menus-by-ear-session-message-log-2026-11-22.md). The characters' names aren't known yet.
    private const int SwapQuestionSerial = 1478;

    private readonly IAnnouncer announcer;
    private readonly MessageSerials? serials;
    private readonly TextCleaner? cleaner;
    private readonly Lock gate = new();
    private readonly int?[] worn = new int?[SlotRows];

    /// <summary>What the item list's worn row adds before its position (#217).</summary>
    public const string Equipped = "equipped";

    // The description fetched after each worn item's name (flags 7), and the slot whose name came last (#907).
    private readonly int?[] wornDescriptions = new int?[SlotRows];
    private int? lastWorn;

    // Each worn item's effect, and the effect fetched for the next worn item's name (#217).
    private readonly int?[] wornEffects = new int?[SlotRows];
    private int? pendingEffect;
    private int? member;
    private int? archetype;

    // Whether a block is being fetched: from its first member or archetype until the next cursor record.
    private bool blockOpen;

    /// <summary>The item list's rows on view, an inference <c>[NEEDS VERIFICATION]</c> (see
    /// <see cref="EquipmentItemRows.ViewRows"/>).</summary>
    public const int ViewRows = EquipmentItemRows.ViewRows;

    // The item list's stat header, fetched (flags 8) just before its rows' names: MainMenu_Equip_03 on the weapon list
    // (docs/raw-sources/item-equipment-menus-message-log-2026-11-22.md), MainMenu_Equip_06 ("DEF") on the armour and
    // gear lists, after the member's block when the list fetches it again
    // (docs/findings/equipment-item-list-refetches-its-view.md).
    private static readonly string[] ListHeaders = ["MainMenu_Equip_03", "MainMenu_Equip_06"];

    // The item list's rows, named from the names fetched for them (#923).
    private readonly EquipmentItemRows itemRows = new();

    // The slot row last focused, whose items the item list shows.
    private int slot;

    // Each row's current archetype, as the character list fetches them all in row order before a cursor record, each
    // from ClassName.msg with the member flags (#857, docs/findings/class-name-and-battle-item-tab-serials.md).
    private readonly List<int> classes = [];
    private bool classRunOpen;

    // The character row last focused, whose slots the slot list shows.
    private int character;

    public EquipmentFocus(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

    /// <summary>The Equipment screens with the rows named from the names the game fetches.</summary>
    public EquipmentFocus(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner)
        : this(announcer)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.serials = serials;
        this.cleaner = cleaner;
    }

    /// <summary>The protagonist's name as the player typed it, or null when it can't be read; row 0 of the character
    /// list says it before his archetype.</summary>
    public Func<string?>? ProtagonistName { get; init; }

    /// <summary>The name a character ID goes by now, or null when it can't be read; the swap's rows are character IDs
    /// (<see cref="EquipSwapMembers"/>, #1105).</summary>
    public Func<int, string?>? MemberName { get; init; }

    // The swap row's member: the protagonist's typed name, else the name of the character the row holds.
    private string? SwapMember(int character) =>
        character == EquipSwapMembers.Protagonist ? ProtagonistName?.Invoke() : MemberName?.Invoke(character);

    /// <summary>The archetype ranks of the members the character rows name (#935), or null when they can't be
    /// read.</summary>
    public MemberRanks? Ranks { get; init; }

    /// <summary>Whether the character list's details key says the rank, while tested (#935).</summary>
    public Func<bool> RanksOn { get; init; } = () => false;

    /// <summary>Speaks the focus when an Equipment screen is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen is null || !Screens.Contains(change.Screen) || change.Change == ScreenChange.Left
            || change.Index < 0)
        {
            return;
        }
        var heading = change.Change != ScreenChange.Entered ? ""
            : change.Screen == Characters ? $"{Characters.Name}, "
            : change.Screen == Swap && serials?.TextOf(SwapQuestionSerial, cleaner!) is { } question
                ? question + (question[^1] is '.' or '?' or '!' ? " " : ", ")
                : "";
        announcer.Announce(new Announcement(heading + Line(change), Interrupt: true));
    }

    /// <summary>Takes the focused character's block: the member, the archetype and each slot's worn item.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (serials is null)
        {
            return;
        }
        var serial = resolve.Serial;
        var kind = resolve.Flags == NameFlags ? EquipmentKinds.Of(serials, serial) : null;
        var header = resolve.Flags == NameFlags && serials.FindBySerial(serial)?.Label is { } label
            && ListHeaders.Contains(label, StringComparer.Ordinal);
        lock (gate)
        {
            if (header)
            {
                // The item list's rows come after its header, also when it fetched the member's block again first.
                blockOpen = false;
                itemRows.DropBatch();
            }
            else if (resolve.Flags == MemberFlags && serials.InFile(serial, MessageSerials.ClassNames))
            {
                if (!classRunOpen)
                {
                    classes.Clear();
                    classRunOpen = true;
                }
                classes.Add(serial);
            }
            else if (resolve.Flags == MemberFlags && serials.InFile(serial, MessageSerials.CharacterNames))
            {
                StartBlock(serial);
            }
            else if (resolve.Flags == NameFlags && serials.InFile(serial, MessageSerials.ArchetypeNames))
            {
                // The member's block goes on with their archetype; one that has its archetype, or none open, is the
                // protagonist's, which fetches no member.
                if (!blockOpen || archetype is not null)
                {
                    StartBlock(null);
                }
                archetype = serial;
            }
            else if (blockOpen && kind is { } slot && worn[slot] is null)
            {
                worn[slot] = serial;
                lastWorn = slot;
                wornEffects[slot] = pendingEffect;
                pendingEffect = null;
            }
            else if (blockOpen && resolve.Flags == EffectFlags && serials.InFile(serial, MessageSerials.EquipmentEffects))
            {
                // An item's effect comes just before its name: the same Dragon Katana had none in two blocks, while
                // the effect after it went with the armour that followed (docs/findings/equipment-effect-serials.md).
                pendingEffect = serial;
            }
            else if (blockOpen && kind is not null)
            {
                // A worn name fetched again takes the effect before it, so it can't go to the next slot's item.
                pendingEffect = null;
            }
            else if (blockOpen && resolve.Flags == DescriptionFlags && lastWorn is { } described
                && serials.InFile(serial, MessageSerials.EquipmentDescriptions))
            {
                // A worn item's description comes right after its name (#907).
                wornDescriptions[described] = serial;
                lastWorn = null;
            }
            else if (!blockOpen && kind is not null)
            {
                // Outside a character's block, an equipment name is an item list row's (#923).
                itemRows.Fetched(serial);
            }
        }
    }

    /// <summary>The description of the item worn in the focused slot, for the details key (#907): the one the game fetched
    /// after its name, after the item's stats from <see cref="Equipment"/> (#932). On the item list, the row's item's
    /// stats and description, by its item ID. Null on another screen or row, for a slot with none, or when it is off.
    /// On the character list, the row's
    /// member's archetype rank while <see cref="RanksOn"/> (#935); its maximum isn't known, so it isn't said.</summary>
    public string? Details(ScreenEvent focus)
    {
        ArgumentNullException.ThrowIfNull(focus);
        if (focus.Screen == Characters)
        {
            return RankLine(focus.Index);
        }
        if (serials is null || !DescriptionsOn())
        {
            return null;
        }
        if (focus.Screen == Items)
        {
            var name = NameOf(focus.RowId);
            return Described(name, name is { } known ? DescriptionOf(known) : null);
        }
        if (focus.Screen != Slots || focus.Index < 1 || focus.Index > SlotRows)
        {
            return null;
        }
        int? item;
        int? description;
        int? effect;
        lock (gate)
        {
            item = worn[focus.Index - 1];
            description = wornDescriptions[focus.Index - 1];
            effect = SaidEffect(focus.Index);
        }
        var described = Described(item, description);
        var effectText = effect is { } effectSerial ? serials.TextOf(effectSerial, cleaner!) : null;
        return effectText is null ? described : described is null ? effectText : $"{described} {effectText}";
    }

    // The effect fetched for slot row's worn item, but not an accessory's, whose description says it. Call under gate.
    private int? SaidEffect(int row) => row is >= 1 and <= SlotRows and not AccessoryRow ? wornEffects[row - 1] : null;

    // The slot line's effect: one of at most SlotLineEffectWords words, its closing full stop dropped (#217).
    private string? ShortEffect(int? effect)
    {
        var text = effect is { } known ? serials!.TextOf(known, cleaner!)?.Trim().TrimEnd('.') : null;
        return text is { Length: > 0 }
            && text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= SlotLineEffectWords ? text : null;
    }

    /// <summary>The equipment tables, by item ID and by name (#923, #932): the item list's rows are named by their
    /// item IDs, and a row's or worn item's details say its stats. Null leaves the rows to the fetched names and the
    /// details to the description.</summary>
    public IEquipmentItems? Equipment { get; init; }

    /// <summary>Whether <see cref="Equipment"/> is used: the item IDs' read and the stats wait on a by-ear check, so
    /// they follow the screens' testing setting.</summary>
    public Func<bool> EquipmentOn { get; init; } = () => true;

    // The stats spoken in full, by EquipmentStat kind: NVDA reads the game's ATK, HIT, DEF and EVA (System_General_01
    // to _04) badly (#217).
    // "Hit" as the screen shows HIT, written so NVDA says the word (maintainer, by ear 2026-12-01e, #217).
    private static readonly string[] StatWords = ["Attack", "Hit", "Defence", "Evasion"];

    // The name serial of the item with ID id, from its record's name label hash, when the ID's category is the focused
    // slot's (weapons 0 for slot row 1, accessories 3 for row 4), so a misread ID says the row's position instead.
    private int? NameOf(int? id) =>
        id is { } known && known >> 12 == Volatile.Read(ref slot) - 1 && EquipmentOn() && Equipment?.ById(known) is { } item
            ? serials!.FindByLabelHash(MessageSerials.EquipmentNames, item.NameHash)
            : null;

    // The description of the item named by serial name: WeaponName_X's is WeaponText_X, as the slot block fetches them
    // (ArmorName_Clothes_23 and ArmorText_Clothes_23 in the 2026-11-30 session log).
    private int? DescriptionOf(int name) =>
        serials!.FindBySerial(name)?.Label is { } label && label.IndexOf("Name_", StringComparison.Ordinal) is var at and >= 0
            ? serials.FindByLabelHash(MessageSerials.EquipmentDescriptions,
                MessageLibrary.LabelHash(string.Concat(label.AsSpan(0, at), "Text_", label.AsSpan(at + 5))))
            : null;

    /// <summary>"Attack 299, Hit 99." for an item, in words (the shop's details use it too, #197); null when it has
    /// no stats.</summary>
    internal static string? Stats(EquipmentItem? item) => StatList(item) is { } list ? list + "." : null;

    // "Attack 299, Hit 99" with no full stop, for the slot line (#217).
    private static string? StatList(EquipmentItem? item) =>
        item is { Stats.Count: > 0 }
            ? string.Join(", ", item.Stats.Select(stat => string.Create(CultureInfo.InvariantCulture,
                $"{StatWords[stat.Kind]} {stat.Value}")))
            : null;

    /// <summary>The equipment record whose name label is serial <paramref name="name"/>'s: a record holds its name
    /// label's MD5 (docs/findings/equipment-tables-names-and-stats.md). Null for a name that isn't gear (the Item
    /// screen's uses it too, #932).</summary>
    internal static EquipmentItem? Named(MessageSerials serials, IEquipmentItems items, int name) =>
        serials.FindBySerial(name)?.Label is { } label ? items.ByName(MessageLibrary.LabelHash(label)) : null;

    // "Attack 299, Hit 99. <description>" for the item named by serial name (#932), either part left out when it isn't known.
    private string? Described(int? name, int? description)
    {
        var item = name is { } serial && Equipment is { } items && EquipmentOn() ? Named(serials!, items, serial) : null;
        var stats = Stats(item);
        var text = description is { } known ? serials!.TextOf(known, cleaner!) : null;
        return stats is null ? text : text is null ? stats : $"{stats} {text}";
    }

    // "Rank 16" for a character row: row 0 the protagonist's, another the member fetched for it, by name.
    private string? RankLine(int row)
    {
        if (serials is null || Ranks is null || !RanksOn())
        {
            return null;
        }
        int? named;
        lock (gate)
        {
            named = member;
        }
        var name = row == 0 || named is not { } serial ? null : serials.TextOf(serial, cleaner!);
        var found = row == 0 ? Ranks.OfProtagonist() : string.IsNullOrWhiteSpace(name) ? null : Ranks.Of(name);
        return found is { } rank ? string.Create(CultureInfo.InvariantCulture, $"Rank {rank}") : null;
    }

    /// <summary>Ends the block being fetched: the item list fetches equipment names too, which aren't worn. A settled
    /// input on the item list, before the menu screens tell it, names the rows that came into view from the names
    /// fetched since the last input (#923).</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        lock (gate)
        {
            blockOpen = false;
            classRunOpen = false;
            if (!string.Equals(input.ScreenClass, Items.ScreenClass, StringComparison.Ordinal))
            {
                // The swap opens over the item list and goes back to it, so only the slots and characters end a visit.
                itemRows.Elsewhere(keepVisit: string.Equals(input.ScreenClass, Swap.ScreenClass, StringComparison.Ordinal));
                return;
            }
            itemRows.Settle(input, slot is >= 1 and <= SlotRows ? worn[slot - 1] : null);
        }
    }

    private void StartBlock(int? memberSerial)
    {
        member = memberSerial;
        archetype = null;
        Array.Clear(worn);
        Array.Clear(wornDescriptions);
        Array.Clear(wornEffects);
        pendingEffect = null;
        lastWorn = null;
        blockOpen = true;
    }

    // "<names>, n of total", each name left out when it isn't known.
    private string Line(ScreenEvent change)
    {
        // Without serials no worn item is taken, so no row is the worn one.
        if (serials is null)
        {
            return change.Positioned();
        }
        int?[] names;
        string? current = null;
        string? equipped;
        string? sortLine;
        int? effect;
        lock (gate)
        {
            effect = change.Screen == Slots ? SaidEffect(change.Index) : null;
            // The row the screen marks "E": the one the list opens on (#217), or the worn item's after a sort (#1368).
            equipped = change.Screen == Items && itemRows.IsWorn(change.Index, NameOf(change.RowId)) ? Equipped : null;
            sortLine = change.Screen == Items && itemRows.SortedTo is { } mode ? EquipmentSortLabels.Say(slot, mode) : null;
            if (change.Screen == Characters)
            {
                character = change.Index;
            }
            else if (change.Screen == Slots)
            {
                slot = change.Index;
            }
            var archetypeRow = change.Screen == Characters || (change.Screen == Slots && change.Index == 0);
            if (archetypeRow)
            {
                // The row's own archetype when its line is the one fetched for it, else the line (#857).
                current = ClassNames.Current(
                    serials, character < classes.Count ? classes[character] : null, archetype, cleaner!);
            }
            names = change.Screen == Characters ? [change.Index == 0 ? null : member]
                : change.Screen == Items ? [NameOf(change.RowId) ?? itemRows.NameAt(change.Index)]
                : change.Screen != Slots || change.Index == 0 ? []
                : change.Index <= SlotRows ? [FirstSlotSerial + change.Index - 1, worn[change.Index - 1]]
                : [];
        }
        var protagonist = change.Screen == Characters && change.Index == 0 ? ProtagonistName?.Invoke()
            : change.Screen == Swap && change.RowId is { } id ? SwapMember(id)
            : null;
        string?[] said = [sortLine, protagonist, .. names.Select(serial => serial is { } known ? serials.TextOf(known, cleaner!) : null)];
        // A slot row says its worn item's stats after the name, as the details key does (#217), while Equipment is on.
        var wornStats = change.Screen == Slots && change.Index is >= 1 and <= SlotRows && names.Length == 2
            && names[1] is { } wornName && Equipment is { } tables && EquipmentOn()
                ? StatList(Named(serials, tables, wornName))
                : null;
        return change.Positioned([.. said, current, equipped, wornStats, ShortEffect(effect)]);
    }
}
