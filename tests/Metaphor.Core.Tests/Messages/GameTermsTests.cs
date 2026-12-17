using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Messages;

/// <summary>Game-term and icon tags (#108, #109) under #83's rule: a found value replaces the tag, a missing one says a
/// stand-in for its kind and is reported. Which file and position a tag's number names is
/// docs/findings/placeholder-tags-name-file-positions.md. File names follow the game's; the text is made up.</summary>
[Trait("Category", "Unit")]
public sealed class GameTermsTests
{
    private const string SkillFile = "EN/message/system/Skill_Message_1.msg";
    private const string ConditionFile = "EN/message/system/BadStatus_Message_1.msg";

    private const string Skills = """
        @SkillName_blank
        {
        blank
        <WAIT>
        }

        @SkillName_Fire_01
        {
        Ember<COLOR -1>
        <WAIT>
        }
        """;

    private const string Conditions = """
        @BadStatus_Name_01
        {
        Soot
        <WAIT>
        }
        """;

    private static readonly IReadOnlyList<MessageFileShape> Shapes =
    [
        new("message/system/Skill_Message_1.msg", 2),
        new("message/system/BadStatus_Message_1.msg", 1),
    ];

    private static (TextCleaner Cleaner, List<string> Missing) Cleaner(bool compiled = true)
    {
        var files = new MessageFilePositions(Shapes);
        if (compiled)
        {
            files.Observe(new MessageFileCompiled(SkillFile, 17, Skills));
            files.Observe(new MessageFileCompiled(ConditionFile, 21, Conditions));
        }
        var missing = new List<string>();
        var terms = new GameTerms(files, (tag, args) => missing.Add($"{tag} {args}"));
        return (new TextCleaner(GameTerms.Rules, terms.Placeholder), missing);
    }

    [Fact]
    public void ASkillNameTagSaysTheSkillAtThatPositionOfTheSkillFile()
    {
        var (cleaner, missing) = Cleaner();

        Assert.Equal("Required Skill: Ember", cleaner.Clean("Required Skill: <COLOR 4><SKILL 1 2><COLOR -1>"));
        Assert.Empty(missing);
    }

    [Fact]
    public void AConditionTagSaysTheConditionAtThatPosition()
    {
        var (cleaner, _) = Cleaner();

        Assert.Equal("Soot: HP falls.", cleaner.Clean("<CONDITION 0 2>: HP falls."));
    }

    [Fact]
    public void AnIconFormSaysNothingSinceTheScreenWritesItsWordAfterIt()
    {
        var (cleaner, missing) = Cleaner();

        Assert.Equal("[ Strike]", cleaner.Clean("[<SKILL 1 1> Strike]"));
        Assert.Equal("Lip Rouge", cleaner.Clean("<ITEM 16497 1>Lip Rouge"));
        Assert.Empty(missing);
    }

    [Theory]
    [InlineData("Got <ITEM 20637 2> x1", "Got item x1", "ITEM 20637 2")]
    [InlineData("the <CLASS 27 2> Archetype", "the Archetype", "CLASS 27 2")]
    [InlineData("Now weak to <ATTRIBUTE 65534 2>!", "Now weak to attribute!", "ATTRIBUTE 65534 2")]
    [InlineData("an action in <V 0>. Overwrite?", "an action in something. Overwrite?", "V 0")]
    [InlineData("Press <PAD_ICON 13> to attack", "Press button to attack", "PAD_ICON 13")]
    [InlineData("<FOLLOWER_ICON 1>", "follower", "FOLLOWER_ICON 1")]
    [InlineData("<MONEY_ICON>500", "money 500", "MONEY_ICON ")]
    [InlineData("<WEATHER_ICON 9>", "weather", "WEATHER_ICON 9")]
    public void AnUnknownValueSaysItsKindAndIsReported(string text, string spoken, string reported)
    {
        var (cleaner, missing) = Cleaner();

        Assert.Equal(spoken, cleaner.Clean(text));
        Assert.Equal([reported], missing);
    }

