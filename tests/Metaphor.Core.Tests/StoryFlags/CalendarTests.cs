using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Metaphor.Features.Field;
using Metaphor.StoryFlags;

namespace Metaphor.Core.Tests.StoryFlags;

/// <summary>The calendar data (#2190): the scheduler's day-and-slot functions, the field scripts' calendar conditions
/// and the people tables' calendar bytes. Made-up functions, flags, scene ids and rows in the game's layouts, never the
/// game's files; then the repository's own calendar files.</summary>
[Trait("Category", "Unit")]
public sealed class CalendarTests
{
    // A small Squirrel assembler with the registers the game's door scripts use (door_0011_001's INN01_KING02 on
    // build 548ddc95): a getter's closure and result in one register, its argument after the call's base.
    internal sealed class Code
    {
        private readonly List<object?> constants = [];
        private readonly List<SquirrelInstruction> code = [];

        public Code Op(byte op, int arg1 = 0, byte arg0 = 0, byte arg2 = 0, byte arg3 = 0)
        {
            code.Add(new(arg1, op, arg0, arg2, arg3));
            return this;
        }

        // `reg = getter()` or `reg = getter(argument)`.
        public Code Get(byte reg, string getter, int? argument = null)
        {
            Op(ScriptSteps.PrepCallK, Constant(getter), reg);
            if (argument is { } a)
            {
                return Op(ScriptSteps.LoadInt, a, (byte)(reg + 2)).Op(ScriptSteps.Call, reg, reg, (byte)(reg + 1), 2);
            }
            return Op(ScriptSteps.Call, reg, reg, (byte)(reg + 1), 1);
        }

        // `reg = reg == value` (or `!=`).
        public Code Compare(byte reg, int value, bool equal = true) =>
            Op(ScriptSteps.LoadInt, value, (byte)(reg + 1)).Op(equal ? ScriptSteps.Eq : ScriptSteps.Ne, (byte)(reg + 1), reg, reg);

        public Code And(byte reg, int skip = 0) => Op(ScriptSteps.And, skip, reg, reg);

        public Code Or(byte reg) => Op(ScriptSteps.Or, 0, reg, reg);

        public Code IfFalse(byte reg, int skip = 1) => Op(ScriptSteps.Jz, skip, reg);

        // A call with constant arguments, integers or strings, its result unused.
        public Code Call(string name, params object[] arguments)
        {
            Op(ScriptSteps.PrepCallK, Constant(name), 1);
            for (var i = 0; i < arguments.Length; i++)
            {
                _ = arguments[i] is int n ? Op(ScriptSteps.LoadInt, n, (byte)(3 + i)) : Op(ScriptSteps.Load, Constant(arguments[i]), (byte)(3 + i));
            }
            return Op(ScriptSteps.Call, 1, 255, 2, (byte)(arguments.Length + 1));
        }

        public SquirrelFunction Build(string name) => new(name, constants, code);

        private int Constant(object value)
        {
            var at = constants.IndexOf(value);
            if (at < 0)
            {
                constants.Add(value);
                at = constants.Count - 1;
            }
            return at;
        }
    }

    // The inn door's shape: `if (GetCalendarTime() == 5 && BitGet(0x10) == 1 && BitGet(0x11) == 0)`.
    private static SquirrelFunction Door() => new Code()
        .Get(3, "GetCalendarTime").Compare(3, 5).And(3)
        .Get(4, "BitGet", 0x10).Compare(4, 1).And(4)
        .Get(5, "BitGet", 0x11).Compare(5, 0)
        .Op(CalendarConditions.Move, 5, 4).Op(CalendarConditions.Move, 4, 3).IfFalse(3)
        .Build("DOOR_A");

    [Theory]
    [InlineData("day_10_yugata", 10, 4)]
    [InlineData("day_01_yoake", 1, 0)]
    [InlineData("day_30_shinya", 30, 6)]
    public void ASchedulerFunctionNamesItsDayAndSlot(string name, int day, int slot) =>
        Assert.Equal((day, slot), CalendarSlots.Parse(name));

    [Theory]
    [InlineData("day_10_noon")]
    [InlineData("common_yoru")]
    [InlineData("day_1_asa")]
    [InlineData(null)]
    public void OtherNamesAreNoSlot(string? name) => Assert.Null(CalendarSlots.Parse(name));

    [Fact]
    public void TheSlotsRunFromDawnToLateNightAsTheTimeIndexDoes()
    {
        Assert.Equal(["yoake", "asa", "gozen", "hiru", "yugata", "yoru", "shinya"], CalendarSlots.Names);
        Assert.Equal("yoru", CalendarSlots.Name(5));
        Assert.Equal("9", CalendarSlots.Name(9));
    }

