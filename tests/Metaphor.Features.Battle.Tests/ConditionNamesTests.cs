using System.Globalization;
using System.Text;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle.Tests;

/// <summary>A condition bit is named from the game's condition file by its id in the game's table, less one (#164).
/// Made-up names; the table is the build's.</summary>
[Trait("Category", "Unit")]
public sealed class ConditionNamesTests
{
    /// <summary>The condition file at the build's count, its position <c>n</c> named "Test Condition n" but for
    /// position 0, "Test Poison", and 12, "Test KO".</summary>
    internal static MessageFilePositions Kept(int count = 14)
    {
        var files = new MessageFilePositions(GameTerms.Steam18330018);
        var source = new StringBuilder();
        for (var n = 0; n < count; n++)
        {
            var name = n switch
            {
                0 => "Test Poison",
                12 => "Test KO",
                _ => string.Create(CultureInfo.InvariantCulture, $"Test Condition {n}"),
            };
            source.Append(CultureInfo.InvariantCulture, $"@BadStatus_{n}\n{{\n{name}\n}}\n\n");
        }
        files.Observe(new MessageFileCompiled($"EN/{GameTerms.ConditionFile}", 10, source.ToString()));
        return files;
    }

    [Fact]
    public void EachBitInTheTableIsItsPositionLessOne()
    {
        var names = new ConditionNames(Kept());

        Assert.Equal("Test Poison", names.Name(0x1));
        Assert.Equal("Test Condition 6", names.Name(0x1000));
        Assert.Equal("Test Condition 7", names.Name(0x2000));
        Assert.Equal("Test Condition 11", names.Name(0x20000));
        // Knocked out and the start stun swap order in the table: ids 13 and 14.
        Assert.Equal("Test KO", names.Name(0x80000));
        Assert.Equal("Test Condition 13", names.Name(0x40000));
    }

    [Fact]
    public void ABitOutsideTheTableOrAnotherBuildsFileHasNoName()
    {
        Assert.Null(new ConditionNames(Kept()).Name(0x40));
        Assert.Null(new ConditionNames(Kept()).Name(0x3));
        Assert.Null(new ConditionNames(Kept(count: 15)).Name(0x1));
    }
}
