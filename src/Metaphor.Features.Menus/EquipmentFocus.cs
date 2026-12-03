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
/// item list's worn row, the one it opens on, adds <see cref="Equipped"/>; the sort key is not spoken yet
/// (docs/findings/equipment-item-list-sort-fields-static.md). Safe to call from several threads.</summary>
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
    private int? member;
    private int? archetype;

    // Whether a block is being fetched: from its first member or archetype until the next cursor record.
    private bool blockOpen;

    /// <summary>The item list's rows on view, an inference <c>[NEEDS VERIFICATION]</c> by ear (#923): on build
    /// 548ddc95 (Steam 18330018) an 18-row list opened at index 5 with row 0 first on view fetched five equipment names
    /// (flags 8), and moving to index 4 fetched none (2026-11-24 session, #923); a 7-row list opened on its worn item
    /// fetched five, all but the worn one's (docs/findings/item-equipment-menu-names-from-resolves.md). Six lines, less
    /// the worn row the list opens on, fit both. A batch that doesn't fit stops the naming for that visit, so a wrong
    /// guess falls back to positions instead of naming the wrong row.</summary>
    public const int ViewRows = 6;

    // The item list's stat header, fetched (flags 8) just before its rows' names: MainMenu_Equip_03 on the weapon list
    // (docs/raw-sources/item-equipment-menus-message-log-2026-11-22.md), MainMenu_Equip_06 ("DEF") on the armour and
    // gear lists, after the member's block when the list fetches it again
    // (docs/findings/equipment-item-list-refetches-its-view.md).
    private static readonly string[] ListHeaders = ["MainMenu_Equip_03", "MainMenu_Equip_06"];

    // The item list's names fetched since the last cursor input, the rows named so far, the rows on view, the worn row
    // (where the list opened, when the slot has an item) and whether the fetches stopped fitting the view (#923).
    private readonly List<int> itemBatch = [];
    private readonly Dictionary<int, int> itemRows = [];
    private (int First, int End) itemView;
    private int? wornRow;
    private int? wornItem;
    private bool itemsUnknown;
    private bool itemsVisit;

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
                itemBatch.Clear();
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
            }
            else if (blockOpen && resolve.Flags == DescriptionFlags && lastWorn is { } described
                && serials.InFile(serial, MessageSerials.EquipmentDescriptions))
            {
                // A worn item's description comes right after its name (#907).
                wornDescriptions[described] = serial;
                lastWorn = null;
            }
            else if (!blockOpen && kind is not null && !itemBatch.Contains(serial))
            {
                // Outside a character's block, an equipment name is an item list row's (#923).
                itemBatch.Add(serial);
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
        lock (gate)
        {
            item = worn[focus.Index - 1];
            description = wornDescriptions[focus.Index - 1];
        }
        return Described(item, description);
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
    internal static string? Stats(EquipmentItem? item) =>
        item is { Stats.Count: > 0 }
            ? string.Join(", ", item.Stats.Select(stat => string.Create(CultureInfo.InvariantCulture,
                $"{StatWords[stat.Kind]} {stat.Value}"))) + "."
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
            var batch = itemBatch.ToList();
            itemBatch.Clear();
            if (!string.Equals(input.ScreenClass, Items.ScreenClass, StringComparison.Ordinal))
            {
                // The swap opens over the item list and goes back to it, so only the slots and characters end a visit.
                if (!string.Equals(input.ScreenClass, Swap.ScreenClass, StringComparison.Ordinal))
                {
                    itemsVisit = false;
                }
                return;
            }
            if (input.IsMove)
            {
                return;
            }
            if (!itemsVisit)
            {
                itemsVisit = true;
                itemRows.Clear();
                itemView = (0, 0);
                itemsUnknown = false;
                wornItem = slot is >= 1 and <= SlotRows ? worn[slot - 1] : null;
                wornRow = wornItem is null ? null : input.Index;
            }
            TakeView(input, batch);
        }
    }

    // Names the rows that came into view, in order, the worn row left out, when the batch fits them, or every row on view
    // when it fits those: a scroll, and the return from the swap, can fetch the whole view again
    // (docs/findings/equipment-item-list-refetches-its-view.md). Else stops naming.
    private void TakeView(CursorInput input, List<int> batch)
    {
        var end = input.Row + ViewRows;
        if (input.Count is { } count)
        {
            end = Math.Min(end, count);
        }
        var (first, last) = itemView;
        var onView = Enumerable.Range(input.Row, Math.Max(0, end - input.Row)).Where(row => row != wornRow).ToList();
        var arrived = onView.Where(row => row < first || row >= last).ToList();
        itemView = (input.Row, end);
        if (batch.Count == 0 || itemsUnknown)
        {
            return;
        }
        var rows = batch.Count == arrived.Count ? arrived : batch.Count == onView.Count ? onView : null;
        if (rows is null)
        {
            itemsUnknown = true;
            itemRows.Clear();
            return;
        }
        for (var at = 0; at < batch.Count; at++)
        {
            itemRows[rows[at]] = batch[at];
        }
    }

    // The item list row's name serial, or null when it isn't known.
    private int? ItemAt(int index) =>
        itemsUnknown ? null
        : index == wornRow ? wornItem
        : itemRows.TryGetValue(index, out var serial) ? serial
        : null;

    private void StartBlock(int? memberSerial)
    {
        member = memberSerial;
        archetype = null;
        Array.Clear(worn);
        Array.Clear(wornDescriptions);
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
        lock (gate)
        {
            // The list opens on the item worn in the slot (#217), the row the screen marks "E".
            equipped = change.Screen == Items && change.Index == wornRow ? Equipped : null;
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
                : change.Screen == Items ? [NameOf(change.RowId) ?? ItemAt(change.Index)]
                : change.Screen != Slots || change.Index == 0 ? []
                : change.Index <= SlotRows ? [FirstSlotSerial + change.Index - 1, worn[change.Index - 1]]
                : [];
        }
        var protagonist = change.Screen == Characters && change.Index == 0 ? ProtagonistName?.Invoke()
            : change.Screen == Swap && change.RowId is { } id ? SwapMember(id)
            : null;
        string?[] said = [protagonist, .. names.Select(serial => serial is { } known ? serials.TextOf(known, cleaner!) : null)];
        return change.Positioned([.. said, current, equipped]);
    }
}
