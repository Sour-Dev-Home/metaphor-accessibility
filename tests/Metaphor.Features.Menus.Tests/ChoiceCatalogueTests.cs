using System.Buffers.Binary;
using Metaphor.ChoiceCatalogue;
using Metaphor.Features.Field;
using Metaphor.ScreenCensus;
using Metaphor.ScriptTable;

namespace Metaphor.Features.Menus.Tests;

// Issue #1946: the choice catalogue and its page are checked in as data; these fail when a status no longer matches
// the mod or the page isn't what the catalogue renders, and they pin the readers on made-up inputs, never game files.
public sealed class ChoiceCatalogueTests
{
    private const byte Load = 0x01, DLoad = 0x04, Call = 0x06, PrepCallK = 0x08, Move = 0x0a;
    private const string TalkScreen = "CommonTalkChoice@ope@ui@app";
    private const string YesNoScreen = "YesNoChoiceSample@ope@ui@app";

    private static readonly string Root = RepositoryRoot();

    [Fact]
    public void TheCheckedInCatalogueAndPageMatchTheMod() =>
        Assert.Empty(ChoicePage.Problems(
            File.ReadAllText(Path.Combine(Root, Catalogue.RelativePath)),
            File.ReadAllText(Path.Combine(Root, ChoicePage.RelativePath)),
            ChoiceRoutes.Load(Path.Combine(Root, "src"))));

    [Fact]
    public void AChoiceMessageCountsItsLinesBeforeTheWait()
    {
        const string text = "@A_000\n{\nHello\n<WAIT>\n}\n@A_001 SEL 0\n{\nYes<COLOR -1>\nNo\nLater\n<WAIT>\n}\n";

        var choice = Assert.Single(ChoiceMessages.Scan("event/a.msg", text));

        Assert.Equal(new ChoiceMessage("event/a.msg", "A_001", 3), choice);
    }

    [Fact]
    public void AnOptionThatStartsWithAnAtIsAnOptionNotALabel()
    {
        const string text = "@A_001 SEL 0\r\n{\r\n@A_001\r\n<WAIT>\r\n}\r\n@A_002 SEL\r\n{\r\nOne\r\nTwo\r\n<WAIT>\r\n}\r\n";

        Assert.Equal(new[] { ("A_001", 1), ("A_002", 2) }, ChoiceMessages.Scan("a.msg", text).Select(c => (c.Id, c.Options)));
    }

    [Fact]
    public void AScriptCallReadsConstantsAndTheCallersParameters()
    {
        // f(x): MsgRequestSelect_Ex("P", x, "C"), with DLOAD for two constants in one.
        var function = new SquirrelFunction("f", ["MsgRequestSelect_Ex", "P", "C"],
        [
            Prep(0, 3), new(1, DLoad, 5, 7, 2), new(1, Move, 6, 0, 0), CallAt(3, 4, 4),
        ], Parameters: 2);

        var call = Assert.Single(ScriptChoiceSites.Calls(function));

        Assert.Equal("MsgRequestSelect_Ex", call.Name);
        Assert.Equal(new object?[] { "P", 1, "C" }, call.Arguments);
    }

    [Fact]
    public void ADirectCallAWrapperAndAConfirmAreSites()
    {
        var wrapper = new SquirrelFunction("SEL_MSG", ["MsgRequestSelect", "Prompt"],
            [Prep(0, 3), new(1, Load, 5, 0, 0), new(1, Move, 6, 0, 0), CallAt(3, 4, 3)], Parameters: 2);
        var direct = new SquirrelFunction("a", ["MsgRequestSelect", "P", "X_SEL"],
            [Prep(0, 3), new(1, Load, 5, 0, 0), new(2, Load, 6, 0, 0), CallAt(3, 4, 3)]);
        var viaWrapper = new SquirrelFunction("b", ["SEL_MSG", "Y_SEL"], [Prep(0, 3), new(1, Load, 5, 0, 0), CallAt(3, 4, 2)]);
        var confirm = new SquirrelFunction("c", ["MsgSystemConfirm", "Question"], [Prep(0, 3), new(1, Load, 5, 0, 0), CallAt(3, 4, 2)]);
        var held = new SquirrelFunction("d", ["Z_SEL"], []);

        var found = ScriptChoiceSites.Find(
            [("lib.cnut", [wrapper]), ("x.cnut", [direct, viaWrapper]), ("y.cnut", [confirm, held])],
            new HashSet<string>(["X_SEL", "Y_SEL", "Z_SEL", ScriptChoiceSites.YesNo], StringComparer.Ordinal));

        Assert.Equal(new ScriptSite("MsgRequestSelect", null, 1, "x.cnut"), Assert.Single(found.Sites["X_SEL"]));
        Assert.Equal(new ScriptSite("MsgRequestSelect", "SEL_MSG", 1, "x.cnut"), Assert.Single(found.Sites["Y_SEL"]));
        Assert.Equal(new ScriptSite("MsgSystemConfirm", null, 1, "y.cnut"), Assert.Single(found.Sites[ScriptChoiceSites.YesNo]));
        Assert.False(found.Sites.ContainsKey("Z_SEL"));
        Assert.Equal(1, found.Constants["Z_SEL"]);
    }

