using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Field.Tests;

/// <summary>A person the game prompts to listen to (overhearing, #1455): listed with people by the name the game shows,
/// with "listen", never as something to examine, and the word only while <c>field.checkPrompts</c> is on. Made-up
/// positions, labels and words.</summary>
[Trait("Category", "Unit")]
public sealed class ListenPromptsTests
{
    private const double Step = Nearby.UnitsPerStep;
    private const string Key = "11111111111111111111111111111111";

    // Facing +Z, one step ahead.
    private static readonly FieldUnit Listen = new(FieldKind.Person, 0, 0, (float)Step, ListenPrompt: true);

    private static FieldView View(params FieldUnit[] units) => new(0, 0, 0, 0, units, MapId: 1);

    [Fact]
    public void AListenPersonIsAPersonNotSomethingToExamine() => Assert.Equal(NearbyKind.Person, Listen.Says);

    [Fact]
    public void AListenPersonIsListedWithPeople()
    {
        Assert.Single(Nearby.List(View(Listen), NearbyCategory.People));
        Assert.Empty(Nearby.List(View(Listen), NearbyCategory.Examine));
    }

    [Fact]
    public void AListenPersonIsListedByNameWithListen() =>
        Assert.Equal(["Igniter Shopper, listen, 1 step ahead"],
            Nearby.List(View(Listen with { Name = "Igniter Shopper" })).Select(thing => thing.Text()));

    [Fact]
    public void AListenPersonIsNamedByTheirLabelAsOtherPeopleAre()
    {
        var gate = new GameNamesGate(new ViewField(View(Listen with { NameKey = Key })),
            key => key == Key ? new GameMessage("CharaName_NPC_Test_01", null, "Igniter Shopper") : null,
            text => text, () => true, () => true);

        Assert.Equal("Igniter Shopper", gate.Read()!.Units.Single().Name);
    }

    [Fact]
    public void AListenPersonIsCalledOutByNameWithListen()
    {
        var field = new NavField();
        var announcer = new RecordingAnnouncer();
        long now = 1000;
        var reach = new ReachCallouts(field, announcer, () => now, () => true, () => true);
        field.Pose = new FieldPose(0, 0, 0, 0, CameraHeading: 0);
        field.Units = [Listen with { Name = "Igniter Shopper", TalkPrompt = true }];
        for (var i = 0; i < 5; i++)
        {
            now += ReachCallouts.CheckIntervalMilliseconds;
            reach.Check();
        }

        Assert.Contains(announcer.Said, said => said.Text == "Igniter Shopper, listen, in reach");
        Assert.DoesNotContain(announcer.Said, said => said.Text.Contains("examine", StringComparison.Ordinal));
    }

    [Fact]
    public void APromptedPersonsPromptTypeIsLogged()
    {
        var field = new NavField();
        var logged = new List<string>();
        long now = 1000;
        var reach = new ReachCallouts(field, new RecordingAnnouncer(), () => now, () => true, () => true, logged.Add);
        field.Pose = new FieldPose(0, 0, 0, 0, CameraHeading: 0);
        field.Units = [Listen with { Id = "npc-0-83", TalkPrompt = true, Raw = "npcKind=0 prompt=4 label=?" }];
        now += ReachCallouts.CheckIntervalMilliseconds;
        reach.Check();

        Assert.Equal(["reach prompted says=Person id=npc-0-83 named=False listen=True check=False npcKind=0 prompt=4 label=?"],
            logged);
    }

    [Fact]
    public void OffAListenPersonIsAPlainPerson()
    {
        var view = new CheckPromptsGate(new ViewField(View(Listen)), () => false).Read();

        Assert.Equal(["Person, 1 step ahead"], Nearby.List(view!).Select(thing => thing.Text()));
    }

    [Fact]
    public void OnAListenPersonStaysOne() =>
        Assert.True(new CheckPromptsGate(new ViewField(View(Listen)), () => true).Read()!.Units.Single().ListenPrompt);

    private sealed class ViewField(FieldView? view) : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => view;

        public int? MapId() => view?.MapId;

        public FieldPose? ReadPose() => null;
    }
}
