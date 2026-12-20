using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The new-archetype line (#625): the learn function's class ID is the class's position in
/// <c>ClassName.msg</c> counted from 1, as the 2026-12-01 Debug session's slot captures and party-menu fetches matched
/// (docs/findings/class-id-is-class-name-position.md). A bond rank-up and the previous round's royal classes learn one
/// class for every member in one loop (docs/findings/archetype-gain-paths-static.md), so a burst is one line and one
/// sound. Made-up texts.</summary>
[Trait("Category", "Unit")]
public sealed class NewArchetypeNoticeTests
{
    private const int FirstClass = 1082;

    private readonly List<string> heard = [];
    private readonly FakeClock clock = new();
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
        serials, new TextCleaner(TextCleanerRules.None), new Recording(heard),
        member => member switch { 1 => "Will", 2 => "Strohl", 3 => "Hulkenberg", _ => null }, new Recording(heard),
        clock)
    {
        On = () => on,
    };

    /// <summary>What was heard once the burst window has passed: <c>cue NewArchetype</c> for the sound, else the line
    /// and whether it interrupts.</summary>
    private List<string> Heard()
    {
        clock.Advance(NewArchetypeNotice.Burst);
        return heard;
    }

    private string Said() => Assert.Single(Heard(), h => !h.StartsWith("cue ", StringComparison.Ordinal));

    [Fact]
    public void ANewArchetypeIsTheSoundThenItsLineWithItsMemberQueued()
    {
        Notice().Learned(2, 2);

        Assert.Equal(["cue NewArchetype", "New archetype for Strohl: Warrior (queued)"], Heard());
    }

    [Fact]
    public void NothingIsHeardBeforeTheBurstWindowEnds()
    {
        Notice().Learned(2, 2);
        clock.Advance(NewArchetypeNotice.Burst - TimeSpan.FromMilliseconds(1));

        Assert.Empty(heard);
    }

    [Fact]
    public void ClassIdOneIsTheFilesFirstClass()
    {
        Notice().Learned(1, 1);

        Assert.Equal("New archetype for Will: Seeker (queued)", Said());
    }

    [Fact]
    public void AnUnnamedMemberLeavesTheMemberOut()
    {
        Notice().Learned(9, 1);

        Assert.Equal("New archetype: Seeker (queued)", Said());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(-1)]
    public void AClassWithoutASpokenNameStillSaysANewArchetype(int classId)
    {
        Notice().Learned(2, classId);

        Assert.Equal("New archetype for Strohl (queued)", Said());
    }

    [Fact]
    public void OneClassLearnedBySeveralMembersIsOneLineWithoutTheMembers()
    {
        var notice = Notice();
        foreach (var member in new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 11 })
        {
            notice.Learned(member, 2);
        }

        Assert.Equal(["cue NewArchetype", "New archetype: Warrior (queued)"], Heard());
    }

    [Fact]
    public void SeveralClassesInOneBurstAreNamedTogetherInTheOrderLearned()
    {
        var notice = Notice();
        foreach (var member in new[] { 1, 2, 3 })
        {
            notice.Learned(member, 2);
            notice.Learned(member, 1);
        }

        Assert.Equal(["cue NewArchetype", "New archetypes: Warrior, Seeker (queued)"], Heard());
    }

    [Fact]
    public void SeveralClassesForOneMemberKeepTheMember()
    {
        var notice = Notice();
        notice.Learned(3, 1);
        notice.Learned(3, 2);

        Assert.Equal("New archetypes for Hulkenberg: Seeker, Warrior (queued)", Said());
    }

    [Fact]
    public void SeveralUnnamedClassesSayNewArchetypes()
    {
        var notice = Notice();
        notice.Learned(1, 3);
        notice.Learned(2, 4);

        Assert.Equal("New archetypes (queued)", Said());
    }

    [Fact]
    public void OneNamedClassAmongUnnamedOnesIsSingular()
    {
        var notice = Notice();
        notice.Learned(2, 2);
        notice.Learned(2, 4);

        Assert.Equal("New archetype for Strohl: Warrior (queued)", Said());
    }

    [Fact]
    public void AThrowingNameLookupNeverLeavesTheTimer()
    {
        var notice = new NewArchetypeNotice(
            serials, new TextCleaner(TextCleanerRules.None), new Recording(heard),
            _ => throw new InvalidOperationException("no unit"), new Recording(heard), clock);
        notice.Learned(2, 2);

        Assert.Equal(["cue NewArchetype"], Heard());
    }

    [Fact]
    public void ALearnAfterTheWindowIsItsOwnLine()
    {
        var notice = Notice();
        notice.Learned(1, 1);
        clock.Advance(NewArchetypeNotice.Burst);
        notice.Learned(2, 2);

        Assert.Equal(
            ["cue NewArchetype", "New archetype for Will: Seeker (queued)", "cue NewArchetype",
                "New archetype for Strohl: Warrior (queued)"],
            Heard());
    }

    [Fact]
    public void NothingIsHeardWhenTheSettingIsOff()
    {
        on = false;

        Notice().Learned(2, 2);

        Assert.Empty(Heard());
    }

    [Fact]
    public void TheSettingIsReadWhenTheBurstIsHeard()
    {
        var notice = Notice();
        notice.Learned(2, 2);
        on = false;

        Assert.Empty(Heard());
    }

    private sealed class Recording(List<string> heard) : IAnnouncer, ICuePlayer
    {
        public void Announce(Announcement announcement) =>
            heard.Add(announcement.Text + (announcement.Interrupt ? " (interrupt)" : " (queued)"));

        public void Play(Cue cue) => heard.Add("cue " + cue);

        public void Play(Cue cue, double pan) => heard.Add("cue " + cue + " panned");

        public void Hold(ToneChannel channel, HeldTone tone) => heard.Add("hold " + channel);

        public void Silence(ToneChannel channel) => heard.Add("silence " + channel);
    }
}
