using Metaphor.Core.Messages;

namespace Metaphor.Features.Field.Tests;

/// <summary>The settings <c>field.peopleNames</c> (testing) and <c>field.doorNames</c> (#687,
/// docs/findings/field-people-and-door-labels-static.md): a nameless person or door with a label hash from the game's
/// tables is called by that label's words. Made-up labels and words only.</summary>
[Trait("Category", "Unit")]
public sealed class GameNamesGateTests
{
    private const string Shopper = "CharaName_NPC_Test_01";
    private const string Tavern = "AccessPointName_Door_Test_01";
    private const string Street = "MapName_Test_01";
    private const string Action = "AccessPointName_DNG_Test_02";
    private const string Elsewhere = "SomeOther_Test_01";

    private static readonly Dictionary<string, GameMessage> Messages = new()
    {
        [Key('1')] = new(Shopper, null, "<x>Busy Shopper\n<WAIT>"),
        [Key('2')] = new(Tavern, null, "Quiet Tavern"),
        [Key('3')] = new(Street, null, "Long Street"),
        [Key('4')] = new(Action, null, "Back Door"),
        [Key('5')] = new(Elsewhere, null, "Not A Name"),
        [Key('6')] = new("CharaName_Npc_Test_02", null, "Old Sailor"),
    };

    private static string Key(char digit) => new(digit, 32);

    private static string Clean(string text) => text.Replace("<x>", "", StringComparison.Ordinal);

    private static GameNamesGate Gate(FieldView view, bool people = true, bool doors = true) => new(
        new ViewField(view), key => Messages.GetValueOrDefault(key), Clean, () => people, () => doors);

    private static FieldView View(params FieldUnit[] units) => new(0, 0, 0, 0, units, MapId: 1);

    private static FieldUnit Person(char key) => new(FieldKind.Person, 0, 0, 0, NameKey: Key(key));

    private static FieldUnit Door(char key) => new(FieldKind.Door, 0, 0, 0, NameKey: Key(key));

    [Fact]
    public void APersonIsCalledByTheirNameAndADoorByWhereItLeads()
    {
        var view = Gate(View(Person('1'), Person('6'), Door('2'), Door('3'))).Read()!;

        Assert.Equal(["Busy Shopper", "Old Sailor", "Door to Quiet Tavern", "Door to Long Street"],
            view.Units.Select(u => u.Name));
    }

    // #2526: a gate that left ReadArea to the interface's default would hand the area overview a near, but gated, read.
    [Fact]
    public void EveryReaderAroundAnotherPassesTheWholeAreaOn()
    {
        var wrappers = typeof(GameNamesGate).Assembly.GetTypes()
            .Where(type => type.IsClass && typeof(IFieldReads).IsAssignableFrom(type)).ToList();

        Assert.NotEmpty(wrappers);
        Assert.All(wrappers, type => Assert.NotNull(type.GetMethod(nameof(IFieldReads.ReadArea))));
    }

    [Fact]
    public void ADoorWhoseNameEndsInDoorIsSaidAsItIs() =>
        Assert.Equal("Back Door", Gate(View(Door('4'))).Read()!.Units[0].Name);

    [Fact]
    public void WithNoLabelAnUnknownOneOrAnotherKindsLabelItStaysNameless()
    {
        var view = Gate(View(
            new FieldUnit(FieldKind.Person, 0, 0, 0), Person('9'), Person('2'), Door('1'), Door('5'))).Read()!;

        Assert.All(view.Units, unit => Assert.Null(unit.Name));
        Assert.Equal("Person", Nearby.KindWord(view.Units[0].Says));
    }

    [Fact]
    public void EachSettingNamesOnlyItsOwnKind()
    {
        var units = new[] { Person('1'), Door('2') };

        Assert.Equal([null, "Door to Quiet Tavern"], Gate(View(units), people: false).Read()!.Units.Select(u => u.Name));
        Assert.Equal(["Busy Shopper", null], Gate(View(units), doors: false).Read()!.Units.Select(u => u.Name));
        var off = View(units);
        Assert.Same(off, Gate(off, people: false, doors: false).Read());
    }

    [Fact]
    public void ANamedUnitAndAPersonToCheckKeepTheirOwn()
    {
        var view = Gate(View(
            new FieldUnit(FieldKind.Person, 0, 0, 0, Name: "Mine", NameKey: Key('1')),
            new FieldUnit(FieldKind.Person, 0, 0, 0, NameKey: Key('1'), CheckPrompt: true))).Read()!;

        Assert.Equal(["Mine", null], view.Units.Select(u => u.Name));
    }

    [Fact]
    public void ALabelIsLookedUpOnceFoundButAgainUntilThen()
    {
        var asked = 0;
        var compiled = false;
        var view = View(Person('1'));
        var gate = new GameNamesGate(new ViewField(view), key =>
        {
            asked++;
            return compiled ? Messages[key] : null;
        }, Clean, () => true, () => true);

        Assert.Null(gate.Read()!.Units[0].Name);
        compiled = true;
        Assert.Equal("Busy Shopper", gate.Read()!.Units[0].Name);
        Assert.Equal("Busy Shopper", gate.Read()!.Units[0].Name);
        Assert.Equal(2, asked);
    }

    [Fact]
    public void WordsAreTheFirstCleanedLineOfTheirKindsLabel()
    {
        Assert.Equal("Busy Shopper", GameNamesGate.PersonWords(Messages[Key('1')], Clean));
        Assert.Null(GameNamesGate.PersonWords(new(Shopper, null, " \n"), Clean));
        Assert.Null(GameNamesGate.PersonWords(null, Clean));
        Assert.Null(GameNamesGate.DoorWords(Messages[Key('1')], Clean));
        Assert.Equal("Door to Long Street", GameNamesGate.DoorWords(Messages[Key('3')], Clean));
    }

    private sealed class ViewField(FieldView view) : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => view;

        public int? MapId() => view.MapId;

        public FieldPose? ReadPose() => view.Pose;
    }
}