    [Fact]
    public void ATailCallWithADoubleMoveReadsBothParametersAndAComputedArgumentIsUnknown()
    {
        // f(a, b): return MsgRequestSelect(a, b), then MsgRequestSelect("P", <a call's result>).
        var function = new SquirrelFunction("f", ["MsgRequestSelect", "P"],
        [
            Prep(0, 3), new(1, 0x1b, 5, 6, 2), new(3, 0x05, 3, 4, 3),
            Prep(0, 3), new(1, Load, 5, 0, 0), new(0, 0x0b, 6, 0, 0), CallAt(3, 4, 3),
        ], Parameters: 3);

        var calls = ScriptChoiceSites.Calls(function);

        Assert.Equal(new object?[] { 1, 2 }, calls[0].Arguments);
        Assert.Equal(new object?[] { "P", null }, calls[1].Arguments);
    }

    [Fact]
    public void AWrapperOfAWrapperIsFollowed()
    {
        var inner = new SquirrelFunction("SEL_MSG", ["MsgRequestSelect", "P"],
            [Prep(0, 3), new(1, Load, 5, 0, 0), new(1, Move, 6, 0, 0), CallAt(3, 4, 3)], Parameters: 2);
        var outer = new SquirrelFunction("SEL_TWICE", ["SEL_MSG"], [Prep(0, 3), new(1, Move, 5, 0, 0), CallAt(3, 4, 2)], Parameters: 2);
        var caller = new SquirrelFunction("c", ["SEL_TWICE", "X_SEL"], [Prep(0, 3), new(1, Load, 5, 0, 0), CallAt(3, 4, 2)]);

        var found = ScriptChoiceSites.Find([("a.cnut", [caller]), ("lib.cnut", [inner, outer])],
            new HashSet<string>(["X_SEL"], StringComparer.Ordinal));

        Assert.Equal(new ScriptSite("MsgRequestSelect", "SEL_TWICE", 1, "a.cnut"), Assert.Single(found.Sites["X_SEL"]));
        Assert.False(found.Constants.ContainsKey("X_SEL"));
    }

    [Fact]
    public void AChoiceCommandWithShortDataIsUnreadable()
    {
        var evt = Evt((0x3b, 2, 3));
        BinaryPrimitives.WriteInt32LittleEndian(evt.AsSpan(0x100 + 0x1c), 8);

        Assert.Null(EvtTimeline.ChoiceLines(evt));
    }

    [Fact]
    public void ACatalogueThatDoesNotReadIsAProblem() =>
        Assert.StartsWith("the catalogue isn't one this reads", Assert.Single(ChoicePage.Problems("{", "", Routes(true))),
            StringComparison.Ordinal);

    [Fact]
    public void AnUnreadableLabelNamesNoChoiceButStillPairsItsWindow()
    {
        var seen = new Dictionary<string, HashSet<ChoiceRoute>>(StringComparer.Ordinal);

        SessionChoices.Read(
        [
            "10 ms select kind=0 first=(unreadable) second=\"S1\"",
            "10 ms select-window kind=0 prompt=(unreadable) choice=\"S1\"",
        ], seen);

        Assert.Equal(new[] { ChoiceRoute.ScriptSelect }, seen["S1"]);
    }

