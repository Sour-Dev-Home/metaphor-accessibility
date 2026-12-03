using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field.Tests;

/// <summary>People in the reach callout (#1168), behind their testing setting: a person is said, by name or as "Person",
/// when the game's talk prompt comes onto them (<see cref="FieldUnit.TalkPrompt"/>), so only people the game lets the
/// player talk to are said, and every time the prompt moves to someone else. Made-up positions and ids only.</summary>
[Trait("Category", "Unit")]
public sealed class PeopleReachCalloutsTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly NavField field = new();
    private readonly ReachCallouts reach;
    private bool people = true;
    private long now = 1000;

    public PeopleReachCalloutsTests() => reach = new ReachCallouts(field, announcer, () => now, () => people);

    private static FieldUnit Person(double x, double z, string? name = "Testa", bool talk = true, string? id = null) =>
        new(FieldKind.Person, (float)x, 0, (float)z, name, Id: id, TalkPrompt: talk);

    // The player at (0, z) facing +Z at heading 0, or -Z at π.
    private void Tick(double z, double heading, params FieldUnit[] units)
    {
        field.Pose = new FieldPose(0, 0, (float)z, (float)heading, CameraHeading: (float)heading);
        field.Units = units;
        now += ReachCallouts.CheckIntervalMilliseconds;
        reach.Check();
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void APersonIsSaidOnceByNameWhileTheTalkPromptStaysOnThem()
    {
        Tick(0, 0, Person(0, 100, talk: false));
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
    public void APersonTheGameDoesNotLetThePlayerTalkToIsNotSaidEvenUpClose()
    {
        // By ear 2026-12-01c, marks 1 and 33: people who couldn't be talked to were said.
        for (var i = 0; i < 20; i++)
        {
            Tick(0, 0, Person(0, 60, talk: false), Person(30, 80, name: null, talk: false));
        }

        Assert.Empty(Said());
    }

    [Fact]
    public void APersonWhoseTalkPromptComesBackAfterASecondIsSaidAgain()
    {
        Tick(0, 0, Person(0, 100));
        for (var i = 0; i < ReachCallouts.LeaveMilliseconds / ReachCallouts.CheckIntervalMilliseconds; i++)
        {
            Tick(0, Math.PI, Person(0, 100, talk: false));
        }
        Tick(0, 0, Person(0, 100));

        Assert.Equal(["Testa, in reach", "Testa, in reach"], Said());
    }

    [Fact]
    public void ATalkPromptFlickeringOffForAMomentIsNotSaidAgain()
    {
        Tick(0, 0, Person(0, 100));
        Tick(0, 0.3, Person(0, 100, talk: false));
        Tick(0, 0, Person(0, 100));

        Assert.Equal(["Testa, in reach"], Said());
    }

    [Fact]
    public void RunningBackAndForthBetweenTwoPeopleSaysEachEveryTimeThePromptMoves()
    {
        // By ear 2026-12-01c, mark 2: running between people a few times in under a second each way, the callouts
        // stopped. Two nameless people 95 apart, as in that session's log, then a third further on.
        FieldUnit A(bool talk) => Person(0, 100, name: null, talk: talk, id: "npc-0-30");
        FieldUnit B(bool talk) => Person(95, 100, name: null, talk: talk, id: "npc-0-31");
        FieldUnit C(bool talk) => Person(0, 500, name: null, talk: talk, id: "npc-5-11");
        for (var round = 0; round < 3; round++)
        {
            Tick(0, 0, A(true), B(false), C(false));
            Tick(0, 0, A(false), B(true), C(false));
            Tick(400, 0, A(false), B(false), C(true));
        }

        Assert.Equal(9, Said().Count());
        Assert.All(Said(), said => Assert.Equal("Person, in reach", said));
    }

    [Fact]
    public void TwoNamelessPeopleWithoutIdsAStepApartAreEachSaidAsThePromptMovesBackAndForth()
    {
        for (var round = 0; round < 3; round++)
        {
            Tick(0, 0, Person(0, 100, name: null), Person(95, 100, name: null, talk: false));
            Tick(0, 0, Person(0, 100, name: null, talk: false), Person(95, 100, name: null));
        }

        Assert.Equal(6, Said().Count());
    }

    [Fact]
    public void TwoNamelessPeopleWithoutIdsAreToldApartByWhereTheyStand()
    {
        Tick(0, 0, Person(0, 100, name: null), Person(300, 100, name: null, talk: false));
        Tick(0, 0, Person(0, 100, name: null, talk: false), Person(300, 100, name: null));

        Assert.Equal(["Person, in reach", "Person, in reach"], Said());
    }

    [Fact]
    public void ThePromptIsTheReachSoAPromptedPersonIsSaidWhereverTheyStand()
    {
        // The game's own talk test decides the distance (docs/findings/field-npc-talk-prompt-flag-static.md).
        Tick(0, 0, Person(0, 900));

        Assert.Equal(["Testa, in reach"], Said());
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
        Tick(0, 0, new FieldUnit(FieldKind.Person, 0, 0, 100, Called: NearbyKind.Examine, TalkPrompt: true));

        Assert.Empty(Said());
    }

    [Fact]
    public void APersonIsNotSaidAgainAfterADialogueWithThem()
    {
        Tick(0, 0, Person(0, 100));
        field.Roaming = false;
        for (var i = 0; i < 30; i++)
        {
            Tick(0, 0, Person(0, 100, talk: false));
        }
        field.Roaming = true;
        Tick(0, 0, Person(0, 100));

        Assert.Equal(["Testa, in reach"], Said());
    }

    [Fact]
    public void APersonAndADoorComingIntoReachTogetherAreBothSaid()
    {
        Tick(0, 0, new FieldUnit(FieldKind.Door, 0, 0, 100), Person(40, 100));

        Assert.Equal(["Door, in reach. Testa, in reach"], Said());
    }
}
