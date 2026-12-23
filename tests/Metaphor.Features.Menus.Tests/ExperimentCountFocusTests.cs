using System.Buffers.Binary;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>Special Experiments' how many to make (#2124): the screen as it opens and each step's count. Made-up names
/// and recipes only.</summary>
[Trait("Category", "Unit")]
public sealed class ExperimentCountFocusTests
{
    private const string CountClass = "AcademiaPurchaseNumSelectChoicePersona@ope@ui@app";

    private static readonly Dictionary<int, string> Items = new()
    {
        [0x3001] = "Paper Mask",
        [0x4001] = "Twine",
    };

    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private readonly ExperimentCountFocus focus;

    public ExperimentCountFocusTests()
    {
        var screens = new MenuScreens(KnownScreens.All, _ => true);
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        focus = new ExperimentCountFocus(announcer)
        {
            ItemName = id => Items.GetValueOrDefault(id),
            Table = Table,
        };
        screens.Observe(focus);
    }

    private static ExperimentTable Table()
    {
        int[] record = [1, 0, 0x3001, 0x4001, 2, 0xffff, 0, 0xffff, 0, 0xffff];
        var bytes = new byte[16 + 20];
        "EXPLST"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), 1);
        for (var at = 0; at < record.Length; at++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(16 + at * 2), (ushort)record[at]);
        }
        return ExperimentTable.Parse(bytes)!;
    }

    private void Cursor(int? recipe, int? shown) =>
        cursors.Handled(new CursorInput(0xb0, ClassRva: 0x100, Command: 0x1, Result: 1, Top: 0, Row: 0, Flags: 0x47,
            CountClass, Count: 1, RowItemId: recipe, Shown: shown));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void OpeningSaysTheItemTheCountAndWhatItUsesThenEachStepTheMost()
    {
        Cursor(0, 1);
        focus.Stepped(0, 2, 5);
        focus.Stepped(0, 2, 5);
        focus.Stepped(0, 1, 5);

        Assert.Equal(
            ["How many to make, Paper Mask, 1, uses 2 Twine", "2, up to 5, uses 4 Twine", "1, up to 5, uses 2 Twine"],
            Said());
    }

    [Fact]
    public void ARecipeThatIsNotInTheTableSaysTheCountAlone()
    {
        focus.Stepped(9, 2, 5);

        Assert.Equal(["How many to make, 2, up to 5"], Said());
    }

    [Fact]
    public void ACountTheStepCannotHaveSaysNothingMore()
    {
        Cursor(0, 1);
        focus.Stepped(0, 0, 5);
        focus.Stepped(0, 6, 5);
        focus.Stepped(0, -1, -1);

        Assert.Single(Said());
    }
}