    [Fact]
    public void ADoorsTimeTestComesWithTheFlagsBesideIt()
    {
        var clause = Assert.Single(CalendarConditions.Read(Door()));

        Assert.Equal(["time == yoru", "0x10 on", "0x11 off"], clause.Tests);
        Assert.False(clause.Any);
    }

    [Fact]
    public void AConditionWithOnlyFlagsIsNotTheCalendars()
    {
        var f = new Code().Get(4, "BitGet", 0x10).Compare(4, 1).IfFalse(4).Build("f");

        Assert.Empty(CalendarConditions.Read(f));
    }

    [Fact]
    public void AnOrJoinsTheTestsAndAWeekdayOrHolidayIsACalendarTest()
    {
        var f = new Code()
            .Get(3, "GetCalendarDow").Compare(3, 4).Or(3)
            .Get(4, "IsCalendarHoliday").Compare(4, 1)
            .Op(CalendarConditions.Move, 4, 3).IfFalse(3)
            .Get(5, "GetCalendarTime").Compare(5, 3, equal: false).IfFalse(5)
            .Build("f");

        var clauses = CalendarConditions.Read(f);

        Assert.Equal(2, clauses.Count);
        Assert.Equal(["weekday == 4", "holiday"], clauses[0].Tests);
        Assert.True(clauses[0].Any);
        Assert.Equal(["time != hiru"], clauses[1].Tests);
    }

    [Fact]
    public void AGetterMovedTwoAtATimeIsStillTheGetter()
    {
        var f = new Code().Get(3, "GetCalendarTime").Op(CalendarConditions.DMove, 3, 6, 7, 3).Compare(6, 5).IfFalse(6).Build("f");

        Assert.Equal(["time == yoru"], Assert.Single(CalendarConditions.Read(f)).Tests);
    }

    [Fact]
    public void ANegatedComparisonIsTurnedRound()
    {
        var f = new Code().Get(3, "GetCalendarTime").Compare(3, 3).Op(ScriptSteps.Not, 3, 3).IfFalse(3).Build("f");

        Assert.Equal(["not (time == hiru)"], Assert.Single(CalendarConditions.Read(f)).Tests);
    }

    [Fact]
    public void ANegatedFlagBesideTheTimeIsOff()
    {
        var f = new Code().Get(3, "GetCalendarTime").Compare(3, 5).And(3)
            .Get(4, "BitGet", 0x10).Op(ScriptSteps.Not, 4, 4).Op(CalendarConditions.Move, 4, 3).IfFalse(3).Build("f");

        Assert.Equal(["time == yoru", "0x10 off"], Assert.Single(CalendarConditions.Read(f)).Tests);
    }

    [Fact]
    public void AComparisonWithAConstantSlotIsATest()
    {
        // EQ with arg3 set compares with constant arg1, not a register.
        var f = new Code().Get(3, "GetCalendarTime");
        var built = f.Build("f");
        var code = built.Code.Append(new SquirrelInstruction(built.Constants.Count, ScriptSteps.Eq, 3, 3, 1))
            .Append(new SquirrelInstruction(1, ScriptSteps.Jz, 3, 0, 0)).ToList();

        var clause = Assert.Single(CalendarConditions.Read(new(built.Name, [.. built.Constants, 1L], code)));

        Assert.Equal(["time == asa"], clause.Tests);
    }

    [Fact]
    public void ARangeJumpEndsTheConditionWithARangeTest()
    {
        var f = new Code().Get(3, "GetCalendarTime").Compare(3, 3).And(3)
            .Op(CalendarConditions.JCmp, 4, 6, 7, 0)
            .Get(5, "GetCalendarTime").Compare(5, 5).Op(ScriptSteps.Jmp, 1).IfFalse(5).Build("f");

        var clause = Assert.Single(CalendarConditions.Read(f));

        Assert.Equal(["time == hiru", "a range test"], clause.Tests);
    }

    [Fact]
    public void ABoolLoadedForAComparisonIsAConstant()
    {
        var f = new Code().Get(3, "IsCalendarHoliday").Op(CalendarConditions.LoadBool, 1, 4)
            .Op(ScriptSteps.Eq, 4, 3, 3).IfFalse(3).Build("f");

        Assert.Equal(["holiday"], Assert.Single(CalendarConditions.Read(f)).Tests);
    }

