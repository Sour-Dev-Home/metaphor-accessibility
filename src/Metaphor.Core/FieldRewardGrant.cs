using System.Buffers.Binary;

namespace Metaphor.Core;

/// <summary>One item a field reward grant hands out: an item ID (an <c>&lt;ITEM n&gt;</c> tag's, named through the item
/// tables) and how many.</summary>
public sealed record FieldRewardItem(int ItemId, int Count);

/// <summary>The items one field reward grant hands to the Result box (#696), decoded from the request
/// <c>UUIC_Field_Reward</c>'s grant (<c>0xfcb8b0</c>) takes, game build 548ddc95…, Steam build 18330018, Ghidra 12.2
/// (docs/findings/field-reward-grant-request-static.md). The request is <c>0x80</c> bytes: seven <c>int</c> numbers
/// (a field defeat's two EXP sums with their bonuses, money, MAG and the enemy's level; which sum is EXP and which
/// archetype EXP is <c>[NEEDS VERIFICATION]</c>), then a
/// <c>fw::StaticArray&lt;UUIC_Field_Reward::Arg::GetItem,10&gt;</c> at <c>+0x20</c> whose ten slots of
/// <c>{ int id, int count }</c> sit at <c>+0x30</c>; an ID of 0 is an empty slot.</summary>
public sealed record FieldRewardGrant(IReadOnlyList<FieldRewardItem> Items)
{
    /// <summary>The bytes the grant's request holds.</summary>
    public const int Length = 0x80;

    /// <summary>The item array's slot count, which the grant reads as how many slots to copy.</summary>
    public const int SlotCountOffset = 0x28;

    /// <summary>The first item slot: the array's inline data (its slots 1 and 2 return <c>this + 0x10</c>).</summary>
    public const int ItemsOffset = 0x30;

    /// <summary>The slots the array holds; its constructor sets the count to this.</summary>
    public const int Slots = 10;

    private const int SlotLength = 8;

    /// <summary>The grant in <paramref name="request"/>, or null when it is too short or its slot count isn't the
    /// array's ten, so a request laid out otherwise is never read as one.</summary>
    public static FieldRewardGrant? From(ReadOnlySpan<byte> request)
    {
        if (request.Length < Length || BinaryPrimitives.ReadInt32LittleEndian(request[SlotCountOffset..]) != Slots)
        {
            return null;
        }
        var items = new List<FieldRewardItem>();
        for (var slot = 0; slot < Slots; slot++)
        {
            var at = ItemsOffset + (slot * SlotLength);
            var id = BinaryPrimitives.ReadInt32LittleEndian(request[at..]);
            if (id != 0)
            {
                items.Add(new FieldRewardItem(id, BinaryPrimitives.ReadInt32LittleEndian(request[(at + 4)..])));
            }
        }
        return new FieldRewardGrant(items);
    }
}
