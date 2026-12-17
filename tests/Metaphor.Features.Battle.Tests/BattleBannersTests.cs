using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The in-turn situation banner (#692): a banner of the situation kind is said from the situation file at its
/// id's position, queued, once. A fake banner source in, announcements out; labels follow the game's, the text is made
/// up.</summary>
[Trait("Category", "Unit")]
public sealed class BattleBannersTests
{
    private const int Situation = BattleBanners.SituationKind;

    private readonly RecordingAnnouncer announcer = new();
    // The test file holds three messages, so the shape names three in place of the build's 259.
    private readonly MessageFilePositions files = new([new(BattleBanners.SituationFile, 3)]);
    private long now = 10_000;
    private readonly BattleBanners banners;

    public BattleBannersTests()
    {
        files.Observe(new MessageFileCompiled($"EN/{BattleBanners.SituationFile}", 10, """
            @jyokyo_helpText_A
            {
            Test attack rose!
            <WAIT>
            }

            @jyokyo_helpText_B
            {
            <V 0> is testing up!
            <WAIT>
            }

            @jyokyo_helpText_C
            {
            Not enough test!
            <WAIT>
            }
            """));
        banners = new BattleBanners(files, announcer, new TextCleaner(TextCleanerRules.None), () => now);
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void ASituationBannerIsSaidFromItsPositionInTheSituationFileQueued()
    {
        Assert.Equal("Test attack rose!", banners.Shown(Situation, 0));
        banners.Shown(Situation, 2);

        Assert.Equal(["Test attack rose!", "Not enough test!"], Said());
        Assert.All(announcer.Said, said => Assert.False(said.Interrupt));
    }

    // #1459's reviewer: a situation line had no speech kind, so the policy passed it on ahead of a waiting action line.
    [Fact]
    public void ASituationLineWaitsBehindAWaitingActionLineThroughTheSpeechPolicy()
    {
        var clock = new StepClock();
        var progress = new Progress { Speaking = true };
        var speech = new RecordingAnnouncer();
        using var policy = new SpeechPolicy(speech, progress, () => true, clock);
        var actions = new ActionLines(policy, _ => "Enemy", TimeProvider.System) { On = () => true };
        var heard = new BattleBanners(files, policy, new TextCleaner(TextCleanerRules.None), () => now);
        actions.Named("Myriad Shots");
        actions.Ended();
        heard.Shown(Situation, 0);
        heard.Shown(Situation, 2);
        for (var turn = 0; turn < 3; turn++)
        {
            progress.Speaking = false;
            clock.Advance(PacedBackend.Settle);
            policy.Flush();
            progress.Speaking = true;
        }

        Assert.Equal(["Myriad Shots", "Test attack rose!", "Not enough test!"], speech.Said.Select(said => said.Text));
    }

    // #1449: a situation line said ("…is powering up!") is told, so a Charge that hits nothing leaves its name unsaid.
    [Fact]
    public void ASituationLineSaidIsToldAndAMoveBannerIsNot()
    {
        var told = 0;
        var heard = new BattleBanners(files, announcer, new TextCleaner(TextCleanerRules.None), () => now)
        {
            SituationSaid = () => told++,
        };

        heard.Shown(BattleBanners.MoveKind, 12);
        Assert.Equal(0, told);
        heard.Shown(Situation, 0);

        Assert.Equal(1, told);
    }

    // #1971: a stat banner taken to be said with who it landed on is still the action's line.
    [Fact]
    public void ABannerTakenAsAStatChangeIsNotSaidButCountsAsTheActionsLine()
    {
        var told = 0;
        var heard = new BattleBanners(files, announcer, new TextCleaner(TextCleanerRules.None), () => now)
        {
            SituationSaid = () => told++,
            StatChange = (_, _) => true,
        };

        Assert.Null(heard.Shown(Situation, 0));
        Assert.Empty(announcer.Said);
        Assert.Equal(1, told);
    }

    [Fact]
    public void AMoveBannersSkillAndASituationsSubjectSerialAreHeardEvenWithNamesOff()
    {
        var moves = new List<int>();
        var subjects = new List<int>();
        var heard = new BattleBanners(files, announcer, new TextCleaner(TextCleanerRules.None), () => now)
        {
            Moved = moves.Add,
            Subject = subjects.Add,
        };

        heard.Shown(BattleBanners.MoveKind, 42);
        heard.Shown(Situation, 1, new Metaphor.Core.Battle.BannerName(500, null));

        Assert.Equal([42], moves);
        Assert.Equal([500], subjects);
    }

    // #1385: each move or item banner starts an action, whose hits are a new hit set; a situation banner doesn't.
    [Fact]
    public void EachMoveOrItemBannerStartsAnAction()
    {
        var actions = 0;
        var heard = new BattleBanners(files, announcer, new TextCleaner(TextCleanerRules.None), () => now, () => false)
        {
            ActionStarted = _ => actions++,
        };

        heard.Shown(BattleBanners.MoveKind, 0);
        heard.Shown(ItemBanners.ItemKind, 0x405d);
        heard.Shown(Situation, 1);

        Assert.Equal(2, actions);
    }

    // #2146: a basic attack's move banner is skill 0 (the 2026-12-17 mine boss fight), told apart from a skill's.
    [Fact]
    public void AMoveBannerOfSkillZeroIsABasicAttack()
    {
        var started = new List<bool>();
        var heard = new BattleBanners(files, announcer, new TextCleaner(TextCleanerRules.None), () => now, () => false)
        {
            ActionStarted = started.Add,
        };

        heard.Shown(BattleBanners.MoveKind, BattleBanners.BasicAttackSkill);
        heard.Shown(BattleBanners.MoveKind, 0x1f);
        heard.Shown(ItemBanners.ItemKind, 0x405d);

        Assert.Equal([true, false, false], started);
    }

    // An item use shows its banner twice (ItemBanners, the 2026-11-22 log): one action, so its hits stay one set.
    [Fact]
    public void TheSameBannerShownAgainSoonIsTheSameAction()
    {
        var actions = 0;
        var heard = new BattleBanners(files, announcer, new TextCleaner(TextCleanerRules.None), () => now, () => false)
        {
            ActionStarted = _ => actions++,
        };

        heard.Shown(ItemBanners.ItemKind, 0x405d);
        now += BattleBanners.RepeatMilliseconds - 1;
        heard.Shown(ItemBanners.ItemKind, 0x405d);
        now += BattleBanners.RepeatMilliseconds;
        heard.Shown(ItemBanners.ItemKind, 0x405d);

        Assert.Equal(2, actions);
    }

    [Fact]
    public void ANameTheModCannotFillIsLeftOut()
    {
        banners.Shown(Situation, 1);

        Assert.Equal(["is testing up!"], Said());
    }

    [Fact]
    public void ANameTagIsLeftOutWhenTheGameTermsCleanerWouldSayValue()
    {
        // The game's cleaner turns <V n> into the stand-in "value"; the banner must drop it first (#739).
        var terms = new GameTerms(files);
        var real = new BattleBanners(
            files, announcer, new TextCleaner(GameTerms.Rules, terms.Placeholder), () => now);

        real.Shown(Situation, 1);

        Assert.Equal(["is testing up!"], Said());
    }

    [Fact]
    public void TheSameBannerShownAgainSoonIsSaidOnce()
    {
        banners.Shown(Situation, 0);
        now += BattleBanners.RepeatMilliseconds - 1;
        Assert.Null(banners.Shown(Situation, 0));
        now += BattleBanners.RepeatMilliseconds;
        banners.Shown(Situation, 0);

        Assert.Equal(["Test attack rose!", "Test attack rose!"], Said());
    }

    [Fact]
    public void AnotherKindOrAnUnknownPositionSaysNothing()
    {
        Assert.Null(banners.Shown(3, 0));
        Assert.Null(banners.Shown(0, 0));
        Assert.Null(banners.Shown(Situation, 3));
        Assert.Null(banners.Shown(Situation, -1));

        Assert.Empty(Said());
    }

    [Fact]
    public void ASituationFileOfAnotherCountOrAnotherFolderSaysNothing()
    {
        // Another count is another build's file, whose positions can't be trusted (finding 4 of the 2026-11-22
        // review); a file of the same name in another folder isn't the situation file.
        const string ThreeMessages = "@A\n{\nOne\n}\n@B\n{\nTwo\n}\n@C\n{\nThree\n}";
        var otherCount = new MessageFilePositions([new(BattleBanners.SituationFile, 2)]);
        otherCount.Observe(new MessageFileCompiled($"EN/{BattleBanners.SituationFile}", 10, ThreeMessages));
        var otherFolder = new MessageFilePositions([new(BattleBanners.SituationFile, 3)]);
        otherFolder.Observe(new MessageFileCompiled("EN/message/event/jyokyo_help_Message.msg", 10, ThreeMessages));
        var clean = new TextCleaner(TextCleanerRules.None);

        Assert.Null(new BattleBanners(otherCount, announcer, clean, () => now).Shown(Situation, 0));
        Assert.Null(new BattleBanners(otherFolder, announcer, clean, () => now).Shown(Situation, 0));
        Assert.Empty(Said());
    }

    [Fact]
    public void TheSituationFileIsPinnedToItsPathAndCountOnTheBuild()
    {
        Assert.Equal(new MessageFileShape("message/system/jyokyo_help_Message.msg", 259), BattleBanners.Steam18330018);
    }

    private BattleBanners Named(bool on = true) => new(files, announcer, new TextCleaner(TextCleanerRules.None), () => now)
    {
        SerialName = serial => serial == 0xa7 ? "Bow Tester" : null,
        NamesOn = () => on,
    };

    [Fact]
    public void ANameSerialInSlot0IsSaidInPlaceOfTheNameTag()
    {
        // #739: the stun banner's <V 0> is the subject's name serial, slot 0 of the message variables.
        Assert.Equal("Bow Tester is testing up!", Named().Shown(Situation, 1, new(0xa7, null)));
    }

    [Fact]
    public void ANameTextInSlot0IsSaidAsItIs()
    {
        Assert.Equal("Will is testing up!", Named().Shown(Situation, 1, new(null, "Will")));
    }

    [Fact]
    public void AnUnknownSerialNoNameOrNamesOffKeepTheLineWithoutTheName()
    {
        Assert.Equal("is testing up!", Named().Shown(Situation, 1, new(0x97, null)));
        now += BattleBanners.RepeatMilliseconds;
        Assert.Equal("is testing up!", Named().Shown(Situation, 1));
        now += BattleBanners.RepeatMilliseconds;
        Assert.Equal("is testing up!", Named(on: false).Shown(Situation, 1, new(0xa7, null)));
    }

    [Fact]
    public void TheSameBannerForAnotherSubjectIsSaidAgainAtOnce()
    {
        var named = Named();
        named.Shown(Situation, 1, new(0xa7, null));
        named.Shown(Situation, 1, new(null, "Will"));
        named.Shown(Situation, 1, new(null, "Will"));

        Assert.Equal(["Bow Tester is testing up!", "Will is testing up!"], Said());
    }

    [Fact]
    public void TheStunSkipBannerIsFoundByItsLabelAndSaidAsTheShortLineForAnEnemy()
    {
        // #772: the label, not the English text, marks the banner; the line replaces the game's long one.
        var stun = new MessageFilePositions([new(BattleBanners.SituationFile, 2)]);
        stun.Observe(new MessageFileCompiled($"EN/{BattleBanners.SituationFile}", 10, """
            @jyokyo_helpText_KIZETSU
            {
            <V 0> cannot move due to Stun!
            <WAIT>
            }

            @jyokyo_helpText_OTHER
            {
            <V 0> cannot move due to Stun!
            <WAIT>
            }
            """));
        var heard = new List<int>();
        var shortened = new BattleBanners(stun, announcer, new TextCleaner(TextCleanerRules.None), () => now)
        {
            StunLine = serial => { heard.Add(serial); return serial == 0xa7 ? "Second enemy is stunned" : null; },
        };

        Assert.Equal("Second enemy is stunned", shortened.Shown(Situation, 0, new(0xa7, null)));
        // A party member, or a name that isn't an enemy's, keeps the game's line; so does any other label.
        now += BattleBanners.RepeatMilliseconds;
        Assert.Equal("cannot move due to Stun!", shortened.Shown(Situation, 0, new(0x97, null)));
        now += BattleBanners.RepeatMilliseconds;
        Assert.Equal("cannot move due to Stun!", shortened.Shown(Situation, 0, new(null, "Will")));
        now += BattleBanners.RepeatMilliseconds;
        Assert.Equal("cannot move due to Stun!", shortened.Shown(Situation, 1, new(0xa7, null)));
        Assert.Equal([0xa7, 0x97], heard);
    }

    // #2145: the stance banner after a row move names no one; the formation line just said who moved where.
    [Fact]
    public void TheStanceBannerIsLeftToARowLineJustSaid()
    {
        var stance = new MessageFilePositions([new(BattleBanners.SituationFile, 2)]);
        stance.Observe(new MessageFileCompiled($"EN/{BattleBanners.SituationFile}", 10, """
            @jyokyo_helpText_TAIRETSU_FRONT
            {
            Test front!
            <WAIT>
            }

            @jyokyo_helpText_ATK_UP
            {
            Test up!
            <WAIT>
            }
            """));
        var rowSaid = true;
        var heard = new BattleBanners(stance, announcer, new TextCleaner(TextCleanerRules.None), () => now)
        {
            RowSaid = () => rowSaid,
        };

        Assert.Null(heard.Shown(Situation, 0));
        Assert.Equal("Test up!", heard.Shown(Situation, 1));
        now += BattleBanners.RepeatMilliseconds;
        rowSaid = false;
        Assert.Equal("Test front!", heard.Shown(Situation, 0));
        Assert.Equal(["Test up!", "Test front!"], Said());
    }

    [Fact]
    public void BannersOffSaysNothing()
    {
        var off = new BattleBanners(files, announcer, new TextCleaner(TextCleanerRules.None), () => now, () => false);

        Assert.Null(off.Shown(Situation, 0));
        Assert.Empty(Said());
    }
}
