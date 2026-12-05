using System.Buffers.Binary;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>Where the travel map's layout (<c>sortie::map::Main</c>) keeps its regions and their places, and how one
/// region's bytes become <see cref="TravelMapPlace"/>s (#1579). Offsets are our reading of game build 548ddc95… (Steam
/// build 18330018): docs/findings/travel-map-pin-jump-static.md.</summary>
public static class TravelMapLayout
{
    /// <summary>The layout's state (<c>+0x45fef8</c>); 1 is the free pin.</summary>
    public const int State = 0x45fef8;

    /// <summary>The state in which the pin is free and the frame moves it.</summary>
    public const int FreePin = 1;

    /// <summary>The shown place's region, a <c>u32</c>.</summary>
    public const int ShownKind = 0x45fefc;

    /// <summary>The shown place's id, a signed byte; -1 for none.</summary>
    public const int ShownId = 0x45ff00;

    /// <summary>A byte, non-zero while a place is shown.</summary>
    public const int ShownSet = 0x45ff04;

    /// <summary>A byte, 1 while the map takes input.</summary>
    public const int InputOn = 0x460005;

    /// <summary>How many regions the layout holds, a <c>u32</c>.</summary>
    public const int RegionCount = 0x43d258;

    /// <summary>The first region (<c>fw::StaticArray&lt;MapInfoItem, 5&gt;</c>'s inline items).</summary>
    public const int Regions = 0x43d260;

    /// <summary>A region's size.</summary>
    public const int RegionSize = 0x5c70;

    /// <summary>The most regions.</summary>
    public const int MaxRegions = 5;

    private const int PointCount = 0x8;
    private const int Points = 0x10;
    private const int PointSize = 0xd0;
    private const int MaxPoints = 50;
    private const int PointX = 0x8;
    private const int PointY = 0xc;
    private const int QuestCount = 0x40;
    private const int MaxQuests = 3;
    private const int Name = 0xac;
    private const int SpotCount = 0x52f8;
    private const int Spots = 0x5300;
    private const int HitCount = 0x57b8;
    private const int Hits = 0x57c0;
    private const int ListEntrySize = 0x18;
    private const int ListId = 0x10;
    private const int MaxListEntries = 50;

    /// <summary>The places of region <paramref name="kind"/>, from its <see cref="RegionSize"/> bytes: each point's id,
    /// position, quest count and name, pickable when its id has an entry in both collision lists, the two the
    /// game's place-the-pin reads (<c>0xcc8350</c>). A count out of range reads as none.</summary>
    public static IReadOnlyList<TravelMapPlace> Places(int kind, ReadOnlySpan<byte> region)
    {
        if (region.Length < RegionSize)
        {
            return [];
        }
        var hits = Ids(region, HitCount, Hits);
        var spots = Ids(region, SpotCount, Spots);
        var count = BinaryPrimitives.ReadInt32LittleEndian(region[PointCount..]);
        if (count is <= 0 or > MaxPoints)
        {
            return [];
        }
        var places = new List<TravelMapPlace>(count);
        for (var i = 0; i < count; i++)
        {
            var point = region.Slice(Points + (i * PointSize), PointSize);
            var id = point[0];
            var quests = BinaryPrimitives.ReadInt32LittleEndian(point[QuestCount..]);
            places.Add(new TravelMapPlace(
                kind, id,
                BinaryPrimitives.ReadSingleLittleEndian(point[PointX..]),
                BinaryPrimitives.ReadSingleLittleEndian(point[PointY..]),
                MessageReference.Read(point.Slice(Name, MessageReference.Length)),
                quests is >= 0 and <= MaxQuests ? quests : 0,
                hits.Contains(id) && spots.Contains(id)));
        }
        return places;
    }

    private static HashSet<byte> Ids(ReadOnlySpan<byte> region, int countAt, int entriesAt)
    {
        var count = BinaryPrimitives.ReadInt32LittleEndian(region[countAt..]);
        var ids = new HashSet<byte>();
        if (count is <= 0 or > MaxListEntries)
        {
            return ids;
        }
        for (var i = 0; i < count; i++)
        {
            ids.Add(region[entriesAt + (i * ListEntrySize) + ListId]);
        }
        return ids;
    }
}
