using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Metaphor.Features.Field;
using Metaphor.StoryFlags;

namespace Metaphor.Core.Tests.StoryFlags;

/// <summary>Where people are (#2191): the people tables' gates, the follower layout's records, and their join with the
/// world model's positions. Made-up rows, flags and positions in the game's layouts, never the game's files; then the
/// repository's own placements file.</summary>
[Trait("Category", "Unit")]
public sealed class PeoplePlacementsTests
{
    [Fact]
    public void APeopleRowsCalendarBytesAreDayOrNightThenWeekdaysThenWeather()
    {
        var row = Row("npc_a_01", "npc_a", "talk01");
        row[0x7e] = 1; // day: asa to yugata
        row[0x80] = 1;
        row[0x84] = 1;
        row[0x87] = 1;

        var person = Assert.Single(PeopleTable.Rows("f_0001_001", Table(row))!);

        Assert.Equal(("10", "10001", "0010"), (person.DayNight, person.Weekdays, person.Weather));
        Assert.Equal(["asa", "gozen", "hiru", "yugata"], person.Slots);
        Assert.Equal("talk01", person.Function);
    }

    [Fact]
    public void TheNightByteMeansDawnEveningAndLateNight()
    {
        var row = Row("npc_a_01", "npc_a", "-");
        row[0x7f] = 1;

        Assert.Equal(["yoake", "yoru", "shinya"], Assert.Single(PeopleTable.Rows("f", Table(row))!).Slots);
    }

    [Fact]
    public void APeopleRowsWindowsHolidayAndDaysAreRead()
    {
        var row = Row("npc_a_01", "npc_a", "talk01");
        U16(row, 0x12, 0x1174);
        U16(row, 0x16, 0x1180);
        U16(row, 0x18, 0x1190);
        U16(row, 0x1e, 0x1199);
        row[0x41] = 2;
        row[0x68] = 10;
        row[0x6a] = 3;
        row[0x6b] = 5;

        var person = Assert.Single(PeopleTable.Rows("f", Table(row))!);

        Assert.Equal((0x1174, (int?)null), (person.From, person.Until));
        Assert.Equal([(0x1180, (int?)0x1190), (0x1199, null)], person.Hidden);
        Assert.Equal(2, person.Holiday);
        Assert.Equal((10, (int?)null), person.Days);
        Assert.Equal([(3, (int?)5)], person.HiddenDays);
    }

    [Fact]
    public void ARowWithoutANameIsSkippedAndBytesThatArentATableAreRefused()
    {
        var table = Table(Row("-", "-", "-"), Row("npc_b", "npc_b", "talk01"));

        Assert.Equal(1, Assert.Single(PeopleTable.Rows("f", table)!).Row);
        Assert.Null(PeopleTable.Rows("f", table.AsSpan(0, table.Length - 1)));
    }

    [Fact]
    public void TheCalendarsPeopleHoursNameTheGroups()
    {
        var row = Row("npc_a_01", "npc_a", "talk01");
        row[0x7f] = 1;
        row[0x81] = 1;
        row[0x85] = 1;

        var hours = Assert.Single(CalendarSchedule.People("f", Table(row))!);

        Assert.Equal(new PersonHours("f", 0, "npc_a_01", "npc_a", null, null, "01", "01000", "1000"), hours);
        using var d = JsonDocument.Parse(CalendarRun.PeopleJson([hours]));
        var line = Assert.Single(d.RootElement.GetProperty("people").EnumerateArray().ToList());
        Assert.Equal("01", line.GetProperty("dayNight").GetString());
        Assert.Equal("01000", line.GetProperty("weekdays").GetString());
        Assert.Equal("1000", line.GetProperty("weather").GetString());
    }

