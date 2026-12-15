using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Field.Tests;

/// <summary>Who the sonar leaves out since the player heard them out (#1969). Ids and labels are of the kinds the
/// 2026-12-15 session logged (docs/findings/talk-line-follows-the-talk-prompt-logged.md); positions are made up.
/// </summary>
[Trait("Category", "Unit")]
public sealed class TalkedToTests
{
    private const string Line = "MES_dng_npc_D02_02_Stroll_001";
    private const string ShopMenu = "ItemShopMenuChoice@ope@ui@app";

    private readonly TalkField field = new();
    private readonly TalkedTo talked;
    private StoryStep step = new(7, 3);
    private bool on = true;
    private long now = 10_000;

    public TalkedToTests() => talked = new TalkedTo(field, () => step, () => now, () => on);

    private static FieldUnit Person(string id, float z = 100) => new(FieldKind.Person, 0, 0, z, Id: id);

    [Fact]
    public void SomeoneHeardOutGoesQuietAndTheNextNearestPersonTakesThePlace()
    {
        field.People = [Person("npc-0-0", 100), Person("npc-0-1", 200), Person("npc-0-8", 300)];
        Assert.Equal(["npc-0-0", "npc-0-1"], Sounding());

        Talk("npc-0-0");

        Assert.Equal(["npc-0-1", "npc-0-8"], Sounding());
    }

    [Fact]
    public void TheRunningSonarStopsTheirVoice()
    {
        field.People = [Person("npc-0-0")];
        var sonar = new Sonar(field, new ChannelCues(), () => now, () => true, heardOut: talked.Quiet);
        sonar.Tick();
        Assert.StartsWith("npc-0-0|", sonar.ActiveSet(), StringComparison.Ordinal);

        Talk("npc-0-0");
        now += Sonar.ScanMilliseconds;
        sonar.Tick();

        Assert.Equal("-|-|-", sonar.ActiveSet());
    }

    [Fact]
    public void EveryoneStaysInTheNearbyList()
    {
        field.People = [Person("npc-0-0", 100), Person("npc-0-1", 200)];

        Talk("npc-0-0");

        Assert.Equal(["npc-0-0", "npc-0-1"], Nearby.AllWithin(field.Read()!, radius: Nearby.Radius).Select(t => t.Unit.Id));
    }

    [Fact]
    public void ATalkStillGoingDoesNotCount()
    {
        Begin("npc-0-0");
        Assert.False(Quiet("npc-0-0"));

        // Free roam reads true for a moment between two lines (#709).
        field.Roaming = true;
        talked.Poll();
        Wait(TalkedTo.SettleMilliseconds - 100);
        Assert.False(Quiet("npc-0-0"));

        Wait(200);
        Assert.True(Quiet("npc-0-0"));
    }

    [Fact]
    public void TheyAreQuietBeforeTheSonarComesBack() =>
        Assert.True(TalkedTo.SettleMilliseconds < Sonar.FreeRoamSettleMilliseconds);

    [Fact]
    public void APromptGoneJustBeforeTheLineStillSaysWho()
    {
        field.People = [Person("npc-0-0")];
        field.Prompt = "npc-0-0";
        Wait(100);
        // The press takes the prompt off and a read lands before the line.
        field.Prompt = null;
        Wait(100);
        talked.Observe(new LineRequested(0, Line));
        field.Roaming = false;
        Wait(1000);
        End();

        Assert.True(Quiet("npc-0-0"));
    }

    [Fact]
    public void ALineLongAfterThePromptIsNobodysTalk()
    {
        field.People = [Person("npc-0-0")];
        field.Prompt = "npc-0-0";
        Wait(100);
        field.Prompt = null;
        Wait(TalkedTo.PromptMilliseconds + 100);
        talked.Observe(new LineRequested(0, Line));
        field.Roaming = false;
        Wait(1000);
        End();

        Assert.False(Quiet("npc-0-0"));
    }

