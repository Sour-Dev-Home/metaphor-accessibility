using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Equipment menu's archetype list (#1917's census): each row's class ID names its archetype, the
/// character's unit slot for it its rank, and the worn one is "current". Hook events in, announcements out; made-up
/// names and slots only.</summary>
[Trait("Category", "Unit")]
public sealed class EquipArchetypeFocusTests
{
    private const int FirstClass = 1082;

    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private readonly MenuScreens screens = new(KnownScreens.All);
    private bool on = true;

    public EquipArchetypeFocusTests()
    {
        var serials = new MessageSerials([new SerialRange(MessageSerials.ClassNames, FirstClass, 3)]);
        serials.Observe(new MessageFileCompiled("EN/" + MessageSerials.ClassNames, 1, """
            //--------
            @ClassName_01_01
            {
            Seeker
            }

            @ClassName_02_01
            {
            Warrior
            }

            @ClassName_03_01
            {
            Mage
            }
            """));
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        screens.Observe(new EquipArchetypeFocus(serials, announcer, new TextCleaner(TextCleanerRules.None), () => on)
        {
            Units = new FakeUnits(),
        });
        screens.Observe(new UnknownScreenFocus(announcer));
    }

    private void Cursor(int index, int? classId, int? character = 1) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Command: 0x1, Result: 1, Top: index, Row: 0, Flags: 0x47,
            EquipArchetypeRows.ScreenClass, Count: 3, RowId: classId, Shown: character));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    // The census listed the list as unhandled: only "n of total" was said.
    [Fact]
    public void EachRowSaysItsArchetypeTheCharactersRankAndWhichIsWorn()
    {
        Cursor(0, 1);
        Cursor(1, 2);
        Cursor(2, 3);

        Assert.Equal(["Change archetype, Seeker, rank 20, 1 of 3", "Warrior, rank 4, current, 2 of 3", "Mage, 3 of 3"],
            Said());
    }

    [Fact]
    public void AnUnknownCharacterOrClassSaysWhatIsKnown()
    {
        Cursor(0, 2, character: null);
        Cursor(1, 7, character: 1);

        Assert.Equal(["Change archetype, Warrior, 1 of 3", "2 of 3"], Said());
    }

    [Fact]
    public void OffTheListSaysItsNameAndPositionsOnly()
    {
        on = false;
        Cursor(0, 1);
        Cursor(1, 2);

        Assert.Equal(["Change archetype, 1 of 3", "2 of 3"], Said());
    }

    // Unit 1: slot 0 class 1 at rank 20, slot 1 class 2 at rank 4 and worn; no slot for class 3.
    private sealed class FakeUnits : IUnitArchetypes
    {
        public int LastUnit => 19;

        public byte[]? Read(int unit)
        {
            if (unit != 1)
            {
                return null;
            }
            var bytes = new byte[ArchetypeRank.Length];
            bytes[0] = 1;
            Slot(bytes, 0, classId: 1, rank: 20);
            Slot(bytes, 1, classId: 2, rank: 4);
            return bytes;
        }

        private static void Slot(byte[] bytes, int index, int classId, byte rank)
        {
            var at = LearnClassCall.SlotsOffset - ArchetypeRank.Offset + index * LearnClassCall.SlotSize;
            bytes[at] = 1;
            BitConverter.GetBytes(classId).CopyTo(bytes, at + LearnClassCall.SlotClassOffset);
            bytes[at + ArchetypeRank.RankOffset] = rank;
        }
    }
}