    [Fact]
    public void AFollowerRecordGivesItsGroupNpcMapNameFlagsAndBits()
    {
        var record = Follower(npc: 0x746, map: 26, name: "npc_stroll", flags: [0x116a, 0xffff, 0xffff, 0x116b, 0xffff, 0xffff],
            bits: 0x5ffa);

        var follower = Assert.Single(PeopleTable.Followers(Layout((2, [record])))!);

        Assert.Equal((2, 0, 0x746, 26), (follower.Group, follower.Index, follower.Npc, follower.Map));
        Assert.Equal(("npc_stroll", "02_Stroll.cnut", "NormalTalk"), (follower.Name, follower.Script, follower.Function));
        Assert.Equal([0x116a], follower.From);
        Assert.Equal([0x116b], follower.Until);
        Assert.Equal(["yoake", "gozen", "hiru", "yugata", "yoru", "shinya"], follower.Slots);
        Assert.Equal(("11111", "10"), (follower.Weekdays, follower.Extra));
    }

    [Fact]
    public void AFollowerLayoutThatDoesntEndAtItsLastRecordIsRefused()
    {
        var bytes = Layout((2, [Follower(1, 1, "a", [], 0)]));

        Assert.NotNull(PeopleTable.Followers(bytes));
        Assert.Null(PeopleTable.Followers([.. bytes, 0]));
        Assert.Null(PeopleTable.Followers(bytes.AsSpan(0, bytes.Length - 1)));
    }

    [Fact]
    public void PlacementsTakeTheWorldModelsPositionAndMarkWhatIsProvenOrGuessed()
    {
        var world = World();
        var row = Row("npc_a_01", "npc_a", "talk01");
        row[0x7e] = 1;
        "\u0001\u0001\u0001\u0001\u0001\u0001\u0001\u0001\u0001"u8.ToArray().CopyTo(row, 0x80);
        U16(row, 0x12, 0x1175);
        U16(row, 0x14, 0x1186);
        var person = Assert.Single(PeopleTable.Rows("f_0001_001", Table(row))!);
        var follower = Assert.Single(PeopleTable.Followers(Layout((2, [Follower(0x746, 7, "npc_stroll", [0x1199], 0x47fc)])))!);
        int[] starts = [0x1166, 0x1174, 0x1185, 0x1199];

        var json = PeopleRun.Json(PeopleRun.Place([person], [follower], world, starts));

        using var d = JsonDocument.Parse(json);
        Assert.Equal(PeopleRun.Format, d.RootElement.GetProperty("format").GetInt32());
        Assert.Equal(RowWriter.Build, d.RootElement.GetProperty("build").GetString());
        var p = Assert.Single(d.RootElement.GetProperty("people").EnumerateArray().ToList());
        Assert.Equal([1.5, 2.0, -3.0], p.GetProperty("at").EnumerateArray().Select(e => e.GetDouble()));
        Assert.Equal([2, 3], p.GetProperty("chapters").EnumerateArray().Select(e => e.GetInt32()));
        Assert.Equal(["at", "slots"], Strings(p, "proven"));
        Assert.Equal(["from", "until", "chapters"], Strings(p, "guessed"));
        var f = Assert.Single(d.RootElement.GetProperty("followers").EnumerateArray().ToList());
        Assert.Equal("f_0001_001", f.GetProperty("field").GetString());
        Assert.Equal([10.0, 0.0, 20.0], f.GetProperty("at").EnumerateArray().Select(e => e.GetDouble()));
        Assert.Equal(["map", "at"], Strings(f, "proven"));
        Assert.Equal(["from", "slots", "weekdays", "chapters"], Strings(f, "guessed"));
        Assert.Equal([4, 4], f.GetProperty("chapters").EnumerateArray().Select(e => e.GetInt32()));
    }