    [Theory]
    [InlineData("MES_npc_0001_001_KING_47_000", true)]
    [InlineData("MES_dng_npc_D02_02_Mooselk_001", true)]
    [InlineData("f11_FieldTalk_FirstTime_000", true)]
    [InlineData("MES_f02_FLT_normal_000_010_02", true)]
    [InlineData("MES_h_dng_start_00_003", false)]
    [InlineData("MEScol_access_hotel_02", false)]
    [InlineData("MES_MapOpen_yoru", false)]
    [InlineData("MES_D02_01_e06_001", false)]
    public void OnlyAPersonsOwnLinesAreATalk(string label, bool talk)
    {
        Talk("npc-0-0", label);

        Assert.Equal(talk, Quiet("npc-0-0"));
    }

    [Fact]
    public void TheObjectiveMovingOnBringsThemBack()
    {
        Talk("npc-0-0");
        step = new(8, 3);
        Wait(TalkedTo.StoryMilliseconds);
        Assert.False(Quiet("npc-0-0"));

        Talk("npc-0-0");
        step = new(8, 4);
        Wait(TalkedTo.StoryMilliseconds);
        Assert.False(Quiet("npc-0-0"));
    }

    [Fact]
    public void ATalkThatMovesTheStoryOnLeavesThemPinging()
    {
        Wait(100);
        Begin("npc-0-0");
        step = new(8, 3);
        End();

        Assert.False(Quiet("npc-0-0"));
    }

    [Fact]
    public void AStepThatCannotBeReadIsNoChange()
    {
        Talk("npc-0-0");
        step = default;
        Wait(TalkedTo.StoryMilliseconds);
        step = new(7, 3);
        Wait(TalkedTo.StoryMilliseconds);

        Assert.True(Quiet("npc-0-0"));
    }

    [Fact]
    public void TheStepIsTheObjectiveRowAndTheDungeonRowAndNoOtherFlag()
    {
        IReadOnlyList<MainMissionRow> rows = [new(0x1165, "a"), new(0x1166, "b")];
        var set = new HashSet<int> { 0x1165, DungeonMissionFlags.FirstFlag };
        StoryStep Read() => StoryStep.Read(flag => set.Contains(flag), rows);

        Assert.Equal(new StoryStep(0, 0), Read());
        set.Add(0x2a1e);
        Assert.Equal(new StoryStep(0, 0), Read());
        set.Add(0x1166);
        set.Add(DungeonMissionFlags.FirstFlag + 1);
        Assert.Equal(new StoryStep(1, 1), Read());
        Assert.Null(StoryStep.Read(flag => set.Contains(flag), null).Row);
    }

    [Fact]
    public void EnteringTheAreaAgainBringsThemBack()
    {
        Talk("npc-0-0");
        field.Map = 138;
        Wait(100);
        field.Map = 140;
        Wait(100);

        Assert.False(Quiet("npc-0-0"));
    }

    [Fact]
    public void ATalkThatEndsOnAnotherMapDoesNotCount()
    {
        Begin("npc-0-0");
        field.Map = 138;
        End();

        Assert.False(Quiet("npc-0-0"));
    }

    [Theory]
    [InlineData(SlotScreens.LoadClass)]
    [InlineData(CursorScreens.TitleClass)]
    public void ALoadIntoTheSameAreaBringsThemBack(string screen)
    {
        Talk("npc-0-0");
        talked.Observe(new ScreenEvent(ScreenChange.Entered, null, screen, 0));

        Assert.False(Quiet("npc-0-0"));
    }

    [Fact]
    public void AShopkeeperKeepsPingingEvenWhenALaterTalkOpensNoShop()
    {
        Begin("npc-0-8");
        talked.Observe(new ScreenEvent(ScreenChange.Entered, null, ShopMenu, 0));
        End();
        Assert.False(Quiet("npc-0-8"));

        Talk("npc-0-8");
        Assert.False(Quiet("npc-0-8"));

        // The same row on another map is someone else.
        field.Map = 138;
        Wait(100);
        Talk("npc-0-8");
        Assert.True(Quiet("npc-0-8"));
    }