    [Fact]
    public void ATailCallsAndTwoAtATimeLoadsArgumentsAreRead()
    {
        var built = new Code().Call("SeqCallEvent", "e99_001_001").Build("f");
        var place = built.Constants.Count;
        var code = new List<SquirrelInstruction>
        {
            new(place, ScriptSteps.PrepCallK, 1, 0, 0),
            new(place + 1, CalendarConditions.DLoad, 3, 4, (byte)(place + 2)),
            new(1, ScriptSteps.TailCall, 255, 2, 3),
        };

        var calls = CalendarConditions.Calls(new("f", [.. built.Constants, "Func_CallField_MapID", 20L, 7L], code));

        var call = Assert.Single(calls);
        Assert.Equal("Func_CallField_MapID", call.Name);
        Assert.Equal([20, 7], call.Arguments);
    }

    [Fact]
    public void TheCheckNamesTheFilesThatAreMissingOrDiffer()
    {
        var folder = Directory.CreateTempSubdirectory("calendar-check").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "schedule.json"), "a\r\n");
            File.WriteAllText(Path.Combine(folder, "time-gates.json"), "old\n");

            Assert.Equal(["time-gates.json", "people-hours.json", "door-hours.json"], CalendarRun.Stale(folder, ["a\n", "b\n", "c\n", "d\n"]));
            File.WriteAllText(Path.Combine(folder, "time-gates.json"), "b\n");
            File.WriteAllText(Path.Combine(folder, "people-hours.json"), "c\n");
            File.WriteAllText(Path.Combine(folder, "door-hours.json"), "d\n");
            Assert.Empty(CalendarRun.Stale(folder, ["a\n", "b\n", "c\n", "d\n"]));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void AGetterTakenByItselfIsATest()
    {
        var f = new Code().Get(3, "IsCalendarBadWeather").IfFalse(3).Build("f");

        Assert.Equal(["bad weather"], Assert.Single(CalendarConditions.Read(f)).Tests);
    }

    [Fact]
    public void ACallsConstantArgumentsAreRead()
    {
        var f = new Code().Call("Func_CallField_MapID", 1, 21).Call("SeqCallEvent", "e99_001_001").Build("f");

        var calls = CalendarConditions.Calls(f);

        Assert.Equal([1, 21], calls[0].Arguments);
        Assert.Equal("SeqCallEvent", calls[1].Name);
        Assert.Equal(["e99_001_001"], calls[1].Arguments);
    }

    [Fact]
    public void APlayedSlotHoldsItsScenesFlagsDayLimitPlacesAndCalls()
    {
        var dawn = new Code().Call("init_everyday").Call("set_day_limit", 10).Call("BitOn", 0x20).Call("BitOff", 0x21)
            .Call("_wait_true_arg0").Build("day_12_yoake");
        var night = new Code().Call("common_yoru").Call("SeqCallEvent", "e99_001_001").Call("Func_CallField_MapID", 20, 7)
            .Build("day_11_yoru");

        var slots = CalendarSchedule.Read("schedule_01_06", [night, new Code().Build("day_12_gozen"), new Code().Call("x").Build("D4_asa"), dawn]);

        Assert.Equal(2, slots.Count);
        Assert.Equal((11, 5), (slots[0].Day, slots[0].Slot));
        Assert.Equal(["e99_001_001"], slots[0].Events);
        Assert.Equal(["map 20 position 7"], slots[0].Places);
        Assert.Equal(["common_yoru"], slots[0].Calls);
        Assert.Equal(10, slots[1].DayLimit);
        Assert.Equal([0x20], slots[1].On);
        Assert.Equal([0x21], slots[1].Off);
        Assert.Equal(["init_everyday"], slots[1].Calls);
    }

    [Fact]
    public void ASlotLoadsAFieldThroughItsScriptsFunctionsButNotBehindTheMorningCheck()
    {
        // schedule_01_06's shapes: day_13_hiru calls D4_hiru, which calls commonTraverlTerm_hiru, which calls
        // Func_CallField_MapID; commonTraverlTerm_asa calls it only when FldMorningIsNeed() says so.
        var term = new Code().Call("PrintLogSub", "hiru").Call("Func_CallField_MapID", 2, 4).Build("commonTraverlTerm_hiru");
        var wrapper = new Code().Call("commonTraverlTerm_hiru", 2, 4).Build("D4_hiru");
        var morning = new Code().Call("FldMorningIsNeed").Call("Func_CallField_MapID", 20, 1).Build("commonTraverlTerm_asa");
        var dawn = new Code().Call("common_asa").Call("commonTraverlTerm_asa", 20, 1).Build("day_13_asa");
        var day = new Code().Call("common_hiru").Call("D4_hiru").Build("day_13_hiru");
        var evening = new Code().Call("common_yoru").Call("SeqCallEvent", "e99_001_001").Build("day_13_yoru");

        var slots = CalendarSchedule.Read("schedule_01_06", [term, wrapper, morning, dawn, day, evening]);

        Assert.Equal([false, true, false], slots.Select(slot => slot.LoadsField));
        Assert.Contains("\"loadsField\": true", CalendarRun.ScheduleJson(slots), StringComparison.Ordinal);
    }

    [Fact]
    public void APeopleRowGivesItsNameFlagsAndCalendarBytes()
    {
        var table = People(Row("npc_a_01", "npc_a", 0xffff, 0x1184, [1, 0, 1, 1, 1, 1, 1, 1, 1, 0, 0]), Row("-", "-", 0xffff, 0xffff, new byte[11]));

        var person = Assert.Single(CalendarSchedule.People("f_0001_001", table)!);

        Assert.Equal(new PersonHours("f_0001_001", 0, "npc_a_01", "npc_a", null, 0x1184, "10", "11111", "1100"), person);
    }

    [Fact]
    public void BytesThatArentAPeopleTableAreRefused()
    {
        var table = People(Row("npc_a_01", "npc_a", 1, 2, new byte[11]));

        Assert.Null(CalendarSchedule.People("f", table.AsSpan(0, table.Length - 1)));
        var renamed = (byte[])table.Clone();
        renamed[5] = (byte)'X';
        Assert.Null(CalendarSchedule.People("f", renamed));
    }

    [Fact]
    public void ALibraryFunctionIsReadOnlyInTheLibrarysScript()
    {
        var shared = new Code().Get(3, "GetCalendarTime").Compare(3, 3).IfFalse(3).Build("Field_Shared");
        var library = new HashSet<string>(StringComparer.Ordinal) { "Field_Shared" };

        var gates = CalendarRun.Gates([("door/door_0001_001", [shared, Door()]), ("function/scriptFunction", [shared])], library);

        Assert.Equal([("door/door_0001_001", "DOOR_A"), ("function/scriptFunction", "Field_Shared")],
            gates.Select(g => (g.Script, g.Function)));
    }

    [Fact]
    public void TheFilesHoldFormatBuildSourceAndALinePerItem()
    {
        var gate = new TimeGate("door/door_0001_001", "DOOR_A", new(20, ["time == yoru", "0x10 on"], false));

        using var d = JsonDocument.Parse(CalendarRun.GatesJson([gate]));

        Assert.Equal(CalendarRun.Format, d.RootElement.GetProperty("format").GetInt32());
        Assert.Equal(RowWriter.Build, d.RootElement.GetProperty("build").GetString());
        Assert.Contains("--calendar", d.RootElement.GetProperty("source").GetString(), StringComparison.Ordinal);
        var line = Assert.Single(d.RootElement.GetProperty("gates").EnumerateArray().ToList());
        Assert.Equal("DOOR_A", line.GetProperty("function").GetString());
    }

    [Theory]
    [InlineData("--calendar")]
    [InlineData("--calendar", "a", "b")]
    [InlineData("--calendar", "a", "--sideways")]
    public void ARunWithoutOneFolderIsAUsageError(params string[] args)
    {
        var error = new StringWriter();

        var code = StoryFlagsCommand.Run(args, TextWriter.Null, error);

        Assert.Equal(2, code);
        Assert.Contains("--calendar", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ARunOnAFolderWithoutTheScriptsSaysSo()
    {
        var error = new StringWriter();

        var code = StoryFlagsCommand.Run(["--calendar", Path.GetTempPath()], TextWriter.Null, error);

        Assert.Equal(2, code);
        Assert.Contains("no extracted scheduler", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheCommittedCalendarIsForThisBuildAndFormat()
    {
        var folder = Path.Combine(Root(), CalendarRun.Folder);

        foreach (var file in CalendarRun.Files)
        {
            using var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, file)));
            Assert.Equal(CalendarRun.Format, d.RootElement.GetProperty("format").GetInt32());
            Assert.Equal(RowWriter.Build, d.RootElement.GetProperty("build").GetString());
        }
    }

    private static byte[] Row(string name, string script, int from, int until, byte[] bits)
    {
        var row = new byte[CalendarSchedule.RowSize];
        BinaryPrimitives.WriteUInt16LittleEndian(row.AsSpan(0x12), (ushort)from);
        BinaryPrimitives.WriteUInt16LittleEndian(row.AsSpan(0x14), (ushort)until);
        bits.CopyTo(row, 0x7e);
        Encoding.ASCII.GetBytes(name).CopyTo(row, 0xac);
        Encoding.ASCII.GetBytes(script).CopyTo(row, 0xec);
        return row;
    }

    private static byte[] People(params byte[][] rows)
    {
        var head = new byte[CalendarSchedule.RowsAt];
        "NPCTBL"u8.CopyTo(head);
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(8), rows.Length);
        return [.. head, .. rows.SelectMany(r => r)];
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