    // #1974, by ear 2026-12-15: "value MAG is required to channel the class" and "The class Archetype has awakened!" A
    // value that can't be read leaves a sentence, with neither word.
    [Theory]
    [InlineData("<COLOR 1><V 1> MAG<COLOR -1> is needed for the <COLOR 4><CLASS 65535 0><COLOR -1>. Yes?",
        "some MAG is needed for the Archetype. Yes?")]
    [InlineData("The <COLOR 4><CLASS 65535 0><COLOR -1> Archetype woke!", "The Archetype woke!")]
    [InlineData("The <CLASS 65535 0>. Mine.", "The Archetype. Mine.")]
    [InlineData("Back to the <V 0> inn...", "Back to the inn...")]
    [InlineData("Find another <V 0>, making 12.", "Find another, making 12.")]
    [InlineData("You have <V 0>. Buy?", "You have some. Buy?")]
    [InlineData("Bring me <V 0> more", "Bring me some more")]
    [InlineData("Proceed with <V 0>?", "Proceed with something?")]
    [InlineData("actions in <V 0> and <V 1>. Overwrite?", "actions in something and something. Overwrite?")]
    public void AnUnreadValueOrArchetypeLeavesASentence(string text, string spoken)
    {
        var (cleaner, missing) = Cleaner();

        Assert.Equal(spoken, cleaner.Clean(text));
        Assert.NotEmpty(missing);
    }

    // #108, 2026-12-01c, by ear: "include the shop Weapon Shop, shop Armour Shop, ..." The facility's name says it.
    [Theory]
    [InlineData("include the <SHOP_ICON 1>Weapon Shop, <SHOP_ICON 2>Armour Shop", "include the Weapon Shop, Armour Shop")]
    [InlineData("<SHOP_ICON 2>Weapons", "Weapons")]
    [InlineData("the <SHOP_ICON 3> General Store", "the General Store")]
    public void AShopIconSaysNothingAndLeavesNoDoubledSpace(string text, string spoken)
    {
        var (cleaner, _) = Cleaner();

        Assert.Equal(spoken, cleaner.Clean(text));
    }

    // #108, 2026-12-01d, by ear: a choice said "Let's go in. icon, 1 of 2". The choice marker sits beside the choice's
    // own text, which already says everything, so it says nothing and is not reported.
    [Theory]
    [InlineData("Let's go in.<SELECT_ICON 2>", "Let's go in.")]
    [InlineData("Let's go in. <SELECT_ICON 2>", "Let's go in.")]
    [InlineData("<SELECT_ICON 2> Let's go in.", "Let's go in.")]
    [InlineData("<SELECT_ICON 3>", "")]
    public void ASelectIconSaysNothingAndLeavesNoStrayPunctuation(string text, string spoken)
    {
        var (cleaner, missing) = Cleaner();

        Assert.Equal(spoken, cleaner.Clean(text));
        Assert.Empty(missing);
    }

    // The master-bonus and level-up lines (#108, 2026-12-01 session): which slot holds the amount isn't settled, so
    // the line is said without it rather than "increased by value".
    [Theory]
    [InlineData("<COLOR 0>Max HP<COLOR -1> increased by <V 1>!", "Max HP increased!")]
    [InlineData("<COLOR 0>Luck<COLOR -1> increased by <V 4>!", "Luck increased!")]
    [InlineData("Your Royal Virtue of Courage increased by <V 0>!", "Your Royal Virtue of Courage increased!")]
    public void AnAmountWhoseSourceIsUnknownIsLeftOut(string text, string spoken)
    {
        var (cleaner, missing) = Cleaner();

        Assert.Equal(spoken, cleaner.Clean(text));
        Assert.Empty(missing);
    }

    [Fact]
    public void EachUnmappedIconOrTagGoesToTheUnknownListOnceASession()
    {
        var unknown = new List<string>();
        var files = new MessageFilePositions(Shapes);
        var terms = new GameTerms(files, unknowns: new UnknownValues(unknown.Add));
        var cleaner = new TextCleaner(GameTerms.Rules, terms.Placeholder);

        cleaner.Clean("Press <PAD_ICON 80> or <PAD_ICON 80>, then <PAD_ICON 81> for <ITEM 20637 2>");
        cleaner.Clean("<PAD_ICON 80> again");

        Assert.Equal(["icon PAD_ICON 80", "icon PAD_ICON 81", "tag ITEM 20637 2"], unknown);
    }

