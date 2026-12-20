namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>Rows a script call ends (#2351), over the committed data (game build 548ddc95): a call whose caller is
/// proven is walked as that caller.</summary>
[Trait("Category", "Unit")]
public sealed class ScriptCallRowsTests
{
    private static readonly Lazy<RealWalks> Committed = new(() => RealWalks.Load(RealMapsTests.DataFolder(), game: null));

    [Theory]
    [InlineData(51, "f_0156_009")]
    [InlineData(85, "f_0006_004")]
    public void ACallInAnEntryScriptsFadeInFunctionIsWalkedAsTheFieldsEntry(int number, string field)
    {
        // Row 51: fini_0156_009's post_fadein_init; row 85: fini_0006_004's pre_fadein_init (row-setters.json). An entry
        // script's init functions run on arrival (StoryData.Events reads them as entry records).
        var setter = Assert.Single(Committed.Value.Rows.Single(row => row.Row == number).Setters);

        Assert.Equal("call", setter.Trigger);
        Assert.Equal(field, setter.Field);
        Assert.Equal(TriggerKind.Entry, setter.Walk);
    }

    [Fact]
    public void RowEightyNinesD11ClearIsADungeonClearItsStagesMustBeWalkedFor()
    {
        // D11_clear_yoru has no common_ prefix but is the dungeon's clear script, as common_D8_clear_yoru is row 63's.
        var row = Committed.Value.Rows.Single(row => row.Row == 89);

        Assert.True(TimeWalks.Applies(row));
        Assert.Equal(TimeWalks.NotCleared, Time().Plan(row).Problem);
        // Dungeon.CapitalDungeon walks D11's stages (#2375): with none of them walked the row waits on its last stage.
        RowWalk[] walked = [new(89, 0x1202, "call", null, false, false, 0, 0, 0, "no field event ends it (call)")];
        Assert.Equal(TimeWalks.NotCleared, Assert.Single(Sweep.Simulate(walked, Committed.Value, Time(), [])).Reason);
    }

    [Fact]
    public void ACallOutsideAnEntryScriptStillHasNoWalk()
    {
        var setter = new RowSetter(
            "COMMON/field/source/script/npc/npc_0006_006_FOREST_001_01.cnut:pre_fadein_init", "call", "f_0006_006",
            null, null, [], [], []);
        var shared = new RowSetter("COMMON/field/source/script/init/fini_0006_004.cnut:talk01", "call", "f_0006_004",
            null, null, [], [], []);

        Assert.Null(setter.Walk);
        Assert.Null(shared.Walk);
    }

    private static TimeWalks Time()
    {
        var data = RealMapsTests.DataFolder();
        var walks = Committed.Value;
        return new(
            GameSchedule.Load(Path.Combine(data, "calendar", "schedule.json")), TravelPath.Load(Path.Combine(data, "travel")),
            [], walks.Rows, _ => true, walks.World.FieldOf);
    }
}