    [Fact]
    public void AShopkeeperQuietSinceATalkWithNoShopPingsAgain()
    {
        Talk("npc-0-8");
        Assert.True(Quiet("npc-0-8"));

        Begin("npc-0-8");
        talked.Observe(new ScreenEvent(ScreenChange.Entered, null, ShopMenu, 0));
        End();

        Assert.False(Quiet("npc-0-8"));
    }

    [Fact]
    public void AMapThatCannotBeReadIsNoChange()
    {
        Talk("npc-0-0");
        field.Map = null;
        Wait(1000);
        field.Map = 140;
        Wait(100);

        Assert.True(Quiet("npc-0-0"));
    }

    [Fact]
    public void ATalkIsNotOverBeforeItsWindowOpens()
    {
        field.People = [Person("npc-0-0")];
        field.Prompt = "npc-0-0";
        Wait(200);
        talked.Observe(new LineRequested(0, Line));
        talked.Poll();

        Assert.False(Quiet("npc-0-0"));
    }

    [Fact]
    public void AShopOpenedAfterATalkIsOverMakesNoShopkeeper()
    {
        Talk("npc-0-0");
        talked.Observe(new ScreenEvent(ScreenChange.Entered, null, ShopMenu, 0));

        Assert.True(Quiet("npc-0-0"));
    }

    [Fact]
    public void TwoPeopleSharingAnIdKeepPinging()
    {
        field.People = [Person("npc-0-0", 100), Person("npc-0-0", 900)];

        Talk("npc-0-0");

        Assert.False(Quiet("npc-0-0"));
    }

    [Fact]
    public void WithTheSonarOffThePeopleAreNotRead()
    {
        on = false;
        Wait(500);
        Assert.Equal(0, field.Reads);

        on = true;
        Wait(500);
        Assert.NotEqual(0, field.Reads);
    }

    private bool Quiet(string id) => talked.Quiet(Person(id));

    private IEnumerable<string?> Sounding() => Sonar
        .Select(field.Read()!, Nearby.Radius, perKind: 2, voices: 3, heardOut: talked.Quiet).Select(unit => unit.Id);

    private void Talk(string id, string label = Line)
    {
        Begin(id, label);
        End();
    }

    private void Begin(string id, string label = Line)
    {
        if (field.People.Count == 0)
        {
            field.People = [Person(id)];
        }
        else if (!field.People.Any(unit => unit.Id == id))
        {
            field.People = [.. field.People, Person(id)];
        }
        field.Prompt = id;
        Wait(200);
        talked.Observe(new LineRequested(0, label));
        field.Prompt = null;
        field.Roaming = false;
        Wait(2000);
    }

    private void End()
    {
        field.Roaming = true;
        Wait(Sonar.FreeRoamSettleMilliseconds + 100);
    }

    // As the game's keys reads: a poll every 50 ms.
    private void Wait(long milliseconds)
    {
        for (var end = now + milliseconds; now < end;)
        {
            now += 50;
            talked.Poll();
        }
    }

    private sealed class TalkField : IFieldReads
    {
        public IReadOnlyList<FieldUnit> People { get; set; } = [];

        public string? Prompt { get; set; }

        public bool Roaming { get; set; } = true;

        public int? Map { get; set; } = 140;

        public int Reads { get; private set; }

        public bool InFreeRoam() => Roaming;

        public FieldView? Read()
        {
            Reads++;
            return new(0, 0, 0, 0, [.. People.Select(unit => unit with { TalkPrompt = unit.Id == Prompt })], MapId: Map);
        }

        public int? MapId() => Map;

        public FieldPose? ReadPose() => new(0, 0, 0, 0);
    }
}