    [Theory]
    [InlineData("<SKILL 2 2>", "skill")]
    [InlineData("<SKILL 1 0>", "skill")]
    [InlineData("<SKILL x 2>", "skill")]
    [InlineData("<CONDITION 5 2>", "condition")]
    public void ASkillOrConditionOutsideItsFileOrInAnotherFormSaysItsKind(string text, string spoken)
    {
        var (cleaner, missing) = Cleaner();

        Assert.Equal(spoken, cleaner.Clean(text));
        Assert.Single(missing);
    }

    [Fact]
    public void BeforeItsFileCompilesASkillSaysItsKind()
    {
        var (cleaner, _) = Cleaner(compiled: false);

        Assert.Equal("skill", cleaner.Clean("<SKILL 1 2>"));
    }

    [Fact]
    public void AFileWithAnotherCountIsNotTrusted()
    {
        var files = new MessageFilePositions(Shapes);
        files.Observe(new MessageFileCompiled(ConditionFile, 21, Conditions + "\n" + Conditions));

        Assert.Null(files.Find("message/system/BadStatus_Message_1.msg", 0));
    }

    [Fact]
    public void WithNoReportAMissingValueStillSaysItsKind()
    {
        var terms = new GameTerms(new MessageFilePositions(Shapes));

        Assert.Equal("item", new TextCleaner(GameTerms.Rules, terms.Placeholder).Clean("<ITEM 1 2>"));
    }

    // docs/raw-sources/pad-icon-buttons-by-ear-2026-11-22.md: 6 LT, 7 RT, 12 B on an Xbox-glyph controller.
    [Theory]
    [InlineData("Hold <PAD_ICON 7> to dash", "Hold RT to dash")]
    [InlineData("Press <PAD_ICON 12> to dodge", "Press B to dodge")]
    [InlineData("<PAD_ICON 6>Fae Sight", "LT Fae Sight")]
    // docs/raw-sources/button-defaults-by-ear-2026-11-30.md: 9 RB, 10 Y in the first town's tutorial.
    [InlineData("Press <PAD_ICON 9> to open the local map", "Press RB to open the local map")]
    [InlineData("try pressing <PAD_ICON 10>", "try pressing Y")]
    // docs/raw-sources/pad-icon-buttons-by-ear-2026-12-01c.md: the rest of the by-ear pins, default bindings.
    [InlineData("restart by pressing <PAD_ICON 0>.", "restart by pressing L3 .")]
    [InlineData("press <PAD_ICON 1> to auto-battle", "press R3 to auto-battle")]
    [InlineData("press <PAD_ICON 2> to recover", "press D-pad up to recover")]
    [InlineData("menu with <PAD_ICON 5> or", "menu with D-pad left or")]
    [InlineData("If you press <PAD_ICON 8> when", "If you press LB when")]
    [InlineData("press <PAD_ICON 13> to attack", "press X to attack")]
    [InlineData("use <PAD_ICON 14> to see", "use View to see")]
    public void OnAControllerAPinnedButtonIconSaysTheButtonTheScreenDraws(string text, string spoken)
    {
        var missing = new List<string>();
        var terms = new GameTerms(
            new MessageFilePositions(Shapes), (tag, args) => missing.Add($"{tag} {args}"), buttons: () => InputDevice.Controller);

        Assert.Equal(spoken, new TextCleaner(GameTerms.Rules, terms.Placeholder).Clean(text));
        Assert.Empty(missing);
    }

    // #2134: the Menu button's icon labels the "Main Menu" after it, so saying both doubled the word.
    [Theory]
    [InlineData("Some functions of the <PAD_ICON 15> Main Menu are", "Some functions of the Main Menu are")]
    [InlineData("in the <PAD_ICON 15> Main Menu", "in the Main Menu")]
    [InlineData("open the <PAD_ICON 15> to", "open the Menu to")]
    [InlineData("Press <PAD_ICON 15> to open Menu", "Press Menu to open Menu")]
    [InlineData("use <PAD_ICON 14> to see the View", "use View to see the View")]
    public void AButtonIconThatTheNextWordsNameIsSaidOnce(string text, string spoken)
    {
        var terms = new GameTerms(new MessageFilePositions(Shapes), buttons: () => InputDevice.Controller);

        Assert.Equal(spoken, new TextCleaner(GameTerms.Rules, terms.Placeholder).Clean(text));
    }

