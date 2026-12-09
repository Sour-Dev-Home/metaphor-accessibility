using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Settings.Tests;

/// <summary>A yes/no opened under a message-window line says that line as its question, composed as the mod composes
/// it (#1578): the menus' window question fed the shown lines and the window reads, and the repeat binding's row. As in
/// the 2026-12-08 battle prompt, the window holds the line as the yes/no opens and reads empty just after. Fails if
/// that wiring in the menus' module is removed. Made-up message text only.</summary>
[Trait("Category", "Unit")]
public sealed class YesNoQuestionWiringTests
{
    private const int X = 0x8000;
    private const string YesNoClass = "YesNoChoiceSample@ope@ui@app";

    private readonly RecordingAnnouncer announcer = new();
    private readonly Game game = new();

    [Fact]
    public void AYesNoUnderAWindowLineSaysItThenTheRowAndXSaysBothAgain()
    {
        var composed = ModCompositionTests.Compose(
            announcer, settingsFile: "{ \"tipsHeard\": [\"menu-keys\"], \"speech\": { \"repeatRow\": true } }");
        var frame = new InputFrame(game, composed.Screens, [.. composed.Context.Controls], null, null, null);
        composed.Events.Compiled(new MessageFileCompiled(
            "EN/message/system/System_Message.msg", 6, "@System_Choice_YESNO SEL 0\n{\nAye\nNay\n<WAIT>\n}"));
        composed.Events.Compiled(new MessageFileCompiled(
            "EN/message/battle/test.msg", 7, "@MES_TEST_002\n{\nJump in?\n<WAIT>\n}"));
        game.Window = 0x3e214d0;
        composed.Events.Shown(new LineShown(0, MessageLibrary.LabelHash("MES_TEST_002")));
        frame.Pad(0, 0, made: true);

        composed.Cursors.Handled(new CursorInput(
            0xa0, ClassRva: 0x100, 0x1, Result: 1, Top: 0, Row: 0, Flags: 0x46, YesNoClass, Count: 2));
        Assert.Equal("Jump in? Aye, 1 of 2", announcer.Said[^1].Text);

        game.Window = 0;
        frame.Pad(0, 0, made: true);
        var before = announcer.Said.Count;
        frame.Pad(0, X, made: true);
        frame.Pad(0, 0, made: true);

        Assert.Equal(before + 1, announcer.Said.Count);
        Assert.Equal("Jump in? Aye, 1 of 2", announcer.Said[^1].Text);

        // After a move, the repeat still says the question before the row.
        composed.Cursors.Handled(new CursorInput(
            0xa0, ClassRva: 0x100, 0x1, Result: 1, Top: 1, Row: 0, Flags: 0x46, YesNoClass, Count: 2));
        Assert.Equal("Nay, 2 of 2", announcer.Said[^1].Text);
        frame.Pad(0, X, made: true);
        frame.Pad(0, 0, made: true);

        Assert.Equal("Jump in? Nay, 2 of 2", announcer.Said[^1].Text);
    }

    // The 2026-12-09 release replay: two battle event lines, then the yes/no, whose question is the event's confirm
    // label (docs/findings/battle-event-confirm-question-static.md), not the last line.
    [Fact]
    public void ABattleEventYesNoSaysItsConfirmQuestionAndXSaysItAgain()
    {
        var composed = ModCompositionTests.Compose(
            announcer, settingsFile: "{ \"tipsHeard\": [\"menu-keys\"], \"speech\": { \"repeatRow\": true } }");
        var frame = new InputFrame(game, composed.Screens, [.. composed.Context.Controls], null, null, null);
        composed.Events.Compiled(new MessageFileCompiled(
            "EN/message/system/System_Message.msg", 6, "@System_Choice_YESNO SEL 0\n{\nAye\nNay\n<WAIT>\n}"));
        composed.Events.Compiled(new MessageFileCompiled(
            "EN/message/system/CommandBattle_Message.msg", 7, "@CommandBattle_GALICAText_02\n{\nSend help?\n<WAIT>\n}"));
        composed.Events.Compiled(new MessageFileCompiled(
            "EN/message/battle/event/BE_0602.msg", 8,
            "@MES_BE_0602_004_000\n{\nWatch out.\n<WAIT>\n}\n\n@MES_BE_0602_005_000\n{\nCan I go?\n<WAIT>\n}"));
        game.Window = 0x3e214d0;
        composed.Events.Shown(new LineShown(0, MessageLibrary.LabelHash("MES_BE_0602_004_000")));
        composed.Events.Shown(new LineShown(0, MessageLibrary.LabelHash("MES_BE_0602_005_000")));
        frame.Pad(0, 0, made: true);

        composed.Cursors.Handled(new CursorInput(
            0xa0, ClassRva: 0x100, 0x1, Result: 1, Top: 0, Row: 0, Flags: 0x46, YesNoClass, Count: 2));
        Assert.Equal("Send help? Aye, 1 of 2", announcer.Said[^1].Text);

        game.Window = 0;
        frame.Pad(0, 0, made: true);
        frame.Pad(0, X, made: true);
        frame.Pad(0, 0, made: true);

        Assert.Equal("Send help? Aye, 1 of 2", announcer.Said[^1].Text);
    }

    private sealed class Game : IGameInputState
    {
        public long? Window { get; set; }

        public long? DialogueWindow() => Window;

        public bool MenusOpen() => false;
    }
}
