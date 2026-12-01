using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The new-archetype line (#625): the learn function's class ID is the class's position in
/// <c>ClassName.msg</c> counted from 1, as the 2026-12-01 Debug session's slot captures and party-menu fetches matched
/// (docs/findings/class-id-is-class-name-position.md). Made-up texts.</summary>
[Trait("Category", "Unit")]
public sealed class NewArchetypeNoticeTests
{
    private const int FirstClass = 1082;

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageSerials serials = new([new SerialRange(MessageSerials.ClassNames, FirstClass, 3)]);
    private bool on = true;

    public NewArchetypeNoticeTests() =>
        serials.Observe(new MessageFileCompiled("EN/" + MessageSerials.ClassNames, 1, """
            //--------
            @ClassName_01_01
            {
            Seeker
            }

            @ClassName_02_01
            {
            Warrior
            }

            @ClassName_99_01
            {
            @ClassName_99_01
            }
            """));

    private NewArchetypeNotice Notice() => new(
        serials, new TextCleaner(TextCleanerRules.None), announcer,
        member => member switch { 1 => "Will", 2 => "Strohl", _ => null })
    {
        On = () => on,
    };

    private List<Announcement> Said() => [.. announcer.Said];

    [Fact]
    public void ANewArchetypeIsSaidWithItsMemberQueued()
    {
        Notice().Learned(2, 2);

        Assert.Equal([new Announcement("New archetype for Strohl: Warrior", Interrupt: false)], Said());
    }

    [Fact]
    public void ClassIdOneIsTheFilesFirstClass()
    {
        Notice().Learned(1, 1);

        Assert.Equal("New archetype for Will: Seeker", Assert.Single(Said()).Text);
    }

    [Fact]
    public void AnUnnamedMemberLeavesTheMemberOut()
    {
        Notice().Learned(9, 1);

        Assert.Equal("New archetype: Seeker", Assert.Single(Said()).Text);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(-1)]
    public void AClassWithoutASpokenNameStillSaysANewArchetype(int classId)
    {
        Notice().Learned(2, classId);

        Assert.Equal("New archetype for Strohl", Assert.Single(Said()).Text);
    }

    [Fact]
    public void NothingIsSaidWhenTheSettingIsOff()
    {
        on = false;

        Notice().Learned(2, 2);

        Assert.Empty(Said());
    }
}
