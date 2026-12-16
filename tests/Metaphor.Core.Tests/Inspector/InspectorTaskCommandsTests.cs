using System.Text;
using Metaphor.Core.Inspector;

namespace Metaphor.Core.Tests.Inspector;

/// <summary>The inspector's <c>tasks</c> and <c>taskchanges</c> (#2058) against a byte array standing in for memory, laid
/// out as docs/findings/engine-task-list-static.md gives it. Everything outside the array is unreadable.</summary>
[Trait("Category", "Unit")]
public sealed class InspectorTaskCommandsTests
{
    private const long Base = 0x140000000;
    private const long Updating = Base + 0x110;
    private const long Waiting = Base + 0x100;
    private const int FirstTask = 0x1000;
    private const int TaskSize = 0x100;
    private const int NameInTask = 0xc0;

    private readonly byte[] memory = new byte[0x60000];

    // Runs before each read with how many came before it, standing in for the game's own thread.
    private Action<int>? game;
    private int reads;

    private InspectorCommands Commands(long? taskList = Updating) => new(Base, memory.Length, (address, buffer) =>
    {
        game?.Invoke(reads++);
        if (address < Base || address - Base > memory.Length - buffer.Length)
        {
            return false;
        }
        memory.AsSpan((int)(address - Base), buffer.Length).CopyTo(buffer);
        return true;
    }, taskList);

    private static long At(int slot) => Base + FirstTask + (slot * TaskSize);

    private void Put(long address, long value) => BitConverter.GetBytes(value).CopyTo(memory, address - Base);

    /// <summary>Puts a task in <paramref name="slot"/>, its engine number the slot's unless given, its name beside it.</summary>
    private void Task(int slot, string name, long? uid = null, int state = 2)
    {
        memory.AsSpan((int)(At(slot) - Base), TaskSize).Clear();
        Put(At(slot), state);
        Put(At(slot) + 0x18, At(slot) + NameInTask);
        Put(At(slot) + 0xb0, uid ?? slot + 1);
        Encoding.Latin1.GetBytes(name).CopyTo(memory, At(slot) + NameInTask - Base);
    }

    private void Link(long start, int next, int back, params int[] slots)
    {
        Put(start, slots is [] ? 0 : At(slots[0]));
        for (var i = 0; i < slots.Length; i++)
        {
            Put(At(slots[i]) + back, i == 0 ? 0 : At(slots[i - 1]));
            Put(At(slots[i]) + next, i == slots.Length - 1 ? 0 : At(slots[i + 1]));
        }
    }

    private void Update(params int[] slots) => Link(Updating, 0x78, 0x80, slots);

    private void Wait(params int[] slots) => Link(Waiting, 0x68, 0x70, slots);

    [Fact]
    public void TasksNamesTheUpdatingAndTheWaitingOnesInOrder()
    {
        Task(0, "Field Main");
        Task(1, "Camp Task");
        Task(2, "[Load] Task", state: 1);
        Update(0, 1);
        Wait(2);

        Assert.Equal("ok 3 tasks: \"Camp Task\" \"Field Main\" \"[Load] Task\"", Commands().Respond("tasks"));
    }

    [Fact]
    public void TasksOfTheSameNameAreCountedOnce()
    {
        Task(0, "Effect");
        Task(1, "Effect");
        Update(0, 1);

        Assert.Equal("ok 2 tasks: \"Effect\" x2", Commands().Respond("tasks"));
    }

    [Fact]
    public void AnEmptyListIsNoTasks() => Assert.Equal("ok 0 tasks:", Commands().Respond("tasks"));

    [Fact]
    public void TaskChangesNamesWhatStartedAndEndedSinceTheLastList()
    {
        Task(0, "Field Main");
        Task(1, "Prompt");
        Task(2, "Camp Task");
        Update(0, 1);
        var commands = Commands();
        commands.Respond("tasks");

        Update(2, 0);
        Assert.Equal("ok +\"Camp Task\" -\"Prompt\"", commands.Respond("taskchanges"));
        Assert.Equal("ok", commands.Respond("taskchanges"));
        Update(0);
        Assert.Equal("ok -\"Camp Task\"", commands.Respond("taskchanges"));
    }

    [Fact]
    public void ATaskThatEndedAndStartedAgainUnderItsNameIsAChange()
    {
        Task(0, "Menu", uid: 5);
        Update(0);
        var commands = Commands();
        commands.Respond("tasks");

        Task(0, "Menu", uid: 6);
        Assert.Equal("ok +\"Menu\" -\"Menu\"", commands.Respond("taskchanges"));
    }

    // That the engine never gives an id twice isn't verified, so two tasks with one id still count as two.
    [Fact]
    public void ANewTaskWithAnIdAlreadyInUseIsStillAChange()
    {
        Task(0, "Field Main", uid: 0);
        Task(1, "Menu", uid: 0);
        Update(0);
        var commands = Commands();
        commands.Respond("tasks");

        Update(0, 1);
        Assert.Equal("ok +\"Menu\"", commands.Respond("taskchanges"));
    }

    [Fact]
    public void AWaitingTaskThatStartsUpdatingIsNotAChange()
    {
        Task(0, "Menu", state: 1);
        Wait(0);
        var commands = Commands();
        commands.Respond("tasks");

        Task(0, "Menu");
        Wait();
        Update(0);
        Assert.Equal("ok", commands.Respond("taskchanges"));
    }

    [Fact]
    public void TaskChangesBeforeAnyListSaysToRunTasks() =>
        Assert.Equal("err no task list to compare; run tasks first", Commands().Respond("taskchanges"));

