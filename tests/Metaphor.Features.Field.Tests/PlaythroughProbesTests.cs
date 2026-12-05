using Metaphor.Core.Logging;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Field.Tests;

/// <summary>The Debug playthrough probes (#1598): story flag changes at a scene start or a map change, quest state
/// changes, and chests opened or left unopened, each a playthrough event for the trail. Made-up flags, quests and
/// spots only.</summary>
[Trait("Category", "Unit")]
public sealed class PlaythroughProbesTests
{
    private readonly StandInReads reads = new();
    private readonly StandInField field = new();
    private readonly PlaythroughEvents events = new();
    private readonly List<PlaythroughEvent> heard = [];
    private readonly PlaythroughProbes probes;
    private long now = 1000;

    public PlaythroughProbesTests()
    {
        events.Raised += heard.Add;
        probes = new PlaythroughProbes(reads, field, events, () => now);
    }

    private sealed class StandInReads : IPlaythroughProbeReads
    {
        public byte[]? Flags { get; set; } = new byte[PlaythroughProbeLayout.StoryFlagBytes];

        public byte[]? Quests { get; set; } =
            new byte[PlaythroughProbeLayout.QuestCount * PlaythroughProbeLayout.QuestRecordSize];

        public byte[]? StoryFlags() => Flags is null ? null : (byte[])Flags.Clone();

        public byte[]? QuestRecords() => Quests is null ? null : (byte[])Quests.Clone();

        public BgmState? Music { get; set; }

        public int BgmReads { get; private set; }

        public BgmState? Bgm()
        {
            BgmReads++;
            return Music;
        }

        public void Set(int flag, bool on)
        {
            if (on)
            {
                Flags![flag >> 3] |= (byte)(1 << (flag & 7));
            }
            else
            {
                Flags![flag >> 3] &= (byte)~(1 << (flag & 7));
            }
        }

        public void Quest(int id, int state, int progression = 0)
        {
            var at = id * PlaythroughProbeLayout.QuestRecordSize;
            BitConverter.TryWriteBytes(Quests.AsSpan(at, 2), (ushort)state);
            BitConverter.TryWriteBytes(Quests.AsSpan(at + 4, 2), (ushort)progression);
        }
    }

    private sealed class StandInField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public int? Map { get; set; } = 3;

        public List<FieldUnit> Units { get; } = [];

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => new(0, 0, 0, 0, [.. Units]);

        public int? MapId() => Map;

