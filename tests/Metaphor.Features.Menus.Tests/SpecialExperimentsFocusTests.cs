using System.Buffers.Binary;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Akademeia's Special Experiments screens (#2124). Hook events in, announcements out; made-up names and
/// recipes only.</summary>
[Trait("Category", "Unit")]
public sealed class SpecialExperimentsFocusTests
{
    private const string TopClass = "AcademiaShopTopChoice@ope@ui@app";
    private const string MaskClass = "AcademiaShopChoicePersona@ope@ui@app";
    private const string VesselClass = "AcademiaShopChoiceSummon@ope@ui@app";
    private const string MaskConfirmClass = "AcademiaShopConfirmChoicePersona@ope@ui@app";
    private const string VesselConfirmClass = "AcademiaShopConfirmChoiceSummon@ope@ui@app";

    private static readonly Dictionary<int, string> Items = new()
    {
        [0x3001] = "Paper Mask",
        [0x4001] = "Twine",
        [0x4002] = "Paste",
    };

    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private ExperimentTable? table = Table();

    public SpecialExperimentsFocusTests()
    {
        var screens = new MenuScreens(KnownScreens.All, _ => true);
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        screens.Observe(new SpecialExperimentsFocus(announcer)
        {
            ItemName = id => Items.GetValueOrDefault(id),
            Table = () => table,
        });
        screens.Observe(new UnknownScreenFocus(announcer));
    }

    private static ExperimentTable Table()
    {
        int[] record = [1, 0, 0x3001, 0x4001, 2, 0x4002, 1, 0xffff, 0, 0xffff];
        var bytes = new byte[16 + 20];
        "EXPLST"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), 1);
        for (var at = 0; at < record.Length; at++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(16 + at * 2), (ushort)record[at]);
        }
        return ExperimentTable.Parse(bytes)!;
    }

    private void Cursor(string screenClass, int index, int count, int? rowId = null, int? flag = null) =>
        cursors.Handled(new CursorInput(0xa0 + screenClass.Length, ClassRva: 0x100, Command: 0x1, Result: 1, Top: index,
            Row: 0, Flags: 0x47, screenClass, Count: count, RowId: rowId, RowItemId: flag));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void TheTopMenuSaysMasksAndVessels()
    {
        Cursor(TopClass, 0, 2, rowId: 0);
        Cursor(TopClass, 1, 2, rowId: 1);

        Assert.Equal(["Special Experiments, Masks, 1 of 2", "Vessels, 2 of 2"], Said());
    }

    [Fact]
    public void AnUnknownTopEntrySaysThePositionAlone()
    {
        Cursor(TopClass, 0, 2, rowId: 7);

        Assert.Equal(["Special Experiments, 1 of 2"], Said());
    }

    [Theory]
    [InlineData(MaskClass, "Masks to make")]
    [InlineData(VesselClass, "Vessels to make")]
    public void AListRowSaysTheItemWhatItUsesAndItsPosition(string screenClass, string heading)
    {
        // The flag is one byte; the bytes after it in the record are not set.
        Cursor(screenClass, 0, 2, rowId: 0, flag: 0x5a5a01);

        Assert.Equal([$"{heading}, Paper Mask, uses 2 Twine, 1 Paste, 1 of 2"], Said());
    }

    [Fact]
    public void ARowThatCannotBeMadeSaysSo()
    {
        Cursor(MaskClass, 0, 2, rowId: 0, flag: 0x5a5a00);

        Assert.Equal(["Masks to make, Paper Mask, can't be made now, uses 2 Twine, 1 Paste, 1 of 2"], Said());
    }

    [Fact]
    public void ARecipeThatIsNotInTheTableSaysThePositionAlone()
    {
        Cursor(MaskClass, 0, 2, rowId: 9, flag: 1);
        table = null;
        Cursor(MaskClass, 1, 2, rowId: 0, flag: 1);

        Assert.Equal(["Masks to make, 1 of 2", "2 of 2"], Said());
    }

    [Fact]
    public void AnEmptyListSaysSo()
    {
        Cursor(VesselClass, 0, 0);

        Assert.Equal(["Vessels to make, nothing to make"], Said());
    }

    [Theory]
    [InlineData(MaskConfirmClass, "Make this mask?")]
    [InlineData(VesselConfirmClass, "Make this vessel?")]
    public void AConfirmAsksAndSaysEachPosition(string screenClass, string question)
    {
        Cursor(screenClass, 0, 2);
        Cursor(screenClass, 1, 2);

        Assert.Equal([$"{question}, 1 of 2", "2 of 2"], Said());
    }
}
