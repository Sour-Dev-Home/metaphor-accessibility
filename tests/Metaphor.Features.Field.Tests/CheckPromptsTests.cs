using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field.Tests;

/// <summary>A person the game prompts to check rather than talk to (#949), such as a shop's igniter: listed as something
/// to examine under Examine, never "Person, in reach", and only while <c>field.checkPrompts</c> is on. Made-up
/// positions.</summary>
[Trait("Category", "Unit")]
public sealed class CheckPromptsTests
{
    private const double Step = Nearby.UnitsPerStep;

    // Facing +Z, one step ahead.
    private static readonly FieldUnit Check = new(FieldKind.Person, 0, 0, (float)Step, CheckPrompt: true);
    private static readonly FieldUnit Talk = new(FieldKind.Person, 0, 0, (float)Step);

    private static FieldView View(params FieldUnit[] units) => new(0, 0, 0, 0, units);

    [Fact]
    public void ACheckPersonIsListedAsSomethingToExamine() =>
        Assert.Equal(["Something to examine, 1 step ahead"], Nearby.List(View(Check)).Select(thing => thing.Text()));

    [Fact]
    public void ACheckPersonIsListedUnderExamineNotPeople()
    {
        Assert.Empty(Nearby.List(View(Check), NearbyCategory.People));
        Assert.Single(Nearby.List(View(Check), NearbyCategory.Examine));
        Assert.Single(Nearby.List(View(Talk), NearbyCategory.People));
    }

    [Fact]
    public void ANamesTableKindStillWins() =>
        Assert.Equal(NearbyKind.Person, (Check with { Called = NearbyKind.Person }).Says);

    [Fact]
    public void ACheckPersonIsNotCalledOutAsAPerson()
    {
        var field = new NavField();
        var announcer = new RecordingAnnouncer();
        long now = 1000;
        var reach = new ReachCallouts(field, announcer, () => now, () => true);
        field.Pose = new FieldPose(0, 0, 0, 0, CameraHeading: 0);
        field.Units = [Check with { TalkPrompt = true }];
        for (var i = 0; i < 5; i++)
        {
            now += ReachCallouts.CheckIntervalMilliseconds;
            reach.Check();
        }

        Assert.DoesNotContain(announcer.Said, said => said.Text.Contains("Person", StringComparison.Ordinal));
    }

    [Fact]
    public void OffACheckPersonIsAPersonAgain()
    {
        var view = new CheckPromptsGate(new ViewField(View(Check)), () => false).Read();

        Assert.Equal(["Person, 1 step ahead"], Nearby.List(view!).Select(thing => thing.Text()));
    }

    [Fact]
    public void OnACheckPersonStaysACheck() =>
        Assert.True(new CheckPromptsGate(new ViewField(View(Check)), () => true).Read()!.Units.Single().CheckPrompt);

    private sealed class ViewField(FieldView? view) : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => view;

        public int? MapId() => view?.MapId;

        public FieldPose? ReadPose() => null;
    }
}
