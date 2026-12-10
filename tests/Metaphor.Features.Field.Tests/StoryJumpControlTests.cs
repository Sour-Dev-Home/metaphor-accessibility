using Metaphor.Core;
using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field.Tests;

/// <summary>The dev-mode story jump's keys (#1919): F5 and RB with Right ask for the next row's flags, F6 and RB with
/// Left the row before's, each with the test-save warning; without dev mode nothing is asked. Made-up flags only.
/// </summary>
[Trait("Category", "Unit")]
public sealed class StoryJumpControlTests
{
    private const string Json = """
        {"rows":[
          {"row":1,"starts":"0x100","endedBy":"0x101","later":null,"setters":[]},
          {"row":2,"starts":"0x101","endedBy":"0x102","later":null,"setters":[]},
          {"row":3,"starts":"0x102","endedBy":null,"later":null,"setters":[]}
        ]}
        """;

    private readonly RecordingAnnouncer announcer = new();
    private readonly HashSet<int> set = [0x100, 0x101];
    private readonly JumpField field = new();
    private bool on = true;

    private StoryJumpControl Control(StoryFlagWrites writes) =>
        new(PredictedSetters.Parse(Json).Rows, f => set.Contains(f), writes, announcer, () => on,
            new FreeRoamGate(field), null);

    private static StoryFlagWrites DevModeWrites() => new(DevMode.Read(_ => true));

    private string[] Said() => [.. announcer.Said.Select(said => said.Text)];

    [Fact]
    public void F5AsksForTheNextRowsFlagsWithTheWarningAndHidesTheKey()
    {
        var writes = DevModeWrites();
        var control = Control(writes);

        var handed = control.Keys([StoryJumpControl.NextKey]);

        Assert.Empty(handed);
        var change = writes.Take()!;
        Assert.Equal([0x100, 0x101, 0x102], change.On);
        Assert.Empty(change.Off);
        Assert.Equal([StoryJumpControl.Warning + " Jumping to objective row 3 in free roam."], Said());
        change.Done(true);
        Assert.Equal("Story at objective row 3.", Said()[^1]);
    }

    [Fact]
    public void F6AsksForTheRowBefore()
    {
        var writes = DevModeWrites();

        Control(writes).Keys([StoryJumpControl.PreviousKey]);

        var change = writes.Take()!;
        Assert.Equal([0x100], change.On);
        Assert.Equal([0x101, 0x102], change.Off);
    }

    [Fact]
    public void TheChordAsksAsTheKeyDoesOnceAPressAndHidesItsLastButton()
    {
        var writes = DevModeWrites();
        var control = Control(writes);
        const int chord = StoryJumpControl.HoldButtons | StoryJumpControl.NextButton;

        var handed = control.Pad(0, chord, made: true);
        writes.Take();
        control.Pad(0, chord, made: true);

        Assert.Equal(StoryJumpControl.HoldButtons, handed);
        Assert.Null(writes.Take());
    }

    [Fact]
    public void WithoutDevModeNothingIsAskedAndItSaysSo()
    {
        var writes = new StoryFlagWrites(DevMode.Off);

        Control(writes).Jump(forward: true);

        Assert.Null(writes.Take());
        Assert.Equal([StoryJumpControl.Warning + " It needs dev mode; nothing changed."], Said());
    }

    [Fact]
    public void PastTheLastRowNothingIsAsked()
    {
        set.Add(0x102);
        var writes = DevModeWrites();

        Control(writes).Jump(forward: true);

        Assert.Null(writes.Take());
        Assert.Equal([StoryJumpControl.Warning + " No objective row after this one."], Said());
    }

    [Fact]
    public void AFailedWriteIsSaid()
    {
        var writes = DevModeWrites();
        Control(writes).Jump(forward: true);

        writes.Take()!.Done(false);

        Assert.Equal("Story jump to row 3 failed: the flags weren't written.", Said()[^1]);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void OutOfFreeRoamOrWithGuidanceOffTheKeyReachesTheGame(bool roaming, bool guidance)
    {
        field.Roaming = roaming;
        on = guidance;
        var writes = DevModeWrites();

        var handed = Control(writes).Keys([StoryJumpControl.NextKey]);

        Assert.Equal([StoryJumpControl.NextKey], handed);
        Assert.Null(writes.Take());
        Assert.Empty(Said());
    }

    private sealed class JumpField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => null;

        public int? MapId() => null;

        public FieldPose? ReadPose() => null;
    }
}