    [Fact]
    public void APlacementNamesItsMessageFileAndItsTalkScript()
    {
        // fldNpcLayout::vf5 (0x5a37f0, build 548ddc95) formats +0xcc as %s.cnut and +0xec as %s.msg (#2339);
        // the .msg one is "messages" since #2358, and no "script" key is left.
        var row = Row("npc_a_01", "npc_a_msg", "talk01");
        Encoding.ASCII.GetBytes("npc_a_talk").CopyTo(row, 0xcc);
        var person = Assert.Single(PeopleTable.Rows("f_0001_001", Table(row))!);

        var json = PeopleRun.Json(PeopleRun.Place([person], [], World(), [0x1166]));

        using var d = JsonDocument.Parse(json);
        var p = Assert.Single(d.RootElement.GetProperty("people").EnumerateArray().ToList());
        Assert.Equal(("npc_a_msg", "npc_a_talk"), (p.GetProperty("messages").GetString(), p.GetProperty("talkScript").GetString()));
        Assert.False(p.TryGetProperty("script", out _));
    }

    [Fact]
    public void AHolidayModeIsProvenAsTheHolidayTestIsRead()
    {
        // 0x5a3450 tests +0x41 against 0x72ac80, the call IsCalendarHoliday (0x90b050) returns (#2249).
        var row = Row("npc_a_01", "npc_a", "talk01");
        row.AsSpan(0x7e, 11).Fill(1);
        row[0x41] = 2;
        var person = Assert.Single(PeopleTable.Rows("f_0001_001", Table(row))!);

        var placed = Assert.Single(PeopleRun.Place([person], [], World(), [0x1166]).People);

        Assert.Equal(2, placed.Row.Holiday);
        Assert.Contains("holiday", placed.Proven);
        Assert.DoesNotContain("holiday", placed.Guessed);
    }

    [Fact]
    public void APersonTheWorldModelDoesntPlaceHasNoPosition()
    {
        var person = Assert.Single(PeopleTable.Rows("f_0009_009", Table(Row("npc_z", "npc_z", "talk01")))!);

        var placed = Assert.Single(PeopleRun.Place([person], [], World(), [0x1166]).People);

        Assert.Null(placed.At);
        Assert.Null(placed.Chapters);
        Assert.DoesNotContain("at", placed.Proven);
    }

    [Fact]
    public void DayWindowsHidingWindowsAndAnUnknownMapAreWritten()
    {
        var row = Row("npc_a_01", "npc_a", "talk01");
        row.AsSpan(0x7e, 11).Fill(1);
        row[0x68] = 10;
        row[0x6a] = 3;
        row[0x6b] = 5;
        U16(row, 0x16, 0x1180);
        var person = Assert.Single(PeopleTable.Rows("f_0001_001", Table(row))!);
        var follower = Assert.Single(PeopleTable.Followers(Layout((2, [Follower(1, 99, "npc_x", [], 0x1ffe)])))!);

        using var d = JsonDocument.Parse(PeopleRun.Json(PeopleRun.Place([person], [follower], World(), [0x1166])));

        var p = Assert.Single(d.RootElement.GetProperty("people").EnumerateArray().ToList());
        Assert.Equal("[10,null]", p.GetProperty("days").GetRawText().Replace(" ", "", StringComparison.Ordinal));
        Assert.Equal("[[3,5]]", p.GetProperty("hiddenDays").GetRawText().Replace(" ", "", StringComparison.Ordinal));
        Assert.Equal("[[\"0x1180\",null]]", p.GetProperty("hidden").GetRawText().Replace(" ", "", StringComparison.Ordinal));
        Assert.Equal(["at", "hidden", "days", "hiddenDays"], Strings(p, "proven"));
        var f = Assert.Single(d.RootElement.GetProperty("followers").EnumerateArray().ToList());
        Assert.Equal(JsonValueKind.Null, f.GetProperty("field").ValueKind);
        Assert.Equal(JsonValueKind.Null, f.GetProperty("at").ValueKind);
        Assert.Empty(Strings(f, "proven"));
    }

