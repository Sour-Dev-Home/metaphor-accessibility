using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The archetype an open details view switches to (#1917's census, battle's archetype change): after the
/// opening, tab names then another archetype's name say that name; the same archetype again, an opening, or a fetch
/// after another screen's cursor says nothing. Fetches in, announcements out; made-up text and serials only.</summary>
[Trait("Category", "Unit")]
public sealed class ArchetypeSwitchLineTests
{
    private const int TabFirst = 1142;
    private const int OpenSerial = TabFirst + 1;
    private const int ClassFirst = 1082;
    private const int SkillFirst = 6749;

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly ArchetypeSwitchLine line;

    public ArchetypeSwitchLineTests()
    {
        var serials = new MessageSerials(
        [
            new SerialRange("message/system/System_Message.msg", TabFirst, 2),
            new SerialRange(MessageSerials.ClassNames, ClassFirst, 2),
            new SerialRange(MessageSerials.SkillNames, SkillFirst, 1),
        ]);
        line = new ArchetypeSwitchLine(serials, announcer, new TextCleaner(TextCleanerRules.None));
        messages.ObserveFiles(serials);
        messages.ObserveSerials(line);
        Compile("EN/message/system/System_Message.msg", ("MainMenu_Skill_06", "Archetype"), ("System_Class_Detail", "Study"));
        Compile("EN/message/ClassName.msg", ("ClassName_01_01", "Seeker"), ("ClassName_02_01", "Warrior"));
        Compile("EN/message/system/Skill_Message_1.msg", ("SkillName_0", "Agi"));
    }

    private void Compile(string path, params (string Label, string Text)[] messagesInFile) =>
        messages.Compiled(new MessageFileCompiled(path, 21, string.Join("\n\n", messagesInFile.Select(message =>
            $"//--------\n@{message.Label}\n{{\n{message.Text}\n<WAIT>\n}}"))));

    private void Resolve(int serial, int flags) => messages.Resolved(new SerialResolved(serial, flags));

    // The tab names, a row's skill name, then the archetype's name, as an opening and a camp tab switch fetch them.
    private void Shows(int archetype)
    {
        Resolve(TabFirst, 6);
        Resolve(SkillFirst, 9);
        Resolve(ClassFirst + archetype, 9);
    }

    [Fact]
    public void ASwitchToAnotherArchetypeSaysItsName()
    {
        Resolve(OpenSerial, 8);
        Shows(0);
        Shows(1);

        var said = Assert.Single(announcer.Said);
        Assert.Equal("Warrior", said.Text);
        Assert.True(said.Interrupt);
    }

    [Fact]
    public void TheOpeningAndATabSwitchToTheSameArchetypeSayNothing()
    {
        Resolve(OpenSerial, 8);
        Shows(0);
        Shows(0);
        Resolve(OpenSerial, 8);
        Shows(1);

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void AnotherScreensCursorClosesTheView()
    {
        Resolve(OpenSerial, 8);
        Shows(0);
        line.Observe(new CursorInput(0xa0, 0x100, 0x1, Result: 1, Top: 0, Row: 0, Flags: 0x46,
            "BTL_SkillSelect@ope@ui@app", 3));
        Shows(1);

        Assert.Empty(announcer.Said);
    }
}
