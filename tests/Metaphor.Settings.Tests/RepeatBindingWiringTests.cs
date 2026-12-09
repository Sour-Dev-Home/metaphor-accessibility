using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Composition;
using Metaphor.Core.Messages;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>The repeat binding's menu and loot lines, composed as the mod composes them (#1305, #1753, #1756): the
/// menus' row memory tapped into the speech, Key Configuration's wait blocking it, and each line behind its own
/// setting. Each fails if its wiring in the modules is removed.</summary>
[Trait("Category", "Unit")]
public sealed class RepeatBindingWiringTests
{
    private const int X = 0x8000;
    private const int PromptSerial = 0x2E1E;
    private const int Escape = 0x1B;
    private const string RowOn = "\"repeatRow\": true";

    private readonly RecordingAnnouncer announcer = new();

    // The menu-keys tip is heard already: saying it writes the settings file, which these tests have none of.
    private (ComposedMod Composed, InputFrame Frame) Compose(string speech)
    {
        var composed = ModCompositionTests.Compose(
            announcer, settingsFile: "{ \"tipsHeard\": [\"menu-keys\"], \"speech\": { " + speech + " } }");
        composed.Screens.MenusRead(open: true);
        return (composed, new InputFrame(new Game(), composed.Screens, [.. composed.Context.Controls], null, null, null));
    }

    private static void KeyConfigRow(ComposedMod composed, int index) =>
        composed.Cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, 0x1, Result: 1, Top: index, Row: 0, Flags: 0x46,
            SettingsPages.KeyConfigClass, Count: 23));

    private static void Press(InputFrame frame, int buttons)
    {
        frame.Pad(0, buttons, made: true);
        frame.Pad(0, 0, made: true);
    }

    [Fact]
    public void XOnAKeyConfigurationRowSaysTheRowAgainAndTheGameStillGetsIt()
    {
        var (composed, frame) = Compose(RowOn);
        KeyConfigRow(composed, 3);
        var row = announcer.Said[^1].Text;
        var before = announcer.Said.Count;

        Assert.Equal(X, frame.Pad(0, X, made: true).Buttons);

        Assert.Equal(before + 1, announcer.Said.Count);
        Assert.Equal(row, announcer.Said[^1].Text);
    }

    private static void SkillRow(ComposedMod composed, string screenClass, int index) =>
        composed.Cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, 0x1, Result: 1, Top: index, Row: 0, Flags: 0x46,
            screenClass, Count: 4));

    // #1761: the camp Skill screen speaks through its own output, which the module taps for the repeat's row memory.
    [Theory]
    [InlineData("SkillSelectChoice@ope@ui@app")]
    [InlineData("SkillCharaSelChoice@ope@ui@app")]
    public void XOnASkillScreenRowSaysTheRowAgainAndNothingOnceTheMenuCloses(string screenClass)
    {
        var (composed, frame) = Compose(RowOn + ", \"skillMenu\": true");
        SkillRow(composed, screenClass, 1);
        var row = announcer.Said[^1].Text;
        var before = announcer.Said.Count;

        Press(frame, X);

        Assert.Equal(before + 1, announcer.Said.Count);
        Assert.Equal(row, announcer.Said[^1].Text);

        composed.Screens.MenusRead(open: false);
        before = announcer.Said.Count;
        Press(frame, X);

        Assert.Equal(before, announcer.Said.Count);
    }

    [Fact]
    public void TheRepeatSaysNothingWhileKeyConfigurationWaitsForAKeyUntilEscapeCancels()
    {
        var (composed, frame) = Compose(RowOn);
        KeyConfigRow(composed, 3);
        composed.Events.Resolved(new SerialResolved(PromptSerial, 9));
        var waiting = announcer.Said.Count;

        Press(frame, X);

        Assert.Equal(waiting, announcer.Said.Count);

        frame.Keys([Escape]);
        frame.Keys([]);
        Press(frame, X);

        Assert.Equal(waiting + 1, announcer.Said.Count);
    }

    [Fact]
    public void TheRowIsNotSaidAgainWhileItsSettingIsOff()
    {
        var (composed, frame) = Compose("\"repeatLoot\": true, \"repeatRow\": false");
        KeyConfigRow(composed, 3);
        var before = announcer.Said.Count;

        Press(frame, X);

        Assert.Equal(before, announcer.Said.Count);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ALootDescriptionIsSaidAgainOnlyWhileItsSettingIsOn(bool repeatLoot, int repeats)
    {
        var (composed, frame) = Compose(
            "\"itemGetNotice\": true, \"repeatLoot\": " + (repeatLoot ? "true" : "false"));
        // The file's message count is the pinned range's, or the serials keep none of it.
        var descriptions = Enumerable.Range(0, 833).Select(n => $"//--------\n@ItemText_Made_{n}\n{{\nMade description.\n}}");
        composed.Events.Compiled(new MessageFileCompiled(
            "EN/" + MessageSerials.ItemDescriptions, 1, string.Join("\n\n", descriptions)));
        composed.Context.ItemGetWindows.Opened();
        composed.Events.Resolved(new SerialResolved(5916, ItemGetNotice.DescriptionFlags));
        var said = announcer.Said.Count;
        Assert.Contains(announcer.Said, line => line.Text == "Made description.");

        Press(frame, X);

        Assert.Equal(said + repeats, announcer.Said.Count);
    }

    private sealed class Game : IGameInputState
    {
        public long? DialogueWindow() => null;

        public bool MenusOpen() => true;
    }
}
