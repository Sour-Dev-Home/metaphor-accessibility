using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Messages;

/// <summary>A line's <c>&lt;V n&gt;</c> and <c>&lt;CLASS 65535 0&gt;</c> filled from the message variables (#1974,
/// docs/findings/value-and-class-tags-read-message-variables.md). The names are made up.</summary>
[Trait("Category", "Unit")]
public sealed class MessageValuesTests
{
    private const int FirstClass = 100;
    private const int FirstPerson = 10;

    private readonly Dictionary<int, int> numbers = [];
    private readonly Dictionary<int, int> serials = [];
    private bool names = true;

    private MessageValues Values(bool compiled = true)
    {
        var known = new MessageSerials(
            [new(MessageSerials.CharacterNames, FirstPerson, 1), new(MessageSerials.ClassNames, FirstClass, 2)]);
        known.Observe(new MessageFileCompiled(
            $"EN/{MessageSerials.CharacterNames}", 1, "@Name_A\n{\nAda<COLOR -1>\n<WAIT>\n}\n"));
        if (compiled)
        {
            known.Observe(new MessageFileCompiled(
                $"EN/{MessageSerials.ClassNames}", 5,
                "@ClassName_01_01\n{\nWanderer\n<WAIT>\n}\n\n@ClassName_01_02\n{\nFar Wanderer\n<WAIT>\n}\n"));
        }
        return new MessageValues(
            slot => numbers.TryGetValue(slot, out var n) ? n : null,
            slot => serials.TryGetValue(slot, out var n) ? n : null, known, () => names);
    }

    [Fact]
    public void APriceAndAnArchetypeSayWhatTheSlotsHold()
    {
        // Slot 0 an archetype's number counted from 1, slot 1 the price, as the tutorial's question has them.
        numbers[0] = 2;
        numbers[1] = 500;

        Assert.Equal(
            "<COLOR 1>500 MAG<COLOR -1> for the Far Wanderer.",
            Values().Fill("<COLOR 1><V 1> MAG<COLOR -1> for the <CLASS 65535 0>."));
    }

    [Fact]
    public void AnArchetypesSerialSaysItsName()
    {
        serials[0] = FirstClass + 1;

        Assert.Equal("The Far Wanderer Archetype", Values().Fill("The <CLASS 65535 0> Archetype"));
    }

    [Fact]
    public void AValuesSerialSaysItsMessage()
    {
        serials[0] = FirstPerson;

        Assert.Equal("That's Ada.", Values().Fill("That's <V 0>."));
    }

    [Fact]
    public void ZeroIsAValue()
    {
        numbers[0] = 0;

        Assert.Equal("You have 0.", Values().Fill("You have <V 0>."));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void AnArchetypeNumberOutsideTheFileLeavesTheTag(int number)
    {
        numbers[0] = number;

        Assert.Equal("The <CLASS 65535 0>", Values().Fill("The <CLASS 65535 0>"));
    }

    [Fact]
    public void AnotherFilesSerialIsNoArchetype()
    {
        // The session left a character's serial in slot 0 after the awakening line.
        serials[0] = FirstPerson;

        Assert.Equal("The <CLASS 65535 0>", Values().Fill("The <CLASS 65535 0>"));
    }

    [Fact]
    public void AnEmptyOrNegativeSlotLeavesTheTag()
    {
        numbers[1] = -1;

        Assert.Equal("<V 0> and <V 1>", Values().Fill("<V 0> and <V 1>"));
    }

    [Fact]
    public void ArchetypesNotCompiledYetLeaveTheTag()
    {
        numbers[0] = 1;

        Assert.Equal("The <CLASS 65535 0>", Values(compiled: false).Fill("The <CLASS 65535 0>"));
    }

    [Fact]
    public void AFixedArchetypeIsLeftForTheCleaner()
    {
        numbers[0] = 1;

        Assert.Equal("The <CLASS 2 2>", Values().Fill("The <CLASS 2 2>"));
    }

    [Fact]
    public void WithTermNamesOffOnlyTheNumberIsFilled()
    {
        names = false;
        numbers[0] = 1;
        numbers[1] = 500;

        Assert.Equal("500 for <CLASS 65535 0>", Values().Fill("<V 1> for <CLASS 65535 0>"));
    }
}
