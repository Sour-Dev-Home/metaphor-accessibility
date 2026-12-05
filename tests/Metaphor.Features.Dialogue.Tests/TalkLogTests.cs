using System.Buffers.Binary;
using Metaphor.Core.Logging;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>The Debug talk log (#1586): each person heard in the dialogue window is a <c>talk</c> event once a
/// conversation, and a name the player typed is never written. Made-up names only.</summary>
[Trait("Category", "Unit")]
public sealed class TalkLogTests
{
    private readonly PlaythroughEvents events = new();
    private readonly List<PlaythroughEvent> raised = [];
    private long now = 1000;

    public TalkLogTests() => events.Raised += raised.Add;

    private TalkLog Log(Func<string, bool>? typed = null) => new(events, typed ?? (_ => false), () => now);

    [Fact]
    public void EachSpeakerIsATalkEventOnceAConversation()
    {
        var shown = new ShownLine { Talk = Log() };

        shown.Record("Merchant", "Welcome.");
        shown.Record("", "A bell rings.");
        shown.Record("Guard", "Halt.");
        shown.Record("Merchant", "Anything else?");
        now += TalkLog.RepeatMilliseconds;
        shown.Record("Merchant", "Back again?");

        Assert.Equal(["Merchant", "Guard", "Merchant"], raised.Select(e => e.What));
        Assert.All(raised, e => Assert.Equal("talk", e.Why));
    }

    [Fact]
    public void ATypedNameIsWrittenAsThePlaceholder()
    {
        Log(speaker => speaker == "Zed").Heard("Zed");

        Assert.Equal(LogScrubber.Name, Assert.Single(raised).What);
    }

    [Fact]
    public void ASpeakerHoldingATypedNameIsTyped()
    {
        var memory = new Memory { Hero = "Zed" };
        var typed = new TypedNames(new GameNames(memory, new MessageLibrary()));

        Assert.True(typed.Holds("Zed"));
        Assert.True(typed.Holds("zed (in disguise)"));
        Assert.False(typed.Holds("Merchant"));
        // A read that fails later doesn't let the name through.
        memory.Hero = null;
        Assert.True(typed.Holds("Zed"));
    }

    private sealed class Memory : IGameNameMemory
    {
        public string? Hero { get; set; }

        public byte[]? CharacterEntry(int character) => null;

        public int? FollowerCharacter(int follower) => null;

        public bool? StoryFlag(int flag) => null;

        public byte[]? TypedName(TypedName name)
        {
            if (name != Core.Messages.TypedName.Hero || Hero is not { } hero)
            {
                return null;
            }
            var field = new byte[TypedNameText.Size];
            for (var i = 0; i < hero.Length; i++)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(field.AsSpan(i * 4), hero[i]);
            }
            return field;
        }
    }
}
