using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Messages;

/// <summary>Turning a message serial number into its message (#584): a file's serials are its first serial plus each
/// message's position in it (docs/findings/message-serials-from-file-positions.md). File names and labels follow the
/// game's; the text is made up.</summary>
[Trait("Category", "Unit")]
public sealed class MessageSerialsTests
{
    private const string Menu = "EN/message/system/Test_Menu.msg";

    // A message whose body is a line starting with "@", as the real system file has: it is text, not a label.
    private const string MenuSource = """
        //--------
        @Test_Menu_01
        {
        Pack
        <WAIT>
        }

        @Test_Dummy
        {
        @Test_Dummy
        <WAIT>
        }

        @Test_Menu_02 SEL 0
        {
        Maps<COLOR -1>
        <WAIT>
        }
        """;

    private static MessageSerials Serials(int count = 3) => new([new SerialRange("message/system/Test_Menu.msg", 500, count)]);

    [Fact]
    public void ASerialIsItsFilesFirstSerialPlusTheMessagesPosition()
    {
        var serials = Serials();
        serials.Observe(new MessageFileCompiled(Menu, 6, MenuSource));

        Assert.Equal("Test_Menu_01", serials.FindBySerial(500)?.Label);
        Assert.Equal("Test_Dummy", serials.FindBySerial(501)?.Label);
        Assert.Equal("Test_Menu_02", serials.FindBySerial(502)?.Label);
    }

    // #954: the move banner's skill name is found by its label's hash.
    [Fact]
    public void ALabelsHashFindsItsSerialInItsFileOnly()
    {
        var serials = Serials();
        var hash = MessageLibrary.LabelHash("Test_Menu_02");
        Assert.Null(serials.FindByLabelHash("message/system/Test_Menu.msg", hash));
        serials.Observe(new MessageFileCompiled(Menu, 6, MenuSource));

        Assert.Equal(502, serials.FindByLabelHash("message/system/Test_Menu.msg", hash.ToLowerInvariant()));
        Assert.Null(serials.FindByLabelHash("message/system/Other.msg", hash));
        Assert.Null(serials.FindByLabelHash("message/system/Test_Menu.msg", MessageLibrary.LabelHash("Test_Menu_03")));
    }

    // #625: a learned class's ID is its position in ClassName.msg, so its serial is found by position.
    [Fact]
    public void APositionInAFileGivesItsSerialWithinTheFilesRangeOnly()
    {
        var serials = Serials();

        Assert.Equal(500, serials.SerialAt("message/system/Test_Menu.msg", 0));
        Assert.Equal(502, serials.SerialAt("message/system/TEST_MENU.msg", 2));
        Assert.Null(serials.SerialAt("message/system/Test_Menu.msg", 3));
        Assert.Null(serials.SerialAt("message/system/Test_Menu.msg", -1));
        Assert.Null(serials.SerialAt("message/system/Other.msg", 0));
    }

    [Fact]
    public void ASerialOutsideEveryKnownFileFindsNothing()
    {
        var serials = Serials();
        serials.Observe(new MessageFileCompiled(Menu, 6, MenuSource));

        Assert.Null(serials.FindBySerial(499));
        Assert.Null(serials.FindBySerial(503));
    }

    [Fact]
    public void AFileIsKnownWhateverItsLanguageFolderOrCase()
    {
        var serials = Serials();
        serials.Observe(new MessageFileCompiled("JP/MESSAGE/system/test_menu.msg", 6, MenuSource));

        Assert.Equal("Test_Menu_02", serials.FindBySerial(502)?.Label);
    }

    // The table is pinned to a build: a file with another number of messages has been changed, so its positions can't
    // be trusted and nothing in it is found.
    [Fact]
    public void AFileWithAnotherMessageCountIsNotUsed()
    {
        var serials = Serials(count: 4);
        serials.Observe(new MessageFileCompiled(Menu, 6, MenuSource));

        Assert.Null(serials.FindBySerial(500));
    }

    [Fact]
    public void AFileNotInTheTableIsIgnored()
    {
        var serials = Serials();
        serials.Observe(new MessageFileCompiled("EN/message/system/Other.msg", 7, MenuSource));

        Assert.Null(serials.FindBySerial(500));
    }

    [Fact]
    public void ARecompiledFileReplacesTheOneBefore()
    {
        var serials = Serials();
        serials.Observe(new MessageFileCompiled(Menu, 6, MenuSource));
        serials.Observe(new MessageFileCompiled(Menu, 6, MenuSource.Replace("Pack", "Bag", StringComparison.Ordinal)));

        Assert.Equal("Bag\n<WAIT>", serials.FindBySerial(500)?.Text);
    }

    [Fact]
    public void TheTextIsCleanedOrNullWhenThereIsNone()
    {
        var serials = Serials();
        var cleaner = new TextCleaner(TextCleanerRules.None);
        serials.Observe(new MessageFileCompiled(Menu, 6, MenuSource));

        Assert.Equal("Maps", serials.TextOf(502, cleaner));
        Assert.Null(serials.TextOf(503, cleaner));
    }

    [Fact]
    public void TheLogDescriptionNamesTheLabelAndTheText()
    {
        var serials = Serials();
        serials.Observe(new MessageFileCompiled(Menu, 6, MenuSource));

        Assert.Equal("label=Test_Menu_02 text=\"Maps\"", serials.Describe(502));
        Assert.Equal("label=(unknown)", serials.Describe(9));
    }

