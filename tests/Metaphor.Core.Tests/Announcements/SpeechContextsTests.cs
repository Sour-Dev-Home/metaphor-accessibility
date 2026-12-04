using Metaphor.Core.Announcements;

namespace Metaphor.Core.Tests.Announcements;

/// <summary>The context the speech timing log tags each line with (#1462).</summary>
[Trait("Category", "Unit")]
public sealed class SpeechContextsTests
{
    [Theory]
    [InlineData(true, false, SpeechKind.Dialogue, SpeechContexts.Battle)]
    [InlineData(true, true, SpeechKind.Navigation, SpeechContexts.Battle)]
    [InlineData(false, true, SpeechKind.Dialogue, SpeechContexts.Dialogue)]
    [InlineData(false, true, SpeechKind.Callout, SpeechContexts.Field)]
    [InlineData(false, true, null, SpeechContexts.Field)]
    [InlineData(false, false, SpeechKind.Navigation, SpeechContexts.Menu)]
    [InlineData(false, false, SpeechKind.Key, SpeechContexts.Menu)]
    [InlineData(false, false, SpeechKind.Help, SpeechContexts.Menu)]
    [InlineData(false, false, SpeechKind.Notice, SpeechContexts.Other)]
    [InlineData(false, false, null, SpeechContexts.Other)]
    public void ALinesContextComesFromTheBattleTheKindAndFreeRoam(
        bool inBattle, bool inFreeRoam, SpeechKind? kind, string expected) =>
        Assert.Equal(expected, SpeechContexts.Of(kind, () => inBattle, () => inFreeRoam));

    [Fact]
    public void AnF2LineInFreeRoamIsMenu() =>
        Assert.Equal(
            SpeechContexts.Menu, SpeechContexts.Of(SpeechKind.Key, () => false, () => true, fromSettingsMenu: true));

    [Fact]
    public void AFieldKeyLineInFreeRoamStaysField() =>
        Assert.Equal(SpeechContexts.Field, SpeechContexts.Of(SpeechKind.Key, () => false, () => true));

    [Fact]
    public void InABattleFreeRoamIsNotRead() =>
        Assert.Equal(
            SpeechContexts.Battle,
            SpeechContexts.Of(SpeechKind.Callout, () => true, () => throw new InvalidOperationException("not read")));
}