    [Fact]
    public void OnlyADeclaredClassCountsAsAFeature()
    {
        var source = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(Path.Combine(source.FullName, "a.cs"),
                "// DialogueChoices was here\npublic sealed class SelectWindowChoices\n{\n}\n");

            var routes = ChoiceRoutes.Load(source.FullName);

            Assert.False(routes.Speaks(ChoiceRoute.ScriptSelect));
            Assert.Equal(ChoiceStatus.Unvoiced, routes.Status([ChoiceRoute.ScriptSelect]));
        }
        finally
        {
            source.Delete(recursive: true);
        }
    }

    [Fact]
    public void CallsForAChoiceByNumberAreCountedOnceThroughTheirWrapper()
    {
        var wrapper = new SquirrelFunction("SEL_MSG_ID", ["MsgRequestSelectID"],
            [Prep(0, 3), new(1, Move, 5, 0, 0), CallAt(3, 4, 2)], Parameters: 2);
        var caller = new SquirrelFunction("talk", ["SEL_MSG_ID"], [Prep(0, 3), new(7, 2, 5, 0, 0), CallAt(3, 4, 2)]);

        var found = ScriptChoiceSites.Find([("s.cnut", [wrapper, caller])], new HashSet<string>(StringComparer.Ordinal));

        Assert.Equal(1, found.SelectByIdCalls);
        Assert.Equal(["s.cnut"], found.SelectByIdScripts);
    }

    // #1952: the calls by number are spoken once the mod declares the feature that resolves them.
    [Theory]
    [InlineData(0, true, ChoiceStatus.Unknown)]
    [InlineData(4, true, ChoiceStatus.Voiced)]
    [InlineData(4, false, ChoiceStatus.Unvoiced)]
    public void TheCallsByNumberAreVoicedWhenTheModResolvesThem(int calls, bool declared, ChoiceStatus status)
    {
        var classes = new HashSet<string>(StringComparer.Ordinal) { "DialogueChoices" };
        if (declared)
        {
            classes.Add(ChoiceRoutes.ByNumberFeature);
        }
        var routes = new ChoiceRoutes(classes, Screens(true));
        var catalogue = new Catalogue(1946, new string('c', 64), "EN", null, calls, 0, [], ["x.cnut"]);

        Assert.Equal(status, catalogue.WithStatuses(routes).SelectByIdStatus);
    }

    [Fact]
    public void ACallsByNumberStatusTheModNoLongerGivesIsAProblem()
    {
        var voiced = Routes(true);
        var gone = new ChoiceRoutes(new HashSet<string>(StringComparer.Ordinal) { "DialogueChoices" }, Screens(true));
        var catalogue = new Catalogue(1946, new string('d', 64), "EN", null, 4, 0, [], ["x.cnut"]).WithStatuses(voiced);
        var page = ChoicePage.Render(catalogue, voiced);

        Assert.Contains("- Calls: 4.", page, StringComparison.Ordinal);
        Assert.Contains("- Script: `x.cnut`", page, StringComparison.Ordinal);
        Assert.Contains("- Status: Voiced", page, StringComparison.Ordinal);
        Assert.Empty(ChoicePage.Problems(catalogue.Write(), page, voiced));
        Assert.StartsWith("the calls by number are Voiced in the catalogue but Unvoiced in the mod",
            ChoicePage.Problems(catalogue.Write(), page, gone)[0], StringComparison.Ordinal);
    }

    [Fact]
    public void AnEventMessageWithTheChoiceBitNamesItsPromptAndChoice()
    {
        var evt = Evt((0x19, 1, 0), (0x3b, 2, 3), (0x239, 3, 0));

        Assert.Equal(new[] { (2, 3) }, EvtTimeline.ChoiceLines(evt));
    }

    [Fact]
    public void AnEventLineNoFileDeclaresMatchesItsSceneVariants()
    {
        var variants = ChoiceCatalogueCommand.EventVariants(["MES_d01_001_000_000_003", "MES_d01_001_000_001_003", "MES_e01_001_001_003"]);

        Assert.Equal("MES_d01_001_000_000_003 MES_d01_001_000_001_003", string.Join(' ', variants["MES_d01_001_000_003"]));
    }

    [Fact]
    public void ASessionNamesEachChoicesRoute()
    {
        var seen = new Dictionary<string, HashSet<ChoiceRoute>>(StringComparer.Ordinal);

        SessionChoices.Read(
        [
            "10 ms select kind=0 first=\"P1\" second=\"S1\"",
            "10 ms select-window kind=0 prompt=\"P1\" choice=\"S1\"",
            "20 ms select-window kind=0 prompt=\"P2\" choice=\"E1\"",
            "30 ms select-window kind=1 prompt=\"Q\" choice=\"System_Choice_YESNO\"",
            "40 ms select-window kind=2 prompt=\"Q\" choice=\"O1\"",
        ], seen);

        Assert.Equal(new[] { ChoiceRoute.ScriptSelect }, seen["S1"]);
        Assert.Equal(new[] { ChoiceRoute.ReplyWindow }, seen["E1"]);
        Assert.Equal(new[] { ChoiceRoute.YesNo }, seen[ScriptChoiceSites.YesNo]);
        Assert.Equal(new[] { ChoiceRoute.OtherWindow }, seen["O1"]);
    }

    [Theory]
    [InlineData(new ChoiceRoute[0], true, ChoiceStatus.Unknown)]
    [InlineData(new[] { ChoiceRoute.ReplyWindow }, true, ChoiceStatus.Voiced)]
    [InlineData(new[] { ChoiceRoute.OtherWindow }, true, ChoiceStatus.Unvoiced)]
    [InlineData(new[] { ChoiceRoute.ReplyWindow }, false, ChoiceStatus.Unvoiced)]
    [InlineData(new[] { ChoiceRoute.ScriptSelect }, false, ChoiceStatus.Voiced)]
    public void AChoicesStatusFollowsTheFeaturesAndTheCensus(ChoiceRoute[] taken, bool talkScreenVoiced, ChoiceStatus status) =>
        Assert.Equal(status, Routes(talkScreenVoiced).Status(taken));

    [Fact]
    public void ARouteWhoseFeatureIsGoneIsNotSpoken()
    {
        var routes = new ChoiceRoutes(new HashSet<string>(StringComparer.Ordinal), Screens(true));

        Assert.Equal(ChoiceStatus.Unvoiced, routes.Status([ChoiceRoute.ScriptSelect]));
    }

    [Fact]
    public void AStatusTheModNoLongerGivesAndAStalePageAreProblems()
    {
        var catalogue = new Catalogue(1946, new string('a', 64), "EN", null, 0, 0,
            [new Choice("E1", "event/e.msg", 2, [], ["e01"], 0, [], 0, ChoiceStatus.Voiced)]);
        var page = ChoicePage.Render(catalogue, Routes(true));

        Assert.Empty(ChoicePage.Problems(catalogue.Write(), page, Routes(true)));
        var problems = ChoicePage.Problems(catalogue.Write(), page, Routes(false));

        Assert.Equal(2, problems.Count);
        Assert.StartsWith("E1 is Voiced in the catalogue but Unvoiced in the mod", problems[0], StringComparison.Ordinal);
        Assert.StartsWith("the page isn't what", problems[1], StringComparison.Ordinal);
    }

    [Fact]
    public void TheCatalogueReadsBackWhatItWrote()
    {
        var catalogue = new Catalogue(1946, new string('b', 64), "EN", 3, 4, 5,
        [
            new Choice("A", "a.msg", 2, [new ScriptSite("MsgRequestSelect", "SEL_MSG", 2, "x.cnut")], [], 1,
                [ChoiceRoute.ScriptSelect], 1, ChoiceStatus.Voiced),
            new Choice("B", "b.msg", 3, [], [], 0, [], 0, ChoiceStatus.Unknown),
        ], ["x.cnut"], ChoiceStatus.Voiced);

        var read = Catalogue.Read(catalogue.Write())!;

        Assert.Equal(catalogue.Write(), read.Write());
        Assert.Equal("SEL_MSG", read.Choices[0].Scripts[0].Via);
        Assert.Equal(ChoiceStatus.Voiced, read.SelectByIdStatus);
    }

    private static ChoiceRoutes Routes(bool talkScreenVoiced) =>
        new(new HashSet<string>(["DialogueChoices", "SelectWindowChoices", "YesNoDialogFocus", ChoiceRoutes.ByNumberFeature],
                StringComparer.Ordinal),
            Screens(talkScreenVoiced));

    private static ModScreens Screens(bool talkScreenVoiced)
    {
        var voiced = new Dictionary<string, string>(StringComparer.Ordinal) { [YesNoScreen] = "YesNo.Screen" };
        if (talkScreenVoiced)
        {
            voiced[TalkScreen] = "Talk.Screen";
        }
        return new ModScreens(voiced, new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal));
    }

    // The closure in register 3, looked up by constant `name`; `this` and the arguments from register 4.
    private static SquirrelInstruction Prep(int name, byte target) => new(name, PrepCallK, target, 0, 4);

    private static SquirrelInstruction CallAt(byte closure, byte from, byte count) => new(closure, Call, 3, from, count);

    // A made-up EVT: the header fields the reader uses, then 0x70-byte Msg_ commands, each with its own data: the flag
    // word, the line index and the choice's line index.
    private static byte[] Evt(params (int Flags, int Line, int Choice)[] messages)
    {
        const int CommandsAt = 0x100, CommandSize = 0x70, DataSize = 0x30;
        var dataAt = CommandsAt + messages.Length * CommandSize;
        var bytes = new byte[dataAt + messages.Length * DataSize];
        "EVT\0"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x40), messages.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x44), CommandsAt);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x48), CommandSize);
        for (var i = 0; i < messages.Length; i++)
        {
            var at = CommandsAt + i * CommandSize;
            var data = dataAt + i * DataSize;
            "Msg_"u8.CopyTo(bytes.AsSpan(at));
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at + 0x18), data);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at + 0x1c), DataSize);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(data), messages[i].Flags);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(data + 0x04), (ushort)messages[i].Line);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(data + 0x08), (ushort)messages[i].Choice);
        }
        return bytes;
    }

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
            {
                return folder.FullName;
            }
        }
        throw new InvalidOperationException("no repository root above the test output");
    }
}