        public FieldPose? ReadPose() => new FieldPose(0, 0, 0, 0);
    }

    private void Poll()
    {
        now += PlaythroughProbes.PollMilliseconds;
        probes.Poll();
    }

    private static string Data(PlaythroughEvent happened, string key) =>
        happened.Data!.Single(pair => pair.Key == key).Value;

    [Fact]
    public void TheFirstPollIsTheBaselineAndSaysNothing()
    {
        reads.Set(0x1166, true);
        reads.Quest(4, 2);

        Poll();

        Assert.Empty(heard);
    }

    [Fact]
    public void AMapChangeSaysEachFlagSetAndClearedSinceTheLastSnapshot()
    {
        reads.Set(0x10, true);
        Poll();
        reads.Set(0x1166, true);
        reads.Set(0x3c98, true);
        reads.Set(0x10, false);
        field.Map = 4;

        Poll();

        var story = Assert.Single(heard, e => e.Why == "story");
        Assert.Equal("map", story.What);
        Assert.Equal("0x1166,0x3c98", Data(story, "set"));
        Assert.Equal("0x10", Data(story, "cleared"));
    }

    [Fact]
    public void ASceneStartSaysTheFlagsChangedBeforeItWithItsName()
    {
        Poll();
        reads.Set(0x200, true);

        probes.Observe(new MessageFileCompiled("EN/message/event/e01_004_001.msg", 1, ""));
        probes.Poll();

        var story = Assert.Single(heard);
        Assert.Equal("story", story.Why);
        Assert.Equal("e01_004_001", story.What);
        Assert.Equal("0x200", Data(story, "set"));
    }

    [Fact]
    public void FlagsChangedOnTheSameMapWaitForASceneOrAMapChange()
    {
        Poll();
        reads.Set(0x200, true);

        Poll();
        probes.Observe(new MessageFileCompiled("EN/message/field/f_0001.msg", 1, ""));
        Poll();

        Assert.DoesNotContain(heard, e => e.Why == "story");
    }

    [Fact]
    public void ALongChangeListStopsAtTheLimitAndCountsTheRest()
    {
        Poll();
        for (var flag = 0; flag < PlaythroughProbes.ListLimit + 3; flag++)
        {
            reads.Set(flag, true);
        }
        field.Map = 4;

        Poll();

        var story = Assert.Single(heard);
        Assert.Equal(PlaythroughProbes.ListLimit, Data(story, "set").Split(',').Length);
        Assert.Equal("3", Data(story, "more"));
    }

    [Fact]
    public void AnUnreadTableKeepsTheLastSnapshot()
    {
        Poll();
        reads.Flags = null;
        field.Map = 4;
        Poll();
        reads.Flags = new byte[PlaythroughProbeLayout.StoryFlagBytes];
        reads.Set(0x40, true);
        field.Map = 5;

        Poll();

        var story = Assert.Single(heard);
        Assert.Equal("0x40", Data(story, "set"));
    }

    [Fact]
    public void AQuestAcceptedAndCompletedIsSaidWithItsStateAndProgression()
    {
        reads.Quest(7, 1);
        Poll();
        reads.Quest(7, 2, 1);
        Poll();
        reads.Quest(7, 4, 1);

        Poll();

        Assert.Equal(2, heard.Count);
        Assert.All(heard, e => Assert.Equal(("quest", "7"), (e.Why, e.What)));
        Assert.Equal(("obtained", "accepted", "1"),
            (Data(heard[0], "from"), Data(heard[0], "state"), Data(heard[0], "progression")));
        Assert.Equal(("accepted", "completed"), (Data(heard[1], "from"), Data(heard[1], "state")));
    }

    [Fact]
    public void AQuestsProgressionMovingIsSaidToo()
    {
        reads.Quest(2, 2, 0);
        Poll();
        reads.Quest(2, 2, 3);

        Poll();

        var quest = Assert.Single(heard);
        Assert.Equal(("accepted", "accepted", "3"),
            (Data(quest, "from"), Data(quest, "state"), Data(quest, "progression")));
    }

    [Fact]
    public void AChestOpenedOnTheMapIsSaidWithItsSpot()
    {
        field.Units.Add(new FieldUnit(FieldKind.Chest, 100, 0, -50, Opened: false));
        Poll();
        field.Units[0] = field.Units[0] with { Opened = true };

        Poll();

        var chest = Assert.Single(heard);
        Assert.Equal(("chest", "opened", "100,0,-50"), (chest.Why, chest.What, Data(chest, "at")));
    }

    [Fact]
    public void LeavingAMapSaysTheChestsLeftUnopened()
    {
        field.Units.Add(new FieldUnit(FieldKind.Chest, 100, 0, -50, Opened: false));
        field.Units.Add(new FieldUnit(FieldKind.Chest, 300, 0, 20, Opened: true));
        field.Units.Add(new FieldUnit(FieldKind.Door, 9, 0, 9));
        Poll();
        field.Units.Clear();
        field.Map = 4;

        Poll();

        var chests = Assert.Single(heard, e => e.Why == "chests");
        Assert.Equal("unopened", chests.What);
        Assert.Equal(("3", "1", "1", "100,0,-50"),
            (Data(chests, "from"), Data(chests, "unopened"), Data(chests, "opened"), Data(chests, "at")));
    }

    [Fact]
    public void AnUnreadMapIsNoMapChange()
    {
        field.Units.Add(new FieldUnit(FieldKind.Chest, 100, 0, -50, Opened: false));
        Poll();
        reads.Set(0x40, true);
        field.Map = null;
        Poll();
        field.Map = 3;

        Poll();

        Assert.Empty(heard);
    }

    [Fact]
    public void AReadThatThrowsSaysNothingAndTheNextReadGoesOn()
    {
        var throwing = new PlaythroughProbes(new ThrowingReads(), field, events, () => now);
        now += PlaythroughProbes.PollMilliseconds;

        throwing.Poll();

        Assert.Empty(heard);
    }

    private sealed class ThrowingReads : IPlaythroughProbeReads
    {
        public byte[]? StoryFlags() => throw new InvalidOperationException("unreadable");

        public byte[]? QuestRecords() => throw new InvalidOperationException("unreadable");

        public BgmState? Bgm() => throw new InvalidOperationException("unreadable");
    }

    // #1615: the BGM object's cue and playback id, read a few times a second; each change is one `bgm` event.
    [Fact]
    public void TheFirstReadBgmSaysWhatPlaysFromNothing()
    {
        reads.Music = new BgmState(12, 0x101, 12);

        Poll();

        var bgm = Assert.Single(heard);
        Assert.Equal(("bgm", "12"), (bgm.Why, bgm.What));
        Assert.Equal(("", "257", "", "12"),
            (Data(bgm, "from"), Data(bgm, "playback"), Data(bgm, "fromPlayback"), Data(bgm, "playerCue")));
    }

    [Fact]
    public void ACueChangeSaysTheOldAndNewCue()
    {
        reads.Music = new BgmState(12, 0x101, 12);
        Poll();
        heard.Clear();
        reads.Music = new BgmState(40, 0x102, 40);

        now += PlaythroughProbes.BgmPollMilliseconds;
        probes.Poll();

        var bgm = Assert.Single(heard);
        Assert.Equal(("bgm", "40"), (bgm.Why, bgm.What));
        Assert.Equal(("12", "40", "257", "258"),
            (Data(bgm, "from"), Data(bgm, "playerCue"), Data(bgm, "fromPlayback"), Data(bgm, "playback")));
    }

    [Fact]
    public void ANewPlaybackOfTheSameCueIsAChange()
    {
        reads.Music = new BgmState(12, 0x101, 12);
        Poll();
        heard.Clear();
        reads.Music = new BgmState(12, 0x105, 12);

        Poll();

        Assert.Equal(("12", "261"), (Data(Assert.Single(heard), "from"), Data(heard[0], "playback")));
    }

    [Fact]
    public void APlayerCueChangeAloneIsAChange()
    {
        reads.Music = new BgmState(12, 0x101, 12);
        Poll();
        heard.Clear();
        reads.Music = new BgmState(12, 0x101, 13);

        Poll();

        Assert.Equal("13", Data(Assert.Single(heard), "playerCue"));
    }

    [Fact]
    public void AnUnchangedBgmSaysNothing()
    {
        reads.Music = new BgmState(12, 0x101, 12);
        Poll();
        heard.Clear();

        Poll();
        Poll();

        Assert.Empty(heard);
    }

    [Fact]
    public void AnUnreadableBgmSaysNothingAndKeepsTheLastRead()
    {
        reads.Music = new BgmState(12, 0x101, 12);
        Poll();
        heard.Clear();
        reads.Music = null;
        Poll();
        reads.Music = new BgmState(12, 0x101, 12);

        Poll();

        Assert.Empty(heard);
    }

    [Fact]
    public void TheBgmIsReadOftenerThanTheTables()
    {
        Poll();
        var before = reads.BgmReads;

        for (var i = 0; i < 4; i++)
        {
            now += PlaythroughProbes.BgmPollMilliseconds;
            probes.Poll();
        }
        now += 1;
        probes.Poll();

        Assert.True(PlaythroughProbes.BgmPollMilliseconds < PlaythroughProbes.PollMilliseconds);
        Assert.Equal(before + 4, reads.BgmReads);
    }

    [Fact]
    public void ABgmReadThatThrowsStillReadsTheRest()
    {
        var music = new ThrowingMusic(reads);
        var throwing = new PlaythroughProbes(music, field, events, () => now);
        now += PlaythroughProbes.PollMilliseconds;
        throwing.Poll();
        reads.Quest(4, 2);
        now += PlaythroughProbes.PollMilliseconds;

        throwing.Poll();

        Assert.Equal("quest", Assert.Single(heard).Why);
    }

    private sealed class ThrowingMusic(StandInReads tables) : IPlaythroughProbeReads
    {
        public byte[]? StoryFlags() => tables.StoryFlags();

        public byte[]? QuestRecords() => tables.QuestRecords();

        public BgmState? Bgm() => throw new InvalidOperationException("unreadable");
    }

    [Fact]
    public void ChestsAreReadOnlyInFreeRoam()
    {
        field.Units.Add(new FieldUnit(FieldKind.Chest, 100, 0, -50, Opened: false));
        Poll();
        field.Roaming = false;
        field.Units[0] = field.Units[0] with { Opened = true };

        Poll();

        Assert.Empty(heard);
    }

    [Fact]
    public void PollsCloserThanTheIntervalReadNothing()
    {
        Poll();
        reads.Quest(1, 2);
        now += 1;

        probes.Poll();

        Assert.Empty(heard);
    }
}
