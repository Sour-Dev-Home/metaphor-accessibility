using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field.Tests;

/// <summary>Things to examine in the reach callout (#1406), behind their testing setting: one the game stores as a person
/// is said when the game's prompt comes onto it, and an examine point by a reach distance. Made-up positions only.
/// </summary>
[Trait("Category", "Unit")]
public sealed class ExamineReachCalloutsTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly NavField field = new();
    private readonly ReachCallouts reach;
    private bool examine = true;
    private long now = 1000;

    public ExamineReachCalloutsTests() =>
        reach = new ReachCallouts(field, announcer, () => now, people: () => false, examine: () => examine);

    // The shop's igniter: stored as a person, prompted to check (#949), named by its examine point (#687).
    private static FieldUnit Igniter(bool prompt = true) =>
        new(FieldKind.Person, 0, 0, 100, "Shop Igniter", Id: "npc-0-9", TalkPrompt: prompt, CheckPrompt: true);

    private static FieldUnit Point(double z, string? name = "Join the queue") =>
        new(FieldKind.Examinable, 0, 0, (float)z, name);

    // The player at (0, z) facing +Z.
    private void Tick(double z, params FieldUnit[] units)
    {
        field.Pose = new FieldPose(0, 0, (float)z, 0, CameraHeading: 0);
        field.Units = units;
        now += ReachCallouts.CheckIntervalMilliseconds;
        reach.Check();
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void AThingToCheckIsSaidByNameWhenThePromptComesOntoIt()
    {
        Tick(0, Igniter(prompt: false));
        Assert.Empty(Said());

        for (var i = 0; i < 20; i++)
        {
            Tick(0, Igniter());
        }

        Assert.Equal(["Shop Igniter, in reach"], Said());
    }

    [Fact]
    public void ItWaitsItsTurn() =>
        AssertSaidAs(new Announcement("Shop Igniter, in reach", Interrupt: true) { Kind = SpeechKind.Callout }, Igniter());

    [Fact]
    public void ItIsNotSaidAgainStraightAfterUsingIt()
    {
        Tick(0, Igniter());
        field.Roaming = false;
        for (var i = 0; i < 30; i++)
        {
            Tick(0, Igniter(prompt: false));
        }
        field.Roaming = true;
        Tick(0, Igniter());

        Assert.Equal(["Shop Igniter, in reach"], Said());
    }

    [Fact]
    public void ItIsSaidAgainAfterThePromptHasBeenOffItForASecond()
    {
        Tick(0, Igniter());
        for (var i = 0; i < 11; i++)
        {
            Tick(0, Igniter(prompt: false));
        }
        Tick(0, Igniter());

        Assert.Equal(["Shop Igniter, in reach", "Shop Igniter, in reach"], Said());
    }

    [Fact]
    public void EachMoveOfThePromptBetweenAPersonAndAThingToCheckIsSaid()
    {
        var withPeople = new ReachCallouts(field, announcer, () => now, people: () => true, examine: () => true);
        var testa = new FieldUnit(FieldKind.Person, 50, 0, 100, "Testa", Id: "npc-0-3", TalkPrompt: true);
        foreach (var units in new[] { new[] { testa, Igniter(prompt: false) }, [testa with { TalkPrompt = false }, Igniter()], [testa, Igniter(prompt: false)] })
        {
            field.Units = units;
            now += ReachCallouts.CheckIntervalMilliseconds;
            withPeople.Check();
        }

        Assert.Equal(["Testa, in reach", "Shop Igniter, in reach", "Testa, in reach"], Said());
    }

    [Fact]
    public void AnExaminePointIsSaidOnceWithinReachAhead()
    {
        Tick(-600, Point(0));
        Assert.Empty(Said());

        for (var i = 0; i < 20; i++)
        {
            Tick(-100, Point(0));
        }

        Assert.Equal(["Join the queue, in reach"], Said());
    }

    [Fact]
    public void AnExaminePointBehindIsNotSaid()
    {
        Tick(100, Point(0));

        Assert.Empty(Said());
    }

    [Fact]
    public void AnUnnamedThingToExamineIsNotSaid()
    {
        Tick(-100, Point(0, name: null));

        Assert.Empty(Said());
    }

    [Fact]
    public void OffNothingToExamineIsSaid()
    {
        examine = false;
        Tick(-100, Point(0), Igniter());

        Assert.Empty(Said());
    }

    private void AssertSaidAs(Announcement expected, FieldUnit unit)
    {
        Tick(0, unit);
        Assert.Equal(expected, announcer.Said.Single());
    }
}