    // Both system files, as the range tests at 0x9f4c90 and 0x9f4c60 hold them on build 548ddc95.
    [Fact]
    public void TheBuildsTableHoldsBothSystemFiles()
    {
        Assert.Contains(new SerialRange("message/system/System_Message.msg", 1142, 790), MessageSerials.Steam18330018);
        Assert.Contains(new SerialRange("message/system/System_Message_PC.msg", 11453, 354), MessageSerials.Steam18330018);
    }

    // The item and skill files (#247), as the range tests at 0x9f4a90-0x9f4ac0 hold them on build 548ddc95.
    [Fact]
    public void TheBuildsTableHoldsTheItemAndSkillFiles()
    {
        Assert.Contains(new SerialRange(MessageSerials.ItemNames, 5143, 773), MessageSerials.Steam18330018);
        Assert.Contains(new SerialRange(MessageSerials.ItemDescriptions, 5916, 833), MessageSerials.Steam18330018);
        Assert.Contains(new SerialRange(MessageSerials.SkillNames, 6749, 1086), MessageSerials.Steam18330018);
        Assert.Contains(new SerialRange(MessageSerials.SkillDescriptions, 7835, 1052), MessageSerials.Steam18330018);
    }

    // The follower ability files (#199), as the range tests at 0x9f4ae0 and 0x9f4af0 hold them on build 548ddc95
    // (docs/findings/follower-rank-up-splash-fetches-logged.md).
    [Fact]
    public void TheBuildsTableHoldsTheFollowerAbilityFiles()
    {
        Assert.Contains(new SerialRange(MessageSerials.AbilityNames, 8887, 180), MessageSerials.Steam18330018);
        Assert.Contains(new SerialRange(MessageSerials.AbilityDescriptions, 9067, 175), MessageSerials.Steam18330018);
    }

    // The equipment, character and archetype names (#216, #217, #736), as the range tests at 0x9f4d00, 0x9f4d10,
    // 0x9f4a70 and 0x9f4b50 hold them on build 548ddc95 (docs/findings/equipment-character-archetype-serials-static.md).
    [Fact]
    public void TheBuildsTableHoldsTheEquipmentCharacterAndArchetypeNameFiles()
    {
        Assert.Contains(new SerialRange(MessageSerials.EquipmentNames, 2442, 1205), MessageSerials.Steam18330018);
        Assert.Contains(new SerialRange(MessageSerials.EquipmentDescriptions, 3647, 1206), MessageSerials.Steam18330018);
        Assert.Contains(new SerialRange(MessageSerials.CharacterNames, 0, 122), MessageSerials.Steam18330018);
        Assert.Contains(new SerialRange(MessageSerials.ArchetypeNames, 9441, 18), MessageSerials.Steam18330018);
    }

    // The equipment effect lines (#217), as the range test at 0x9f4a80 holds them on build 548ddc95
    // (docs/findings/equipment-effect-serials.md): the Equipment block's 5047, 5096 and 5126 fall in it.
    [Fact]
    public void TheBuildsTableHoldsTheEquipmentEffectsFile()
    {
        Assert.Contains(new SerialRange(MessageSerials.EquipmentEffects, 4853, 290), MessageSerials.Steam18330018);
    }

    // The class names (#857, #220) and battle commands (#851), from their compiled counts and their neighbours' ranges
    // on build 548ddc95 (docs/findings/class-name-and-battle-item-tab-serials.md).
    [Fact]
    public void TheBuildsTableHoldsTheClassNamesAndBattleCommands()
    {
        Assert.Contains(new SerialRange(MessageSerials.ClassNames, 1082, 60), MessageSerials.Steam18330018);
        Assert.Contains(new SerialRange(MessageSerials.BattleCommandMessages, 1932, 159), MessageSerials.Steam18330018);
    }

    // The quest names and quest texts (#194), as the range tests at 0x9f4b80 and 0x9f4b90 hold them on build 548ddc95
    // (docs/findings/quest-message-serials-static.md).
    [Fact]
    public void TheBuildsTableHoldsTheQuestFiles()
    {
        Assert.Contains(new SerialRange(MessageSerials.QuestNames, 9508, 136), MessageSerials.Steam18330018);
        Assert.Contains(new SerialRange(MessageSerials.QuestTexts, 9644, 457), MessageSerials.Steam18330018);
    }

    // The archetype descriptions (#933), as the range test at 0x9f4be0 holds them on build 548ddc95
    // (docs/findings/archetype-description-serials-static.md).
    [Fact]
    public void TheBuildsTableHoldsTheArchetypeDescriptions() =>
        Assert.Contains(new SerialRange(MessageSerials.ArchetypeHelp, 10196, 60), MessageSerials.Steam18330018);

    [Fact]
    public void TheBuildsTableHoldsTheEnemyNamesFileRightAfterTheCharacterNames() =>
        Assert.Contains(new SerialRange(MessageSerials.EnemyNames, 122, 421), MessageSerials.Steam18330018);

    [Fact]
    public void ASerialIsInAFileByItsRangeEvenBeforeTheFileIsCompiled()
    {
        var serials = Serials();

        Assert.True(serials.InFile(500, "message/system/Test_Menu.msg"));
        Assert.True(serials.InFile(502, "MESSAGE/system/test_menu.msg"));
        Assert.False(serials.InFile(503, "message/system/Test_Menu.msg"));
        Assert.False(serials.InFile(500, "message/system/Other.msg"));
    }
}
