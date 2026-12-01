using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field.Tests;

/// <summary>People in the reach callout (#1168), behind their testing setting: a person is said by name, or as
/// "Person", once as they come into reach, again only after leaving; anyone walking along with the player is left out.
/// Made-up positions only.</summary>
[Trait("Category", "Unit")]
public sealed class PeopleReachCalloutsTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly NavField field = new();
    private readonly ReachCallouts reach;
    private bool people = true;
    private long now = 1000;

    public PeopleReachCalloutsTests() => reach = new ReachCallouts(field, announcer, () => now, () => people);

    private static FieldUnit Person(double x, double z, string? name = "Testa") =>
        new(FieldKind.Person, (float)x, 0, (float)z, name);

    // The player at (x, z) facing +Z at heading 0, or -Z at π.
    private void Tick(double z, double heading, params FieldUnit[] units)
    {
        field.Pose = new FieldPose(0, 0, (float)z, (float)heading, CameraHeading: (float)heading);
        field.Units = units;
        now += ReachCallouts.CheckIntervalMilliseconds;
        reach.Check();
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void ANamedPersonComingIntoReachIsSaidOnceByNameWhileTheyStay()
    {
        Tick(0, 0, Person(0, 900));
        Assert.Empty(Said());

        for (var i = 0; i < 20; i++)
        {
            Tick(0, 0, Person(0, 100));
        }

        Assert.Equal(["Testa, in reach"], Said());
    }

    [Fact]
    public void ANamelessPersonIsSaidAsPerson()
    {
        Tick(0, 0, Person(0, 100, name: null));

        Assert.Equal(["Person, in reach"], Said());
    }

    [Fact]
    public void APersonWhoLeavesAndComesBackIsSaidAgain()
    {
        Tick(0, 0, Person(0, 100));
        for (var i = 0; i < ReachCallouts.LeaveMilliseconds / ReachCallouts.CheckIntervalMilliseconds; i++)
        {
            Tick(0, 0, Person(0, 900));
        }
        Tick(0, 0, Person(0, 100));

        Assert.Equal(["Testa, in reach", "Testa, in reach"], Said());
    }

    [Fact]
    public void APersonPastTheirReachIsNotSaid()
    {
        Tick(0, 0, Person(0, Nearby.PersonReach * Nearby.CalloutRangeScale + 20));

        Assert.Empty(Said());
    }

    [Fact]
    public void PeopleAreLeftOutWithTheSettingOff()
    {
        people = false;
        Tick(0, 0, Person(0, 100));

        Assert.Empty(Said());
    }

    [Fact]
    public void AThingTheNamesTableCallsSomethingElseIsNotSaidAsAPerson()
    {
        Tick(0, 0, new FieldUnit(FieldKind.Person, 0, 0, 100, Called: NearbyKind.Examine));

        Assert.Empty(Said());
    }

    [Fact]
    public void WalkingUpToSomeoneStandingStillSaysThem()
    {
        for (var z = 0; z <= 800; z += 50)
        {
            Tick(z, 0, Person(0, 900));
        }

        Assert.Equal(["Testa, in reach"], Said());
    }

    [Fact]
    public void SomeoneWalkingBehindThePlayerIsNotSaidWhenThePlayerTurnsToFaceThem()
    {
        // A party member trailing 120 behind as the player walks 10 steps north, then the player turns round.
        for (var z = 0; z <= 1000; z += 50)
        {
            Tick(z, 0, Person(0, z - 120, "Strohl"));
        }
        for (var i = 0; i < 10; i++)
        {
            Tick(1000, Math.PI, Person(0, 880, "Strohl"));
        }

        Assert.Empty(Said());
    }

    [Fact]
    public void SomeoneStandingAStepBehindAnotherInAQueueIsNotTakenForAFollower()
    {
        // Mira stands a step past Testa; each step the player walks puts Mira where Testa was, shifted by the walk.
        for (var z = 0; z <= 1250; z += 50)
        {
            Tick(z, 0, Person(30, 1300), Person(0, 1400, "Mira"));
        }

        Assert.Equal(["Testa, in reach", "Mira, in reach"], Said());
    }

    [Fact]
    public void AFollowerIsStillLeftOutAfterThePlayerStandsStillAWhile()
    {
        for (var z = 0; z <= 1000; z += 50)
        {
            Tick(z, 0, Person(0, z - 120, "Strohl"));
        }
        for (var i = 0; i < 300; i++)
        {
            Tick(1000, 0, Person(0, 880, "Strohl"));
        }
        Tick(1000, Math.PI, Person(0, 880, "Strohl"));

        Assert.Empty(Said());
    }

    [Fact]
    public void TwoNamedPeopleStandingTogetherAreEachSaid()
    {
        Tick(0, 0, Person(0, 100), Person(40, 100, "Mira"));

        Assert.Equal(["Testa, in reach. Mira, in reach"], Said());
    }

    [Fact]
    public void AFollowerDoesNotHideSomeoneStandingInReach()
    {
        for (var z = 0; z <= 1000; z += 50)
        {
            Tick(z, 0, Person(0, z - 120, "Strohl"), Person(300, 1100, "Testa"));
        }
        Tick(1000, 0, Person(0, 880, "Strohl"), Person(0, 1100, "Testa"));

        Assert.Equal(["Testa, in reach"], Said());
    }
}
