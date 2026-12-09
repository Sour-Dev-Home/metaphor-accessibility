using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>The focused character's block on the Equipment screens, from the names the game fetches between cursor
/// records: the member, the archetype, and each slot's worn item with its description and effect; and the character
/// list's run of each row's archetype. Not thread-safe: <see cref="EquipmentFocus"/> holds its lock around every
/// call.</summary>
/// <remarks>The block (docs/raw-sources/item-equipment-menus-message-log-2026-11-22.md): the member's
/// <c>CharaName.msg</c> serial (flags 9), the archetype's <c>ATCategoryName.msg</c> serial (flags 8), then each slot's
/// label followed by its worn item's <c>Equip_Message_1.msg</c> name (flags 8)
/// (docs/findings/equipment-character-archetype-serials-static.md). The protagonist's block has no member, and
/// Gallica's no archetype and no slot labels: only her name and worn items (2026-11-23 session, build 0c122d3, Steam
/// 18330018: <c>CharaName_PC11_Gallica</c> then four equipment names, where the archetype-led block kept Basilio's, #216).
/// So any member or archetype fetched after a cursor record starts the next block, and a worn item fills the slot of its
/// kind (<see cref="EquipmentKinds"/>), the slots' order.</remarks>
internal sealed class EquipmentBlock(MessageSerials serials)
{
    /// <summary>The slot rows after the archetype row: weapon, armour, gear and accessory.</summary>
    public const int SlotRows = 4;

    // The flags the block fetches the member's name with.
    private const int MemberFlags = 9;

    /// <summary>The flags the block fetches the archetype's and worn items' names with, and the item list its rows'
    /// names.</summary>
    public const int NameFlags = 8;

    private readonly int?[] worn = new int?[SlotRows];

    // The description fetched after each worn item's name (flags 7), and the slot whose name came last (#907).
    private readonly int?[] wornDescriptions = new int?[SlotRows];
    private int? lastWorn;

    // Each worn item's effect, and the effect fetched for the next worn item's name (#217).
    private readonly int?[] wornEffects = new int?[SlotRows];
    private int? pendingEffect;

    // Each row's current archetype, as the character list fetches them all in row order before a cursor record, each
    // from ClassName.msg with the member flags (#857, docs/findings/class-name-and-battle-item-tab-serials.md).
    private readonly List<int> classes = [];
    private bool classRunOpen;

    /// <summary>The member's name serial; null for the protagonist's block, which fetches none.</summary>
    public int? Member { get; private set; }

    /// <summary>The archetype's name serial, or null when the block fetched none.</summary>
    public int? Archetype { get; private set; }

    /// <summary>Whether a block is being fetched: from its first member or archetype until the next cursor record or
    /// item list header.</summary>
    public bool Open { get; private set; }

    /// <summary>The name serial of the item worn in slot <paramref name="slot"/> (0 to 3), or null.</summary>
    public int? Worn(int slot) => worn[slot];

    /// <summary>The description serial fetched after slot <paramref name="slot"/>'s worn item's name (#907).</summary>
    public int? Description(int slot) => wornDescriptions[slot];

    /// <summary>The effect serial fetched just before slot <paramref name="slot"/>'s worn item's name (#217).</summary>
    public int? Effect(int slot) => wornEffects[slot];

    /// <summary>The ClassName.msg serial the character list fetched for row <paramref name="row"/>, or null.</summary>
    public int? ClassOf(int row) => row < classes.Count ? classes[row] : null;

    /// <summary>Takes a fetched name into the block; false when it isn't the block's. <paramref name="kind"/> is the
    /// slot an equipment name's kind fills (<see cref="EquipmentKinds.Of"/>), or null.</summary>
    public bool Take(SerialResolved resolve, int? kind)
    {
        var serial = resolve.Serial;
        if (resolve.Flags == MemberFlags && serials.InFile(serial, MessageSerials.ClassNames))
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
            Start(serial);
        }
        else if (resolve.Flags == NameFlags && serials.InFile(serial, MessageSerials.ArchetypeNames))
        {
            // The member's block goes on with their archetype; one that has its archetype, or none open, is the
            // protagonist's, which fetches no member.
            if (!Open || Archetype is not null)
            {
                Start(null);
            }
            Archetype = serial;
        }
        else
        {
            return Open && TakeWorn(resolve, kind);
        }
        return true;
    }

    // A worn item's name, its effect or its description, while the block is open.
    private bool TakeWorn(SerialResolved resolve, int? kind)
    {
        var serial = resolve.Serial;
        if (kind is { } slot && worn[slot] is null)
        {
            worn[slot] = serial;
            lastWorn = slot;
            wornEffects[slot] = pendingEffect;
            pendingEffect = null;
        }
        else if (resolve.Flags == EquipmentFocus.EffectFlags && serials.InFile(serial, MessageSerials.EquipmentEffects))
        {
            // An item's effect comes just before its name: the same Dragon Katana had none in two blocks, while
            // the effect after it went with the armour that followed (docs/findings/equipment-effect-serials.md).
            pendingEffect = serial;
        }
        else if (kind is not null)
        {
            // A worn name fetched again takes the effect before it, so it can't go to the next slot's item.
            pendingEffect = null;
        }
        else if (resolve.Flags == EquipmentFocus.DescriptionFlags && lastWorn is { } described
            && serials.InFile(serial, MessageSerials.EquipmentDescriptions))
        {
            // A worn item's description comes right after its name (#907).
            wornDescriptions[described] = serial;
            lastWorn = null;
        }
        else
        {
            return false;
        }
        return true;
    }

    /// <summary>Ends the block being fetched: the item list's header, its rows' names next.</summary>
    public void Close() => Open = false;

    /// <summary>Ends the block and the character list's archetype run, on a cursor record.</summary>
    public void EndInput()
    {
        Open = false;
        classRunOpen = false;
    }

    private void Start(int? memberSerial)
    {
        Member = memberSerial;
        Archetype = null;
        Array.Clear(worn);
        Array.Clear(wornDescriptions);
        Array.Clear(wornEffects);
        pendingEffect = null;
        lastWorn = null;
        Open = true;
    }
}
