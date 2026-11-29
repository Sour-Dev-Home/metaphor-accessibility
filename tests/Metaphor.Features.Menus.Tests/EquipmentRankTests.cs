using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>#935: R3 on an Equipment character row says the member's archetype rank, while tested. The row is matched
/// to its unit by name, since the list names rows from fetched messages, not units. Made-up names, units and ranks.
/// </summary>
[Trait("Category", "Unit")]
public sealed class EquipmentRankTests
{
    private const string CharactersClass = "EquipCharaSelChoice@ope@ui@app";
    private const int MemberFlags = 9;
    private const int Strohl = 2;

    private readonly MessageEvents messages = new();
    private readonly FakeUnits units = new();
    private readonly Dictionary<int, string> names = new() { [1] = "Will", [2] = "Strohl", [3] = "Hulkenberg" };
    private bool on = true;
    private readonly EquipmentFocus equipment;

    public EquipmentRankTests()
    {
        var serials = new MessageSerials([new SerialRange(MessageSerials.CharacterNames, 0, 3)]);
        messages.ObserveFiles(serials);
        messages.Compiled(new MessageFileCompiled("EN/message/CharaName.msg", 30, string.Join("\n\n",
            Entry("CharaName_000", "Will"), Entry("CharaName_001", "Hulkenberg"), Entry("CharaName_002", "Strohl"))));
        equipment = new EquipmentFocus(serials, new RecordingAnnouncer(), new TextCleaner(TextCleanerRules.None))
        {
            ProtagonistName = () => "Aster",
            Ranks = new MemberRanks(units, unit => names.GetValueOrDefault(unit)),
            RanksOn = () => on,
        };
        messages.ObserveSerials(equipment);
    }

    private static string Entry(string label, string text) => $"//--------\n@{label}\n{{\n{text}\n<WAIT>\n}}";

    private string? Details(int index) =>
        equipment.Details(new ScreenEvent(ScreenChange.FocusMoved, EquipmentFocus.Characters, CharactersClass, index, 5));

    [Fact]
    public void AMemberRowsDetailsSayTheirRank()
    {
        units.Ranks[3] = 16;
        messages.Resolved(new SerialResolved(1, MemberFlags));

        // Before #935 the character list had no details.
        Assert.Equal("Rank 16", Details(1));
    }

    [Fact]
    public void TheProtagonistsRowSaysUnitOnesRankThoughHisTypedNameIsNotHisCharacterName()
    {
        units.Ranks[1] = 4;

        // Before the fix row 0 matched his typed name to the units' names; none was it, so it said nothing (2026-11-29).
        Assert.Equal("Rank 4", Details(0));
    }

    [Fact]
    public void ARowSaysNothingWhileTheSettingIsOff()
    {
        units.Ranks[Strohl] = 7;
        messages.Resolved(new SerialResolved(Strohl, MemberFlags));
        on = false;

        Assert.Null(Details(1));
    }

    [Fact]
    public void ANameTwoUnitsShareSaysNoRank()
    {
        names[4] = "Strohl";
        units.Ranks[Strohl] = 7;
        units.Ranks[4] = 2;
        messages.Resolved(new SerialResolved(Strohl, MemberFlags));

        Assert.Null(Details(1));
    }

    [Fact]
    public void AnUnreadableUnitSaysNoRank()
    {
        messages.Resolved(new SerialResolved(Strohl, MemberFlags));

        Assert.Null(Details(1));
    }

    private sealed class FakeUnits : IUnitArchetypes
    {
        public Dictionary<int, byte> Ranks { get; } = [];

        public int LastUnit => 19;

        public byte[]? Read(int unit)
        {
            if (!Ranks.TryGetValue(unit, out var rank))
            {
                return null;
            }
            // Slot 0 current at +0x94; slot 0 at +0x98: used, class 5, the rank at +0x8.
            var bytes = new byte[ArchetypeRank.Length];
            bytes[4] = 1;
            bytes[8] = 5;
            bytes[12] = rank;
            return bytes;
        }
    }
}