    [Theory]
    [InlineData(true, "If you press RB")]
    [InlineData(false, "If you press LB")]
    public void AButtonIconSaysTheButtonNowBoundToItsAction(bool readable, string spoken)
    {
        // Lock On (input action 48, default LB) rebound to RB, by ear 2026-12-01d (#1229).
        IReadOnlyDictionary<int, ActionBinding>? live = readable
            ? new Dictionary<int, ActionBinding> { [48] = new(0x0800, 0, 0), [9] = new(0x0400, 0, 0) }
            : null;
        var terms = new GameTerms(
            new MessageFilePositions(Shapes), buttons: () => InputDevice.Controller, bindings: () => live);

        Assert.Equal(spoken, new TextCleaner(GameTerms.Rules, terms.Placeholder).Clean("If you press <PAD_ICON 8>"));
    }

    [Fact]
    public void EveryButtonIconIsHandedToTheProbePinnedOrNot()
    {
        var icons = new List<string>();
        var terms = new GameTerms(
            new MessageFilePositions(Shapes), buttons: () => InputDevice.Controller, padIcon: icons.Add);

        new TextCleaner(GameTerms.Rules, terms.Placeholder).Clean("Press <PAD_ICON 9>, then <PAD_ICON 13> and <V 0>");

        Assert.Equal(["9", "13"], icons);
    }

    [Fact]
    public void OnAControllerAnUnpinnedButtonIconStillSaysButtonAndIsReported()
    {
        var missing = new List<string>();
        var terms = new GameTerms(
            new MessageFilePositions(Shapes), (tag, args) => missing.Add($"{tag} {args}"), buttons: () => InputDevice.Controller);

        Assert.Equal("Press button to attack", new TextCleaner(GameTerms.Rules, terms.Placeholder).Clean("Press <PAD_ICON 3> to attack"));
        Assert.Equal(["PAD_ICON 3"], missing);
    }

    [Fact]
    public void OnTheKeyboardAButtonIconSaysKeySinceTheKeyIsThePlayersBinding()
    {
        var missing = new List<string>();
        var terms = new GameTerms(
            new MessageFilePositions(Shapes), (tag, args) => missing.Add($"{tag} {args}"), buttons: () => InputDevice.Keyboard);

        Assert.Equal("Press key to dodge", new TextCleaner(GameTerms.Rules, terms.Placeholder).Clean("Press <PAD_ICON 12> to dodge"));
        Assert.Equal(["PAD_ICON 12"], missing);
    }

    [Fact]
    public void WithButtonNamesOffAButtonIconSaysButtonAsBefore()
    {
        var terms = new GameTerms(new MessageFilePositions(Shapes), buttons: () => null);

        Assert.Equal("Hold button to dash", new TextCleaner(GameTerms.Rules, terms.Placeholder).Clean("Hold <PAD_ICON 7> to dash"));
    }

    // More term names (#108, #83): docs/findings/placeholder-tags-name-file-positions.md pins a class tag's number as
    // its place in ClassName.msg counted from 1, an enemy's as its place in EnemyName.msg and a virtue's as its place
    // in PcParam_Message.msg. The text is made up.
    private const string Classes = """
        @ClassName_01_01
        {
        Wanderer
        <WAIT>
        }

        @ClassName_01_02
        {
        Far Wanderer
        <WAIT>
        }
        """;

    private const string Enemies = """
        @EnemyName_A
        {
        Mudling
        <WAIT>
        }

        @EnemyName_B
        {
        Ashwing
        <WAIT>
        }
        """;

    private const string Virtues = """
        @PcParam_01
        {
        Grit
        <WAIT>
        }

        @PcParam_01_Lv01
        {
        Timid
        <WAIT>
        }
        """;

    private static readonly IReadOnlyList<MessageFileShape> MoreShapes =
    [
        .. Shapes,
        new("message/ClassName.msg", 2),
        new("message/EnemyName.msg", 2),
        new("message/system/PcParam_Message.msg", 2),
    ];

