namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The sweep's command line (#1871): a sweep without the story events reads fewer rows as reached, so it is
/// refused with a message naming the fix rather than run.</summary>
[Trait("Category", "Unit")]
public sealed class SweepCommandTests
{
    [Fact]
    public void TheFieldSettingsNamedAreTheOnesOn()
    {
        Assert.Equal("""{"field":{"routeCrossings":true,"shutDoors":true}}""", Sweep.SettingsWith("routeCrossings, shutDoors,routeCrossings"));
        Assert.Equal("""{"field":{}}""", Sweep.SettingsWith(""));
    }

    [Fact]
    public void ASweepWithoutStoryEventsIsRefusedAndSaysHowToMakeThem()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = SweepCommand.Run(["sweep", "--rows-only"], output, error, _ => null);

        Assert.Equal(2, code);
        Assert.Contains("--events", error.ToString(), StringComparison.Ordinal);
        Assert.Contains("Metaphor.StoryFlags", error.ToString(), StringComparison.Ordinal);
        Assert.Equal("", output.ToString());
    }
}
