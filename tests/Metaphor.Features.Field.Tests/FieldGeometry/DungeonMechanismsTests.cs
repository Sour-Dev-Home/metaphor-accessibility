using System.Text.Json;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>Dungeon mechanisms (#2192, docs/findings/dungeon-mechanisms-static.md): calls with constant arguments, the
/// kinds the shared helpers give, what a mechanism waits for and changes, lifts' stops, flags' setters, the JSON and
/// the committed file. Made-up scripts and world model entries only, never the game's files.</summary>
[Trait("Category", "Unit")]
public sealed class DungeonMechanismsTests
{
    private const byte Load = 1, LoadInt = 2, LoadFloat = 3, DLoad = 4, Call = 6, PrepCallK = 8, LoadBool = 26;

    // A function of calls with constant arguments, laid out as the game's are: the closure in register 2, `this` in
    // 3, the arguments from 4; a null argument is another call's result in that register.
    internal static SquirrelMapCallsTests.Function Fn(string name, params (string Callee, object?[] Args)[] calls)
    {
        var constants = new List<object?>();
        int Const(object? c)
        {
            var i = constants.IndexOf(c);
            if (i < 0)
            {
                constants.Add(c);
                i = constants.Count - 1;
            }
            return i;
        }
        var code = new List<SquirrelInstruction>();
        foreach (var (callee, args) in calls)
        {
            code.Add(new(Const(callee), PrepCallK, 2, 0, 3));
            for (var i = 0; i < args.Length; i++)
            {
                var register = (byte)(4 + i);
                code.Add(args[i] switch
                {
                    long n => new((int)n, LoadInt, register, 0, 0),
                    string s => new(Const(s), Load, register, 0, 0),
                    float f => new(BitConverter.SingleToInt32Bits(f), LoadFloat, register, 0, 0),
                    bool b => new(b ? 1 : 0, LoadBool, register, 0, 0),
                    _ => new(0, Call, register, 9, 0),
                });
            }
            code.Add(new SquirrelInstruction(2, Call, 0, 3, (byte)(args.Length + 1)));
        }
        return new(name, [.. constants], []) { Exact = [.. code] };
    }

    internal static byte[] Script(params SquirrelMapCallsTests.Function[] functions) =>
        SquirrelMapCallsTests.Script(new("main", [], [], functions));

    private static Metaphor.Features.Field.SquirrelFunction Read(SquirrelMapCallsTests.Function f) =>
        Metaphor.Features.Field.SquirrelScript.Read(Script(f))!.Single(x => x.Name == f.Name);

    private const string World = """
        {"field": "f_0153_013", "maps": [168],
         "volumes": [{"name": "collision_023", "function": "c023", "at": [1, 2, 3], "area": 0}],
         "doors": [{"name": "door_0013", "at": [4, 5, 6]}, {"name": "door_0002", "at": null}, {"name": "door_0009", "at": [0, 0, 0]},
           {"name": "door_0010", "at": [1, 1, 1]},
           {"name": "door_0003", "at": [9, 9, 9]}],
         "objects": [
           {"kind": "examine", "source": ".gmk", "name": "gimmick_035", "at": [7, 8, 9], "area": 0},
           {"kind": "gather", "source": ".gps", "name": "gather_pos_003", "at": [10, 11, 12], "area": 7},
           {"kind": "prop", "source": ".gmk", "name": "b2", "at": [13, 14, 15], "area": 1}],
         "crossings": [
           {"name": "down_003", "at": [1, 1, 1], "land": [2, 2, 2], "kind": 2, "flag": "0x2b55", "area": 0, "landArea": null},
           {"name": "up_003", "at": [2, 2, 2], "land": [1, 1, 1], "kind": 1, "flag": null, "area": null, "landArea": 0},
           {"name": "in_1", "at": [3, 3, 3], "land": [4, 4, 4], "kind": 3, "flag": null, "area": 0, "landArea": 9},
           {"name": "j1", "at": [3, 3, 3], "land": [4, 4, 4], "kind": 6, "flag": null, "area": 0, "landArea": 0},
           {"name": "odd", "at": [3, 3, 3], "land": [4, 4, 4], "kind": 7, "flag": null, "area": 0, "landArea": 0}]}
        """;

    private static Dictionary<string, byte[]> Scripts() => new()
    {
        ["COMMON/field/source/script/door/door_0153_013.cnut"] = Script(
            Fn("door_0013", ("FldDoorGetUid", []), ("FldDoorIsPlayerInFront", [null]), ("DNG_G_Doorlocked", [false])),
            Fn("door_0002", ("BitGet", [0x2b3aL]), ("GetBagItem", [0x500eL]), ("Quest_GetStatus", [3L]),
                ("FldDoorSetLockState", [null, 2L]), ("BitOn", [0x2b04L]), ("DNG_G_AnimChange", ["b2", 0L])),
            // A door whose script ends the dungeon by the calendar (map 574's door_0002, #2345) is an end, not a lock.
            Fn("door_0003", ("DNG_G_Dooropen_and_runfront", [15L, 3L]), ("SeqCallEvent", ["e14_012_001"]), ("SeqCallCalendar", [])),
            // A door that only opens, or names a gimmick without a lock (map 138's sound), is no mechanism.
            Fn("door_0009", ("DNG_G_Dooropen", []), ("FldGmcGetUidByLayoutName", ["snd"])),
            // A lock whose test sits in the script's own lower-case function: its gate is unread.
            Fn("door_0010", ("check_key", [])),
            Fn("check_key", ("BitGet", [0x2b18L]), ("DNG_G_Doorlocked", [true])),
            // A shared library's copy of a name the field defines first is never read.
            Fn("door_0009", ("DNG_G_Doorlocked", [true]))),
        ["COMMON/field/source/script/gimmick/gimmick_0153_013.cnut"] = Script(
            Fn("gimmick_035", ("BitGet", [0x2b3cL]), ("DNG_G_D4elevater", []), ("BitOn", [0x2b3eL])),
            Fn("b2", ("barrier", [])),
            Fn("barrier", ("BitGet", [0x2b3bL]), ("FldGmcGetUidByLayoutName", ["b3"]))),
        ["COMMON/field/source/script/gather/gather_0153_013.cnut"] = Script(
            Fn("gather_pos_003", ("FldGmcGetUidByLayoutName", ["ford_zo"]), ("BitOn", [0x2b55L]), ("BitOff", [0x2b54L]))),
        ["COMMON/field/source/script/collision/f_0153_013.cnut"] = Script(
            Fn("c023", ("FldGmcGetUidByLayoutName", ["ele"]), ("FldGmcSetVisible", [null, 1L]), ("BitOn", [0x2b3cL]))),
    };

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public void ACallsArgumentsAreTheConstantsLoadedIntoItsRegistersAndNullOtherwise()
    {
        var calls = ScriptCallArgs.Read(Read(Fn("f", ("Mixed", [7L, "ele", 1.5f, true, null]), ("Empty", []))));

        Assert.Equal(["Mixed", "Empty"], calls.Select(c => c.Name));
        Assert.Equal([7L, "ele", 1.5f, true, null], calls[0].Args);
        Assert.Equal(7L, calls[0].Number(0));
        Assert.Equal("ele", calls[0].Text(1));
        Assert.Null(calls[0].Number(1));
        Assert.Null(calls[0].Text(9));
        Assert.Empty(calls[1].Args);
    }

    // Two constant loads in a row compile to one DLOAD (arg1 into arg0, arg3 into arg2): both arguments are read.
    [Fact]
    public void ADoubleLoadGivesBothItsArguments()
    {
        var f = new SquirrelMapCallsTests.Function("f", ["DNG_G_AnimChange", "h_3", "i_3_1"], [])
        {
            Exact = [new(0, PrepCallK, 2, 0, 3), new(1, DLoad, 4, 5, 2), new(2, Call, 0, 3, 3)],
        };

        Assert.Equal(["h_3", "i_3_1"], ScriptCallArgs.Read(Read(f)).Single().Args);
    }

    [Fact]
    public void EachThingsFunctionGivesItsKindNeedsSetsAndTargets()
    {
        var scripts = Scripts();
        var field = DungeonMechanisms.ForField(Parse(World), p => scripts.GetValueOrDefault(p));
        var byName = field.Mechanisms.Where(m => m.Source != ".act").ToDictionary(m => m.Name);

        Assert.Equal([168], field.Maps);
        Assert.Equal(DungeonMechanisms.Lift, byName["gimmick_035"].Kind);
        Assert.Equal([0x2b3c], byName["gimmick_035"].Needs.Flags);
        Assert.Equal([0x2b3e], byName["gimmick_035"].Sets);
        Assert.Equal("gimmick/gimmick_0153_013", byName["gimmick_035"].Script);

        var side = byName["door_0013"];
        Assert.Equal((DungeonMechanisms.Lock, "door", true), (side.Kind, side.Source, side.Needs.Side));

        var key = byName["door_0002"];
        Assert.Equal(DungeonMechanisms.Lock, key.Kind);
        Assert.Equal([0x2b3a], key.Needs.Flags);
        Assert.Equal([0x500e], key.Needs.Items);
        Assert.Equal([3], key.Needs.Quests);
        Assert.False(key.Needs.Side);
        Assert.Equal(["b2"], key.Targets);
        Assert.Null(key.At);

        Assert.Equal((DungeonMechanisms.End, "door", 9f), (byName["door_0003"].Kind, byName["door_0003"].Source, byName["door_0003"].At!.Value.X));

        // A gimmick's own lower-case function is followed one level: b2 runs barrier, which tests a flag.
        Assert.Equal((DungeonMechanisms.Switch, ".gmk"), (byName["b2"].Kind, byName["b2"].Source));
        Assert.Equal(["b3"], byName["b2"].Targets);
        Assert.Equal([0x2b3b], byName["b2"].Needs.Flags);

        Assert.Equal((DungeonMechanisms.Switch, "gather", 7), (byName["gather_pos_003"].Kind, byName["gather_pos_003"].Source,
            byName["gather_pos_003"].Area));
        // The colossus scene turns 0x2b54 off: the drops that wait for it stop (map 168, #2186).
        Assert.Equal([0x2b54], byName["gather_pos_003"].Clears);

        // A lock or a lift says what opens it; a lock by side is unread.
        Assert.Equal([[]], byName["gimmick_035"].Opens);
        Assert.Null(byName["door_0002"].Opens);
        Assert.Null(side.Opens);
        Assert.Null(byName["b2"].Opens);
        Assert.Equal(DungeonMechanisms.Lock, byName["door_0010"].Kind);
        Assert.Equal([0x2b18], byName["door_0010"].Needs.Flags);
        Assert.Null(byName["door_0010"].Opens);
        Assert.Equal((DungeonMechanisms.Trigger, "collision/f_0153_013", "c023"),
            (byName["collision_023"].Kind, byName["collision_023"].Script, byName["collision_023"].Function));

        // A door that only opens is no mechanism, and the library's later copy of its name isn't read.
        Assert.DoesNotContain("door_0009", byName.Keys);
    }

    [Fact]
    public void ActionSpotsKeepTheirLandingAreasAndFlagByKind()
    {
        var field = DungeonMechanisms.ForField(Parse(World), _ => null);

        Assert.Equal([("drop", "down_003", 0x2b55), ("jump-up", "up_003", (int?)null), ("dash-jump", "in_1", null),
            ("auto-jump", "j1", null), ("spot", "odd", null)], field.Mechanisms.Select(m => (m.Kind, m.Name, m.Flag)).OrderBy(m => m.Name == "down_003" ? 0 :
            m.Name == "up_003" ? 1 : m.Name == "in_1" ? 2 : m.Name == "j1" ? 3 : 4));
        var dash = field.Mechanisms.Single(m => m.Name == "in_1");
        Assert.Equal((0, 9), (dash.Area, dash.LandArea));
    }

    [Fact]
    public void AFieldWithoutCrossingsOrScriptsHasNoMechanisms()
    {
        var bare = Parse("""{"field": "f_0011_001", "maps": [20], "volumes": [], "doors": [], "objects": []}""");

        Assert.Empty(DungeonMechanisms.ForField(bare, _ => null).Mechanisms);
        Assert.Empty(DungeonMechanisms.Build([bare], _ => null));
    }

    [Fact]
    public void ALiftStopsAtTheMapsOfEveryFieldWhoseLiftCallsTheSameHelper()
    {
        var other = Parse("""
            {"field": "f_0153_014", "maps": [169], "volumes": [], "doors": [],
             "objects": [{"kind": "examine", "source": ".gmk", "name": "gimmick_002", "at": [0, 0, 0], "area": 0}]}
            """);
        var scripts = Scripts();
        scripts["COMMON/field/source/script/gimmick/gimmick_0153_014.cnut"] = Script(Fn("gimmick_002", ("DNG_G_D4elevater", [])));

        var fields = DungeonMechanisms.Build([Parse(World), other], p => scripts.GetValueOrDefault(p));

        Assert.All(fields.SelectMany(f => f.Mechanisms).Where(m => m.Kind == DungeonMechanisms.Lift),
            m => Assert.Equal([168, 169], m.Maps));
        Assert.Equal(2, fields.Count);
    }

    [Fact]
    public void SettersNameEachScriptFunctionThatSetsANeededFlagAndOneLineForASharedHelper()
    {
        var scripts = new Dictionary<string, byte[]>
        {
            ["COMMON/field/source/script/npc/npc_D04_10_01.cnut"] = Script(Fn("talk01", ("BitOn", [0x2b30L]), ("BitOn", [0x9999L]))),
            ["COMMON/field/source/script/init/fini_1.cnut"] = Script(Fn("DNG_G_Start", ("BitOn", [0x2902L]))),
            ["COMMON/field/source/script/init/fini_2.cnut"] = Script(Fn("DNG_G_Start", ("BitOn", [0x2902L]))),
        };

        var setters = DungeonMechanisms.Setters(scripts.Keys, p => scripts.GetValueOrDefault(p),
            new HashSet<int> { 0x2b30, 0x2902, 0x1234 });

        Assert.Equal(["npc/npc_D04_10_01 talk01"], setters[0x2b30]);
        Assert.Equal(["DNG_G_Start (2 scripts)"], setters[0x2902]);
        Assert.False(setters.ContainsKey(0x1234));
        Assert.False(setters.ContainsKey(0x9999));
    }

    [Fact]
    public void TheJsonCarriesTheBuildEachMechanismAndEveryNeededFlagsSetters()
    {
        var scripts = Scripts();
        var fields = DungeonMechanisms.Build([Parse(World)], p => scripts.GetValueOrDefault(p));
        var json = DungeonMechanisms.Write(fields, new Dictionary<int, IReadOnlyList<string>> { [0x2b55] = ["gather/gather_0153_013 gather_pos_003"] });
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.Equal(GeometryJson.Build, root.GetProperty("build").GetString());
        var lines = root.GetProperty("fields")[0].GetProperty("mechanisms").EnumerateArray().ToList();
        var key = lines.Single(m => m.GetProperty("name").GetString() == "door_0002");
        Assert.Equal("0x2b3a", key.GetProperty("needs").GetProperty("flags")[0].GetString());
        Assert.Equal(0x500e, key.GetProperty("needs").GetProperty("items")[0].GetInt32());
        Assert.Equal(JsonValueKind.Null, key.GetProperty("opensWith").ValueKind);
        var lift = lines.Single(m => m.GetProperty("name").GetString() == "gimmick_035");
        Assert.Empty(lift.GetProperty("opensWith")[0].EnumerateArray());
        var gather = lines.Single(m => m.GetProperty("name").GetString() == "gather_pos_003");
        Assert.Equal("0x2b54", gather.GetProperty("clears")[0].GetString());
        Assert.Equal(JsonValueKind.Null, gather.GetProperty("opensWith").ValueKind);
        var drop = lines.Single(m => m.GetProperty("name").GetString() == "down_003");
        Assert.Equal("0x2b55", drop.GetProperty("flag").GetString());
        Assert.Equal(["gather/gather_0153_013 gather_pos_003"],
            root.GetProperty("setters").GetProperty("0x2b55").EnumerateArray().Select(e => e.GetString()));
        Assert.Empty(root.GetProperty("setters").GetProperty("0x2b3c").EnumerateArray());
        // Kinds come in the order Kinds gives.
        Assert.Equal(DungeonMechanisms.Lift, lines[0].GetProperty("kind").GetString());
    }

    [Fact]
    public void TheRunWritesTheFileAndTheCheckFindsItCurrentThenStale()
    {
        var root = Directory.CreateTempSubdirectory("mechanisms-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "data", "fields", "maps"));
            File.WriteAllText(Path.Combine(root, FieldEnemiesRun.ReleasedFields), "f_0153_013\n");
            File.WriteAllText(Path.Combine(root, DungeonMechanismsRun.MapsFolder, "f_0153_013.json"), $$"""{"fields": [{{World}}]}""");
            var scripts = Scripts();
            byte[]? ReadFile(string p) => scripts.GetValueOrDefault(p);
            var output = new StringWriter();
            var error = new StringWriter();

            Assert.Equal(0, DungeonMechanismsRun.Run([], ReadFile, scripts.Keys, root, output, error));
            Assert.Contains("1 lift", output.ToString(), StringComparison.Ordinal);
            Assert.Equal(0, DungeonMechanismsRun.Run(["--check"], ReadFile, scripts.Keys, root, output, error));
            Assert.Contains("is current", output.ToString(), StringComparison.Ordinal);

            scripts.Remove("COMMON/field/source/script/gimmick/gimmick_0153_013.cnut");
            Assert.Equal(1, DungeonMechanismsRun.Run(["--check"], ReadFile, scripts.Keys, root, output, error));
            Assert.Contains("is stale", error.ToString(), StringComparison.Ordinal);
            Assert.Equal(2, DungeonMechanismsRun.Run(["--bogus"], ReadFile, scripts.Keys, root, output, error));

            File.WriteAllText(Path.Combine(root, FieldEnemiesRun.ReleasedFields), "f_0153_013\nf_0099_001\n");
            Assert.Equal(1, DungeonMechanismsRun.Run([], ReadFile, scripts.Keys, root, output, error));
            Assert.Contains("is missing", error.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    // The command dispatches --mechanisms: without an archive beside the exe it prints this command's usage.
    [Fact]
    public void TheCommandDispatchesMechanismsAndNeedsAnArchive()
    {
        var error = new StringWriter();

        Assert.Equal(2, FieldGeometryCommand.Run(["--mechanisms", "base.cpk"], _ => null, TextWriter.Null, error));
        Assert.Equal(DungeonMechanismsRun.Usage, error.ToString().Trim());
    }

    // The committed file is pinned to the world model's build and lists released fields only: a new game build or a
    // field leaving the list fails here until the file is regenerated.
    [Fact]
    public void TheCommittedFileIsOnTheWorldModelsBuildAndHoldsReleasedFieldsOnly()
    {
        var repo = Repository();
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, DungeonMechanismsRun.DataPath)));
        var released = File.ReadAllLines(Path.Combine(repo, FieldEnemiesRun.ReleasedFields)).Select(l => l.Trim())
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(GeometryJson.Build, doc.RootElement.GetProperty("build").GetString());
        Assert.Equal(DungeonMechanisms.Format, doc.RootElement.GetProperty("format").GetInt32());
        var fields = doc.RootElement.GetProperty("fields").EnumerateArray().Select(f => f.GetProperty("field").GetString()!).ToList();
        Assert.NotEmpty(fields);
        Assert.All(fields, f => Assert.Contains(f, released));
    }

    private static string Repository()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Metaphor.slnx")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }
}