    private static (TextCleaner Cleaner, List<string> Missing) MoreCleaner(bool moreTerms)
    {
        var files = new MessageFilePositions(MoreShapes);
        files.Observe(new MessageFileCompiled("EN/message/ClassName.msg", 5, Classes));
        files.Observe(new MessageFileCompiled("EN/message/EnemyName.msg", 3, Enemies));
        files.Observe(new MessageFileCompiled("EN/message/system/PcParam_Message.msg", 11, Virtues));
        var missing = new List<string>();
        var terms = new GameTerms(files, (tag, args) => missing.Add($"{tag} {args}"), moreTerms: () => moreTerms);
        return (new TextCleaner(GameTerms.Rules, terms.Placeholder), missing);
    }

    [Theory]
    [InlineData("the <CLASS 1 2> Archetype", "the Wanderer Archetype")]
    [InlineData("the <CLASS 2 2> Archetype", "the Far Wanderer Archetype")]
    [InlineData("slay the <ENEMY_NAME 1> at dawn", "slay the Ashwing at dawn")]
    [InlineData("Your Royal Virtue of <CHAR_PARAM 0 2> increased", "Your Royal Virtue of Grit increased")]
    [InlineData("Increases <CHAR_PARAM 0 0>", "Increases Grit")]
    public void WithMoreTermNamesOnAClassEnemyOrVirtueTagSaysItsName(string text, string spoken)
    {
        var (cleaner, missing) = MoreCleaner(moreTerms: true);

        Assert.Equal(spoken, cleaner.Clean(text));
        Assert.Empty(missing);
    }

    [Theory]
    [InlineData("the <CLASS 0 2> Archetype", "the Archetype", "CLASS 0 2")]
    [InlineData("the <CLASS 3 2> Archetype", "the Archetype", "CLASS 3 2")]
    [InlineData("channel the <CLASS 65535 0>", "channel the Archetype", "CLASS 65535 0")]
    [InlineData("slay the <ENEMY_NAME 9>", "slay the enemy", "ENEMY_NAME 9")]
    [InlineData("my <CHAR_PARAM 5 2>", "my virtue", "CHAR_PARAM 5 2")]
    [InlineData("my <CHAR_PARAM 0 1>", "my virtue", "CHAR_PARAM 0 1")]
    [InlineData("were <CHAR_PARAM_LEVEL 4 3>...", "were virtue level...", "CHAR_PARAM_LEVEL 4 3")]
    public void WithMoreTermNamesOnAnUnknownOneSaysItsKindAndIsReported(string text, string spoken, string reported)
    {
        var (cleaner, missing) = MoreCleaner(moreTerms: true);

        Assert.Equal(spoken, cleaner.Clean(text));
        Assert.Equal([reported], missing);
    }

    [Theory]
    [InlineData("the <CLASS 1 2> Archetype", "the Archetype")]
    [InlineData("slay the <ENEMY_NAME 1> at dawn", "slay the at dawn")]
    [InlineData("Virtue of <CHAR_PARAM 0 2> increased", "Virtue of increased")]
    public void WithMoreTermNamesOffTheTagsSpeakAsBefore(string text, string spoken)
    {
        var (cleaner, _) = MoreCleaner(moreTerms: false);

        Assert.Equal(spoken, cleaner.Clean(text));
    }

    [Fact]
    public void TheMoreTermFilesAreKeptAtTheirCountsOnThisBuild()
    {
        Assert.Contains(new MessageFileShape("message/ClassName.msg", 60), GameTerms.Steam18330018);
        Assert.Contains(new MessageFileShape("message/EnemyName.msg", 421), GameTerms.Steam18330018);
        Assert.Contains(new MessageFileShape("message/system/PcParam_Message.msg", 40), GameTerms.Steam18330018);
    }

    [Fact]
    public void TheRulesCombineWithTheNameTags()
    {
        var rules = GameNames.Rules.With(GameTerms.Rules);

        Assert.Equal("character-name", rules.Placeholders["CHAR_NAME"]);
        Assert.Equal(GameTerms.Rules.Placeholders["ITEM"], rules.Placeholders["ITEM"]);
    }
}