    [Fact]
    public void AFailedReadKeepsTheListToCompareWith()
    {
        Task(0, "Field Main");
        Task(1, "Camp Task");
        Update(0);
        var commands = Commands();
        commands.Respond("tasks");

        Put(Updating, 0x10);
        Assert.StartsWith("err ", commands.Respond("taskchanges"), StringComparison.Ordinal);
        Update(0, 1);
        Assert.Equal("ok +\"Camp Task\"", commands.Respond("taskchanges"));
    }

    [Theory]
    [InlineData("tasks")]
    [InlineData("taskchanges now")]
    [InlineData("tasks 1")]
    public void WithoutALocatedListOrWithArgumentsNothingIsRead(string line)
    {
        var response = Commands(taskList: null).Respond(line);

        Assert.StartsWith("err ", response, StringComparison.Ordinal);
        Assert.Equal(0, reads);
    }

    [Fact]
    public void AnUnreadableStartIsAnError() =>
        Assert.Equal("err the task list's start is unreadable", Commands(taskList: 0x20).Respond("tasks"));

    [Fact]
    public void ABadPointerInTheListIsAnError()
    {
        Task(0, "Field Main");
        Update(0);
        Put(At(0) + 0x78, 0x1234);

        Assert.Equal("err unreadable task at 0x1234", Commands().Respond("tasks"));
    }

    [Fact]
    public void AListThatLoopsIsAnError()
    {
        Task(0, "A");
        Task(1, "B");
        Update(0, 1);
        Put(At(1) + 0x78, At(0));

        Assert.Equal($"err the task list loops at 0x{At(0):x}", Commands().Respond("tasks"));
    }

    [Fact]
    public void AListLongerThanTheLimitIsAnError()
    {
        for (var i = 0; i <= TaskList.MaxTasks; i++)
        {
            Task(i, "T");
        }
        Update([.. Enumerable.Range(0, TaskList.MaxTasks)]);
        Assert.Equal($"ok {TaskList.MaxTasks} tasks: \"T\" x{TaskList.MaxTasks}", Commands().Respond("tasks"));

        Update([.. Enumerable.Range(0, TaskList.MaxTasks + 1)]);
        Assert.Equal($"err more than {TaskList.MaxTasks} tasks", Commands().Respond("tasks"));
    }

    [Fact]
    public void MemoryThatDoesNotLinkBackIsNotATask()
    {
        Task(0, "A");
        Task(1, "B");
        Update(0, 1);
        Put(At(1) + 0x80, At(1));

        Assert.Equal($"err not a task at 0x{At(1):x}", Commands().Respond("tasks"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void MemoryWithoutATasksStateIsNotATask(int state)
    {
        Task(0, "A", state: state);
        Update(0);

        Assert.Equal($"err not a task at 0x{At(0):x}", Commands().Respond("tasks"));
    }

    [Theory]
    [InlineData(0L, "(no name)")]
    [InlineData(0x10L, "(unreadable name)")]
    public void ATaskWithoutAReadableNameIsStillListed(long namePointer, string shown)
    {
        Task(0, "A");
        Update(0);
        Put(At(0) + 0x18, namePointer);

        Assert.Equal($"ok 1 tasks: \"{shown}\"", Commands().Respond("tasks"));
    }

    [Fact]
    public void ABadNameIsCleanedAndCut()
    {
        Task(0, "a\"b\n\u0083\u007f");
        Task(1, "");
        Put(At(1) + 0x18, Base + 0x50000);
        memory.AsSpan(0x50000, 0x1000).Fill((byte)'z');
        Update(0, 1);

        Assert.Equal(
            $"ok 2 tasks: \"a'b???\" \"{new string('z', TaskList.MaxNameLength)}...\"", Commands().Respond("tasks"));
    }

    [Fact]
    public void ALongReplyIsCutAndCountsTheRest()
    {
        const int Count = 500;
        for (var i = 0; i < Count; i++)
        {
            Task(i, $"Task {i:d3} {new string('n', 40)}");
        }
        var commands = Commands();
        commands.Respond("tasks");
        Update([.. Enumerable.Range(0, Count)]);

        var response = commands.Respond("taskchanges");

        Assert.True(response.Length <= InspectorCommands.MaxTaskText, $"{response.Length} characters");
        var named = response.Split("+\"").Length - 1;
        Assert.EndsWith($" +({Count - named} more names)", response, StringComparison.Ordinal);
    }

    // The task moves between the reads of the two lists, so the first walk finds it in neither, without any error.
    [Fact]
    public void ATaskThatMovesDuringTheWalkIsNotMissed()
    {
        Task(0, "Menu", state: 1);
        Wait(0);
        game = read =>
        {
            if (read == 1)
            {
                Task(0, "Menu");
                Wait();
                Update(0);
            }
        };

        Assert.Equal("ok 1 tasks: \"Menu\"", Commands().Respond("tasks"));
    }

    [Fact]
    public void ABreakSeenMidChangeIsReadAgain()
    {
        Task(0, "A");
        Task(1, "B");
        Update(0, 1);
        Put(At(1) + 0x80, 0);
        game = read =>
        {
            if (read == 6)
            {
                Update(0, 1);
            }
        };

        Assert.Equal("ok 2 tasks: \"A\" \"B\"", Commands().Respond("tasks"));
    }

    [Fact]
    public void AListThatNeverSettlesIsAnError()
    {
        Task(0, "A");
        Update(0);
        game = read => Put(At(0) + 0xb0, read);

        Assert.Equal("err the task list kept changing; ask again", Commands().Respond("tasks"));
    }
}
