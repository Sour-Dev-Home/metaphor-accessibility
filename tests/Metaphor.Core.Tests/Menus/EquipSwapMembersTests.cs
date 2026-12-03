using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The Equipment swap's character IDs (#1105): a row's ID is read only when the list's count holds it, within
/// the array's 19 entries.</summary>
[Trait("Category", "Unit")]
public sealed class EquipSwapMembersTests
{
    [Theory]
    [InlineData(0, 1, 0x4a8)]
    [InlineData(3, 8, 0x4b4)]
    [InlineData(18, 19, 0x4f0)]
    public void ARowInsideTheCountIsReadFourBytesPerRow(int row, int count, int offset) =>
        Assert.Equal(offset, EquipSwapMembers.IdOffset(row, count));

    [Theory]
    [InlineData(1, 1)]
    [InlineData(-1, 1)]
    [InlineData(0, 0)]
    [InlineData(0, EquipSwapMembers.MaxRows + 1)]
    public void ARowPastTheCountOrAnUnlikelyCountReadsNothing(int row, int count) =>
        Assert.Null(EquipSwapMembers.IdOffset(row, count));

    [Fact]
    public void AnUnreadCountReadsNothing() => Assert.Null(EquipSwapMembers.IdOffset(0, null));

    [Fact]
    public void ADebugBuildLogsTheWholeArray() =>
        Assert.Equal(new OwnerStateSpan(0x498, 0x60), CursorScreens.Of(EquipSwapMembers.ScreenClass, null).OwnerStates.Single());
}