    [Fact]
    public void ARowsCodeIsItsScriptAndItsTalksAreTheNamedSlots()
    {
        var row = Row("npc_a_01", "npc_a_msg", "-");
        Encoding.ASCII.GetBytes("npc_stall").CopyTo(row, 0xcc);
        Encoding.ASCII.GetBytes("#").CopyTo(row, 0x10c + 8);
        Encoding.ASCII.GetBytes("talk01").CopyTo(row, 0x10c + 5 * 8);
        Encoding.ASCII.GetBytes("talk02").CopyTo(row, 0x10c + 7 * 8);
        Encoding.ASCII.GetBytes("talk01").CopyTo(row, 0x10c + 9 * 8);
        Encoding.ASCII.GetBytes("$").CopyTo(row, 0x10c + 16 * 8);

        var person = Assert.Single(PeopleTable.Rows("f", Table(row))!);

        Assert.Equal("npc_stall", person.Code);
        Assert.Equal("npc_a_msg", person.Script);
        Assert.Equal(["talk01", "talk02"], person.Talks);
    }

    [Fact]
    public void AFunctionOpensAShopWhenItOrAFunctionItCallsCallsAnOpener()
    {
        SquirrelFunction[] functions =
        [
            new("talk01", ["MSG", "buy"], [Prep(0, 3), Call(3, 1), Prep(1, 3), Call(3, 1)]),
            new("buy", ["FclShopStart"], [Prep(0, 3), Call(3, 1)]),
            new("talk02", ["sell"], [Prep(0, 3), Call(3, 1)]),
            new("sell", ["MsgRequestSelect_Shop"], [Prep(0, 3), Call(3, 1)]),
            new("talk03", ["MSG"], [Prep(0, 3), Call(3, 1)]),
        ];

        Assert.Equal(["buy", "sell", "talk01", "talk02"], ShopScripts.Opening(functions).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void APersonIsAShopkeeperOnlyWhenOneOfTheirTalksOpensAShopInTheirScript()
    {
        PersonRow Person(string code, string talk)
        {
            var row = Row("npc_a_01", "npc_x_SHOP_01", talk);
            Encoding.ASCII.GetBytes(code).CopyTo(row, 0xcc);
            return Assert.Single(PeopleTable.Rows("f_0001_001", Table(row))!);
        }
        var shops = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            ["npc_stall"] = new HashSet<string>(["talk01"], StringComparer.Ordinal),
        };
        PersonRow[] people = [Person("npc_stall", "talk01"), Person("npc_stall", "talk03"), Person("npc_other", "talk01")];

        var json = PeopleRun.Json(PeopleRun.Place(people, [], World(), [0x1166], shops));

        using var d = JsonDocument.Parse(json);
        Assert.Equal([true, false, false], d.RootElement.GetProperty("people").EnumerateArray().Select(p => p.GetProperty("shop").GetBoolean()));
    }

    [Fact]
    public void TheCheckSaysWhetherTheFileIsCurrent()
    {
        var folder = Directory.CreateTempSubdirectory("people-check").FullName;
        try
        {
            Assert.True(PeopleRun.Stale(folder, "a\n"));
            File.WriteAllText(Path.Combine(folder, PeopleRun.File), "a\r\n");
            Assert.False(PeopleRun.Stale(folder, "a\n"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("--people")]
    [InlineData("--people", "a", "b")]
    [InlineData("--people", "a", "--sideways")]
    public void ARunWithoutOneFolderIsAUsageError(params string[] args)
    {
        var error = new StringWriter();

        Assert.Equal(2, StoryFlagsCommand.Run(args, TextWriter.Null, error));
        Assert.Contains("--people", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheCommittedPlacementsAreForThisBuildAndFormat()
    {
        using var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), PeopleRun.Folder, PeopleRun.File)));

        Assert.Equal(PeopleRun.Format, d.RootElement.GetProperty("format").GetInt32());
        Assert.Equal(RowWriter.Build, d.RootElement.GetProperty("build").GetString());
        Assert.NotEmpty(d.RootElement.GetProperty("people").EnumerateArray());
        Assert.NotEmpty(d.RootElement.GetProperty("followers").EnumerateArray());
    }

    private static List<string?> Strings(JsonElement e, string name) =>
        [.. e.GetProperty(name).EnumerateArray().Select(x => x.GetString())];

    private static WorldPeople World() => WorldPeople.Parse(
        """{"maps": [{"map": 7, "field": "f_0001_001"}, {"map": 8, "field": null}]}""",
        [
            """
            {"fields": [{"field": "f_0001_001", "maps": [7], "objects": [
              {"kind": "npc", "name": "npc_a_01", "at": [1.5, 2.0, -3.0], "area": 0},
              {"kind": "npc", "name": "npc_stroll", "at": [10.0, 0.0, 20.0], "area": 1},
              {"kind": "enemy", "name": "npc_stroll", "at": [0, 0, 0], "area": 0}]}]}
            """,
        ]);

    private static byte[] Row(string name, string script, string function)
    {
        var row = new byte[PeopleTable.RowSize];
        row.AsSpan(0x6, 0x38).Fill(0xff); // flag pairs at +0x6 to +0x3d unset
        row.AsSpan(0x68, 0x16).Fill(0xff); // day windows unset
        Encoding.ASCII.GetBytes(name).CopyTo(row, 0xac);
        Encoding.ASCII.GetBytes(script).CopyTo(row, 0xec);
        Encoding.ASCII.GetBytes(function).CopyTo(row, 0x10c);
        return row;
    }

    // PREPCALLK name -> register `to`; CALL the closure in `closure` with `args` arguments (this included) from register 3.
    private static SquirrelInstruction Prep(int constant, byte to) => new(constant, ScriptSteps.PrepCallK, to, 0, 0);

    private static SquirrelInstruction Call(byte closure, byte args) => new(closure, ScriptSteps.Call, 0, 3, args);

    private static void U16(byte[] row, int at, int value) => BinaryPrimitives.WriteUInt16LittleEndian(row.AsSpan(at), (ushort)value);

    private static byte[] Table(params byte[][] rows)
    {
        var head = new byte[0x10];
        "NPCTBL"u8.CopyTo(head);
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(8), rows.Length);
        return [.. head, .. rows.SelectMany(r => r)];
    }

    private static byte[] Follower(int npc, int map, string name, int[] flags, int bits)
    {
        var r = new byte[PeopleTable.FollowerSize];
        U16(r, 0, npc);
        U16(r, 2, map);
        for (var i = 0; i < 6; i++)
        {
            U16(r, 0x10 + 2 * i, i < flags.Length ? flags[i] : 0xffff);
        }
        U16(r, 0x1c, bits);
        Encoding.ASCII.GetBytes(name).CopyTo(r, 0x28);
        Encoding.ASCII.GetBytes("02_Stroll.cnut").CopyTo(r, 0x48);
        Encoding.ASCII.GetBytes("NormalTalk").CopyTo(r, 0x68);
        return r;
    }

    private static byte[] Layout(params (int Key, byte[][] Records)[] groups)
    {
        var head = new byte[0x10];
        "FLWLYT"u8.CopyTo(head);
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(8), groups.Length);
        List<byte> bytes = [.. head];
        foreach (var (key, records) in groups)
        {
            var g = new byte[4];
            BinaryPrimitives.WriteUInt16LittleEndian(g, (ushort)key);
            BinaryPrimitives.WriteUInt16LittleEndian(g.AsSpan(2), (ushort)records.Length);
            bytes.AddRange(g);
            foreach (var r in records)
            {
                bytes.AddRange(r);
            }
        }
        return [.. bytes];
    }

    private static string Root()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "Metaphor.slnx")))
        {
            dir = Path.GetDirectoryName(dir);
        }
        return dir ?? throw new InvalidOperationException("no repository root above the tests");
    }
}
