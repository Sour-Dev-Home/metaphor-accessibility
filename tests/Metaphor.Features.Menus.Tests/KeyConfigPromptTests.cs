using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>Key Configuration's "press a key" prompt (#564): said when the game fetches it while the page has the focus,
/// once until the page's cursor runs again, and not when it is fetched again as a dialog over the page closes. Made-up
/// texts at the prompt serials.</summary>
[Trait("Category", "Unit")]
public sealed class KeyConfigPromptTests
{
    private const string KeyConfigPage = "ConfigMenuChoiceKeyConfig@ope@ui@app";
    private const string DialogClass = "YesNoChoiceSample@ope@ui@app";
    private const int ControllerPrompt = 0x2E1E;

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors = new();
    private readonly KeyConfigPrompt prompt;

    public KeyConfigPromptTests()
    {
        var serials = new MessageSerials([new SerialRange("message/system/System_Message_PC.msg", 0x2E1C, 3)]);
        messages.ObserveFiles(serials);
        var screens = new MenuScreens([new Screen("Key Configuration", KeyConfigPage), new Screen("Dialog", DialogClass)]);
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        prompt = new KeyConfigPrompt(serials, announcer, new TextCleaner(TextCleanerRules.None));
        screens.Observe(prompt);
        messages.ObserveSerials(prompt);
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message_PC.msg", 49, string.Join("\n\n",
            Label("Before"), Label("Press a key"), Label("Press a button"))));
    }

    private static string Label(string text) => $"//--------\n@Label_{text.Length}\n{{\n{text}\n<WAIT>\n}}";

    private void Cursor(string screenClass, int index = 0, long manager = 0xc0) =>
        cursors.Handled(new CursorInput(manager, ClassRva: 0x100, Command: 0x1, Result: 1, Top: index, Row: 0,
            Flags: 0x46, screenClass, Count: 23));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void ARebindsPromptIsSaidOnceWhenFetchedOnThePage()
    {
        Cursor(KeyConfigPage);

        messages.Resolved(new SerialResolved(ControllerPrompt, 9));
        messages.Resolved(new SerialResolved(ControllerPrompt, 9));

        Assert.Equal(["Press a button"], Said());
    }

    // #1753: Esc ends the rebind, and the cursor doesn't run until it moves, so the page is no longer waiting.
    [Fact]
    public void EscapeCancelsTheWaitAndTheNextPromptIsSaid()
    {
        Cursor(KeyConfigPage);
        messages.Resolved(new SerialResolved(ControllerPrompt, 9));
        Assert.True(prompt.Waiting);

        prompt.Keys([0x41]);
        Assert.True(prompt.Waiting);
        prompt.Keys([0x1B]);
        Assert.False(prompt.Waiting);

        messages.Resolved(new SerialResolved(ControllerPrompt, 9));
        Assert.True(prompt.Waiting);
        Assert.Equal(["Press a button", "Press a button"], Said());
    }

    [Fact]
    public void ThePromptIsSaidAgainAfterTheCursorRuns()
    {
        Cursor(KeyConfigPage);
        messages.Resolved(new SerialResolved(ControllerPrompt, 9));

        Cursor(KeyConfigPage, index: 1);
        messages.Resolved(new SerialResolved(ControllerPrompt - 1, 9));

        Assert.Equal(["Press a button", "Press a key"], Said());
    }

    // After No on the clash question the game waits for a key again, fetching the prompt as the dialog closes.
    [Fact]
    public void AFetchAsTheClashDialogOverThePageClosesIsSaid()
    {
        Cursor(KeyConfigPage);
        Cursor(DialogClass, manager: 0xd0);

        messages.Resolved(new SerialResolved(ControllerPrompt, 9));

        Assert.Equal(["Press a button"], Said());
    }

    // #1305: repeat must stay silent while the page waits for the key to bind.
    [Fact]
    public void ThePageIsWaitingFromThePromptUntilTheCursorRunsAgain()
    {
        Cursor(KeyConfigPage);
        Assert.False(prompt.Waiting);

        messages.Resolved(new SerialResolved(ControllerPrompt, 9));
        Assert.True(prompt.Waiting);

        Cursor(KeyConfigPage, index: 1);
        Assert.False(prompt.Waiting);
    }

    [Fact]
    public void APromptFetchedOffThePageIsNotWaiting()
    {
        Cursor("Other@test");

        messages.Resolved(new SerialResolved(ControllerPrompt, 9));

        Assert.False(prompt.Waiting);
    }

    [Fact]
    public void AFetchOnAnotherScreenIsNotSaid()
    {
        Cursor(KeyConfigPage);
        Cursor("Other@test", manager: 0xd0);
        Cursor(DialogClass, manager: 0xe0);

        messages.Resolved(new SerialResolved(ControllerPrompt, 9));

        Assert.Empty(Said());
    }

    [Fact]
    public void AnotherSerialIsNotSaid()
    {
        Cursor(KeyConfigPage);

        messages.Resolved(new SerialResolved(0x2E1C, 9));

        Assert.Empty(Said());
    }
}
