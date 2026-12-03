using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The choices whose fields a Debug build logs (#806, #624, #219, #851), each from its
/// <see cref="CursorScreens"/> rule (#1397): each lead's span, and none for any other class.</summary>
[Trait("Category", "Unit")]
public sealed class OwnerStatesTests
{
    [Theory]
    [InlineData("SystemTutorialChoice@ope@ui@app", 0x1478)]
    [InlineData("ResultDistributionPointChoice@ope@ui@app", 0x3e0)]
    [InlineData("EquipClassDetailChoice@ope@ui@app", 0x1700)]
    [InlineData("StatusMenuClassDetailChoice@ope@ui@app", 0x1700)]
    [InlineData("AcademiaClassDetailChoice@ope@ui@app", 0x1700)]
    [InlineData("BTL_ItemSelect@ope@ui@app", 0x4440)]
    [InlineData("ConfigBrightnessChoice@ope@ui@app", 0x3d8)]
    public void EachLeadsChoiceLogsItsFields(string screenClass, int first) =>
        Assert.Equal(first, CursorScreens.Of(screenClass, null).OwnerStates[0].Offset);

    [Theory]
    [InlineData("RootMenuChoice@ope@ui@app")]
    [InlineData(null)]
    public void AnyOtherClassLogsNone(string? screenClass) =>
        Assert.Empty(CursorScreens.Of(screenClass, null).OwnerStates);

    [Fact]
    public void NoSpanIsLongerThanTheCap() =>
        Assert.All(CursorScreens.Rules.SelectMany(rule => rule.OwnerStates ?? []),
            span => Assert.InRange(span.Length, 1, OwnerStates.MaxLength));
}
