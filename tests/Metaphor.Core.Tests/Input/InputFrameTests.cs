using Metaphor.Core.Input;
using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Input;

/// <summary>The per-frame input rules (#301) with stand-in controls: the frame reads the game state, hands each read to
/// the menu controls and then the dialogue controls, and hands the game only input it read. The replays in
/// Metaphor.Input.Tests run it with the real controls.</summary>
[Trait("Category", "Unit")]
public sealed class InputFrameTests
{
    private const int A = 0x1000;
    private const int B = 0x2000;

    private readonly Game game = new();
    private readonly MenuScreens screens = new([]);
    private readonly Controls menus = new();
    private readonly WindowControls dialogue = new();

    private InputFrame Frame() => new(game, screens, menus, dialogue);

    private sealed class Game : IGameInputState
    {
        public long? Window { get; set; }

        public bool Open { get; set; }

        public long? DialogueWindow() => Window;

        public bool MenusOpen() => Open;
    }

    private class Controls : IInputControls
    {
        public Func<int, int> OnPad { get; set; } = buttons => buttons;

        public Func<IReadOnlyList<int>, IReadOnlyList<int>> OnKeys { get; set; } = keys => keys;

        public List<string> Seen { get; } = [];

        public int Pad(int pad, int buttons, bool made)
        {
            Seen.Add($"pad {pad} 0x{buttons:x} {made}");
            return OnPad(buttons);
        }

        public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
        {
            Seen.Add($"keys {string.Join(",", keys)}");
            return OnKeys(keys);
        }
    }

    private sealed class WindowControls : Controls, IWindowInputControls
    {
        public List<long?> WindowReads { get; } = [];

        public void WindowRead(long? currentMessage) => WindowReads.Add(currentMessage);
    }

    private sealed class Watcher : IKeyWatcher, IPadWatcher
    {
        public List<string> Seen { get; } = [];

        public void Keys(IReadOnlyList<int> keys) => Seen.Add(string.Join(",", keys));

        public void Pad(int pad, int buttons, bool made) => Seen.Add($"pad {pad} 0x{buttons:x} {made}");
    }

    private sealed class Block : IInputBlock
    {
        public bool BlocksPad { get; set; }

        public bool BlocksKeys { get; set; }

        public bool BlocksMouse { get; set; }
    }

    // #754: while the settings menu is open the controls still take each read, so the menu hears its keys, but the
    // game gets nothing, the keyboard's fixed keys included.
    [Fact]
    public void WhileBlockedTheControlsTakeEachReadAndTheGameGetsNothing()
    {
        var block = new Block { BlocksPad = true, BlocksKeys = true };
        var frame = new InputFrame(game, screens, [menus, dialogue], null, null, null, block: block);

        var keys = frame.Keys([0x1B, 0x26]);
        var pad = frame.Pad(0, A | B, made: true);

        Assert.Equal(["keys 27,38", "pad 0 0x3000 True"], menus.Seen);
        Assert.Empty(keys.Keys);
        Assert.True(keys.Blocked);
        Assert.Equal(0, pad.Buttons);
        Assert.Equal(A, frame.Pad(0, A, made: false).Buttons);
        block.BlocksPad = block.BlocksKeys = false;
        Assert.False(frame.Keys([0x1B]).Blocked);
        Assert.Equal(A, frame.Pad(0, A, made: true).Buttons);
    }

    // #1324: on Key Configuration the game waits for a button to assign, so every button reaches it and no control
    // takes the read; on another screen the controls hold their buttons back as usual.
    [Theory]
    [InlineData(SettingsPages.KeyConfigClass, 0x0004, 0x0004)]
    [InlineData(SettingsPages.KeyConfigClass, 0x0004 | 0x8000 | 0x0800, 0x0004 | 0x8000 | 0x0800)]
    [InlineData("TitleMenu@ope@ui@app", 0x0004, 0)]
    public void KeyConfigurationHandsEveryButtonToTheGame(string screenClass, int buttons, int expected)
    {
        var known = new MenuScreens([new Screen("Screen", screenClass)]);
        game.Open = true;
        known.MenusRead(true);
        known.Observe(new CursorInput(0xa0, 0x100, 1, 1, 0, 0, 0x46, screenClass));
        var hiding = new Controls { OnPad = _ => 0 };
        var frame = new InputFrame(game, known, [hiding], null, null, null);

        Assert.Equal(expected, frame.Pad(0, buttons, made: true).Buttons);
        Assert.Equal(expected == 0 ? 1 : 0, hiding.Seen.Count);
    }

    // #1756: a control that only listens hears the read on Key Configuration and the game still gets every button;
    // off that screen the read goes to Pad as usual, not to the listener.
    [Theory]
    [InlineData(SettingsPages.KeyConfigClass, 1, 0x8000)]
    [InlineData("TitleMenu@ope@ui@app", 0, 0)]
    public void KeyConfigurationReadsReachListeningControls(string screenClass, int heard, int expected)
    {
        var known = new MenuScreens([new Screen("Screen", screenClass)]);
        game.Open = true;
        known.MenusRead(true);
        known.Observe(new CursorInput(0xa0, 0x100, 1, 1, 0, 0, 0x46, screenClass));
        var listener = new Listener { OnPad = _ => 0 };
        var frame = new InputFrame(game, known, [listener], null, null, null);

        Assert.Equal(expected, frame.Pad(0, 0x8000, made: true).Buttons);
        Assert.Equal(heard, listener.Heard.Count);
    }

    private sealed class Listener : Controls, IKeyConfigPadControls
    {
        public List<int> Heard { get; } = [];

        public void KeyConfigPad(int pad, int buttons) => Heard.Add(buttons);
    }

    // #1086: typed text reaches the game as window messages, not through the keyboard read, so while the settings
    // menu keeps the keys a character message is kept too; other messages, and characters once it closes, pass.
    [Theory]
    [InlineData(0x102)] // WM_CHAR
    [InlineData(0x103)] // WM_DEADCHAR
    [InlineData(0x106)] // WM_SYSCHAR
    [InlineData(0x107)] // WM_SYSDEADCHAR
    [InlineData(0x109)] // WM_UNICHAR
    [InlineData(0x286)] // WM_IME_CHAR
    [InlineData(0x7_0000_0102)] // WM_CHAR with the register's undefined upper half set (rule 9)
    public void WhileBlockedTheGameGetsNoTypedCharacter(long message)
    {
        var block = new Block { BlocksKeys = true };
        var frame = new InputFrame(game, screens, [menus, dialogue], null, null, null, block: block);

        Assert.False(frame.PassesWindowMessage(message));
        block.BlocksKeys = false;
        Assert.True(frame.PassesWindowMessage(message));
    }

    [Theory]
    [InlineData(0x100)] // WM_KEYDOWN
    [InlineData(0x101)] // WM_KEYUP
    [InlineData(0x10)] // WM_CLOSE
    [InlineData(0x201)] // WM_LBUTTONDOWN: the pad and keys block keeps no mouse
    public void WhileBlockedOtherWindowMessagesPass(long message)
    {
        var frame = new InputFrame(
            game, screens, [menus], null, null, null, block: new Block { BlocksPad = true, BlocksKeys = true });

        Assert.True(frame.PassesWindowMessage(message));
    }

    [Fact]
    public void WithoutABlockEveryWindowMessagePasses() => Assert.True(Frame().PassesWindowMessage(0x102));

    // #1154: the PC field attack is a mouse button, which only the window's messages carry.
    [Theory]
    [InlineData(0x201, MouseButton.Left)] // WM_LBUTTONDOWN
    [InlineData(0x203, MouseButton.Left)] // WM_LBUTTONDBLCLK
    [InlineData(0x204, MouseButton.Right)] // WM_RBUTTONDOWN
    [InlineData(0x206, MouseButton.Right)] // WM_RBUTTONDBLCLK
    [InlineData(0x207, MouseButton.Middle)] // WM_MBUTTONDOWN
    [InlineData(0x1_0000_0204, MouseButton.Right)] // only the low 32 bits are the message
    public void AMouseButtonPressReachesTheMouseControlsAndTheGame(long message, MouseButton button)
    {
        var mouse = new Mouse();
        var frame = new InputFrame(game, screens, [menus, mouse], null, null, null);

        Assert.True(frame.PassesWindowMessage(message));
        Assert.Equal([button], mouse.Pressed);
    }

    // #2160: a left click on a held movie resumed it through the game's own step (2026-12-18 session), so while the
    // block keeps the mouse no button press reaches the game; the mod's mouse controls still hear it.
    [Theory]
    [InlineData(0x201)] // WM_LBUTTONDOWN
    [InlineData(0x203)] // WM_LBUTTONDBLCLK
    [InlineData(0x204)] // WM_RBUTTONDOWN
    [InlineData(0x206)] // WM_RBUTTONDBLCLK
    [InlineData(0x207)] // WM_MBUTTONDOWN
    [InlineData(0x209)] // WM_MBUTTONDBLCLK
    [InlineData(0x20B)] // WM_XBUTTONDOWN
    [InlineData(0x20D)] // WM_XBUTTONDBLCLK
    [InlineData(0x1_0000_0201)] // only the low 32 bits are the message
    public void WhileTheBlockKeepsTheMouseNoButtonPressReachesTheGame(long message)
    {
        var block = new Block { BlocksMouse = true };
        var mouse = new Mouse();
        var frame = new InputFrame(game, screens, [menus, mouse], null, null, null, block: block);

        Assert.False(frame.PassesWindowMessage(message));
        Assert.Equal(MouseButtons.Down((uint)message) is null ? 0 : 1, mouse.Pressed.Count);
        block.BlocksMouse = false;
        Assert.True(frame.PassesWindowMessage(message));
    }

    // A button let go, the pointer's moves and the keys still pass, so a press made before the block is let go.
    [Theory]
    [InlineData(0x202)] // WM_LBUTTONUP
    [InlineData(0x20C)] // WM_XBUTTONUP
    [InlineData(0x200)] // WM_MOUSEMOVE
    [InlineData(0x20A)] // WM_MOUSEWHEEL
    [InlineData(0x100)] // WM_KEYDOWN
    public void WhileTheBlockKeepsTheMouseOtherMessagesPass(long message)
    {
        var frame = new InputFrame(game, screens, [menus], null, null, null, block: new Block { BlocksMouse = true });

        Assert.True(frame.PassesWindowMessage(message));
    }

    [Theory]
    [InlineData(0x202)] // WM_LBUTTONUP
    [InlineData(0x205)] // WM_RBUTTONUP
    [InlineData(0x200)] // WM_MOUSEMOVE
    [InlineData(0x100)] // WM_KEYDOWN
    public void OtherWindowMessagesPressNoMouseButton(long message)
    {
        var mouse = new Mouse();
        var frame = new InputFrame(game, screens, [mouse], null, null, null);

        Assert.True(frame.PassesWindowMessage(message));
        Assert.Empty(mouse.Pressed);
    }

    private sealed class Mouse : IInputControls, IMouseControls
    {
        public List<MouseButton> Pressed { get; } = [];

        public int Pad(int pad, int buttons, bool made) => buttons;

        public IReadOnlyList<int> Keys(IReadOnlyList<int> keys) => keys;

        public void MouseDown(MouseButton button) => Pressed.Add(button);
    }

    // #1086: a key watcher speaks for the game's screen (the name entry's Enter hint), so while the settings menu
    // already keeps the keys it hears none; the read that opens the menu still reaches it.
    [Fact]
    public void WhileBlockedAKeyWatcherHearsNothing()
    {
        var watcher = new Watcher();
        var block = new Block();
        menus.OnKeys = keys =>
        {
            block.BlocksKeys = true;
            return keys;
        };
        var frame = new InputFrame(game, screens, [menus], watcher, null, null, block: block);

        frame.Keys([0x71]);
        frame.Keys([0x0D]);

        Assert.Equal(["113"], watcher.Seen);
        Assert.Equal(["keys 113", "keys 13"], menus.Seen);
    }

    // #597: the mark key works on every screen, so its controls take each read before the menus', and what they drop
    // reaches neither the menus nor the game.
    [Fact]
    public void TheReportControlsTakeEachReadFirst()
    {
        var report = new Controls { OnKeys = keys => [.. keys.Where(key => key != 0x77)], OnPad = buttons => buttons & ~A };
        var frame = new InputFrame(game, screens, menus, dialogue, InputFrame.NoControls, report: report);

        var keys = frame.Keys([0x77, 0x0D]);
        var pad = frame.Pad(0, A | B, made: true);

        Assert.Equal([0x0D], keys.Keys);
        Assert.Equal(["keys 13", "pad 0 0x2000 True"], menus.Seen);
        Assert.Equal(B, pad.Buttons);
    }

    // #784: the feature modules' controls as one ordered list: each read reaches them in turn, each handed what the
    // one before left, and every control that takes window reads gets each one.
    [Fact]
    public void AListOfControlsTakesEachReadInItsOrder()
    {
        var first = new Controls { OnKeys = keys => [.. keys.Where(key => key != 1)], OnPad = buttons => buttons & ~A };
        var second = new WindowControls();
        var third = new WindowControls { OnKeys = keys => [.. keys.Where(key => key != 2)] };
        game.Window = 7;
        var frame = new InputFrame(game, screens, [first, second, third], null, null, null);

        var keys = frame.Keys([1, 2, 3]);
        var pad = frame.Pad(0, A | B, made: true);

        Assert.Equal([3], keys.Keys);
        Assert.Equal(["keys 2,3", "pad 0 0x2000 True"], second.Seen);
        Assert.Equal(["keys 2,3", "pad 0 0x2000 True"], third.Seen);
        Assert.Equal(B, pad.Buttons);
        Assert.Equal([7L, 7L], second.WindowReads);
        Assert.Equal([7L, 7L], third.WindowReads);
    }

    // #807: typing a name at new game fired the reader (T) and repeat (R) keys. While the game takes typed text, the
    // keys that type a character reach no control and still reach the game; F8 (the mark key) works as before.
    [Fact]
    public void WhileTextIsTypedTheCharacterKeysReachNoControlButReachTheGame()
    {
        const int T = 0x54, R = 0x52, Digit = 0x31, Bracket = 0xDB, F8 = 0x77;
        var controls = new Controls { OnKeys = keys => [.. keys.Where(key => key != F8)] };
        var frame = new InputFrame(game, screens, [controls], null, null, null, typing: () => true);

        var keys = frame.Keys([T, R, Digit, Bracket, F8]);

        Assert.Equal(["keys 119"], controls.Seen);
        Assert.Equal([T, R, Digit, Bracket], keys.Keys);
    }

    // #585: Ctrl+R reads the typed name back, so while text is typed a Ctrl chord isn't typing: the letters reach the
    // controls, and the game gets what they hand on (R taken by the control is not typed).
    [Theory]
    [InlineData(0xA2)]
    [InlineData(0xA3)]
    public void WhileTextIsTypedACtrlChordStillReachesTheControls(int ctrl)
    {
        const int R = 0x52;
        var controls = new Controls { OnKeys = keys => [.. keys.Where(key => key != R)] };
        var frame = new InputFrame(game, screens, [controls], null, null, null, typing: () => true);

        var keys = frame.Keys([ctrl, R]);

        Assert.Equal([$"keys {ctrl},{R}"], controls.Seen);
        Assert.Equal([ctrl], keys.Keys);
    }

    [Fact]
    public void OnceTheTextIsDoneTheCharacterKeysReachTheControlsAgain()
    {
        var typing = true;
        var controls = new Controls { OnKeys = keys => [] };
        var frame = new InputFrame(game, screens, [controls], null, null, null, typing: () => typing);

        frame.Keys([0x54]);
        typing = false;
        var keys = frame.Keys([0x54]);

        Assert.Equal(["keys ", "keys 84"], controls.Seen);
        Assert.Empty(keys.Keys);
    }

    [Fact]
    public void WhileTextIsTypedAReadOfOnlyCharacterKeysIsHandedBackAsItIs()
    {
        var read = new[] { 0x41, 0x42 };
        var frame = new InputFrame(game, screens, [new Controls()], null, null, null, typing: () => true);

        Assert.Same(read, frame.Keys(read).Keys);
    }

    [Fact]
    public void AFrameWithNoControlsHandsEveryReadOn()
    {
        var frame = new InputFrame(game, screens, [], null, null, null);

        Assert.Equal([1, 2], frame.Keys([1, 2]).Keys);
        Assert.Equal(A | B, frame.Pad(0, A | B, made: true).Buttons);
    }

    // #562: the settings confirm questions see each pad read as the game read it, before the menu controls hide their
    // buttons, made or not, and change nothing.
    [Fact]
    public void APadWatcherSeesTheGamesReadAndChangesNothing()
    {
        var watcher = new Watcher();
        menus.OnPad = buttons => buttons & ~A;
        var frame = new InputFrame(game, screens, menus, dialogue, InputFrame.NoControls, padWatcher: watcher);

        var answer = frame.Pad(1, A | B, made: true);
        frame.Pad(0, B, made: false);

        Assert.Equal(["pad 1 0x3000 True", "pad 0 0x2000 False"], watcher.Seen);
        Assert.Equal(B, answer.Buttons);
    }

    // #585: the name entry's Enter hint sees each keyboard read as the game read it, before the menu controls drop
    // their keys, and changes nothing.
    [Fact]
    public void AKeyWatcherSeesTheGamesReadAndChangesNothing()
    {
        var watcher = new Watcher();
        menus.OnKeys = keys => [.. keys.Where(key => key != 0x09)];
        var frame = new InputFrame(game, screens, menus, dialogue, InputFrame.NoControls, watcher);

        var answer = frame.Keys([0x09, 0x0D]);

        Assert.Equal(["9,13"], watcher.Seen);
        Assert.Equal([0x0D], answer.Keys);
    }

    // #623: the frame tells the last-device tracker what the game read, before the controls change it.
    [Fact]
    public void TheLastDeviceFollowsTheReads()
    {
        var device = new LastInputDevice();
        menus.OnKeys = _ => [];
        var frame = new InputFrame(
            game, screens, menus, dialogue, InputFrame.NoControls, lastDevice: device);

        frame.Keys([0x20]);
        Assert.Equal(InputDevice.Keyboard, device.Current);

        frame.Pad(0, A, made: true);
        Assert.Equal(InputDevice.Controller, device.Current);
    }

    [Fact]
    public void MissingPartsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("game", () => new InputFrame(null!, screens, menus, dialogue));
        Assert.Throws<ArgumentNullException>("screens", () => new InputFrame(game, null!, menus, dialogue));
        Assert.Throws<ArgumentNullException>("menus", () => new InputFrame(game, screens, null!, dialogue));
        Assert.Throws<ArgumentNullException>("dialogue", () => new InputFrame(game, screens, menus, null!));
        Assert.Throws<ArgumentNullException>("keys", () => Frame().Keys(null!));
    }

    [Fact]
    public void EachReadHandsOnTheGameStateItWasDecidedOn()
    {
        var frame = Frame();
        game.Window = 0x55;
        game.Open = true;

        var pad = frame.Pad(0, A, made: true);

        Assert.Equal(0x55, pad.Window);
        Assert.Equal(new long?[] { 0x55 }, dialogue.WindowReads);
        Assert.True(screens.MenusOpen);

        game.Window = null;
        game.Open = false;

        var keys = frame.Keys([1]);

        Assert.Null(keys.Window);
        Assert.Equal(new long?[] { 0x55, null }, dialogue.WindowReads);
        Assert.False(screens.MenusOpen);
    }

    [Fact]
    public void TheDialogueControlsGetWhatTheMenuControlsLeave()
    {
        menus.OnPad = buttons => buttons & ~A;
        menus.OnKeys = keys => [.. keys.Where(key => key != 1)];

        var frame = Frame();
        var pad = frame.Pad(2, A | B, made: false);
        var keys = frame.Keys([1, 2]);

        Assert.Equal(B, pad.Buttons);
        Assert.Equal([2], keys.Keys);
        Assert.Equal(["pad 2 0x3000 False", "keys 1,2"], menus.Seen);
        Assert.Equal(["pad 2 0x2000 False", "keys 2"], dialogue.Seen);
    }

    // #181 with #585: a frame with field controls still lets its key watcher see the game's read.
    [Fact]
    public void AKeyWatcherSeesTheReadBeforeTheFieldControlsDropKeys()
    {
        var watcher = new Watcher();
        var field = new Controls { OnKeys = keys => [.. keys.Where(key => key != 2)] };
        var frame = new InputFrame(game, screens, menus, dialogue, field, watcher);

        var answer = frame.Keys([1, 2]);

        Assert.Equal(["1,2"], watcher.Seen);
        Assert.Equal([1], answer.Keys);
    }

    [Fact]
    public void TheFieldControlsGetWhatTheDialogueControlsLeave()
    {
        var field = new Controls { OnPad = buttons => buttons & ~B, OnKeys = keys => [.. keys.Where(key => key != 2)] };
        dialogue.OnPad = buttons => buttons & ~A;
        dialogue.OnKeys = keys => [.. keys.Where(key => key != 1)];

        var frame = new InputFrame(game, screens, menus, dialogue, field);
        var pad = frame.Pad(1, A | B | 0x4, made: true);
        var keys = frame.Keys([1, 2, 3]);

        Assert.Equal(0x4, pad.Buttons);
        Assert.Equal([3], keys.Keys);
        Assert.Equal(["pad 1 0x2004 True", "keys 2,3"], field.Seen);
        Assert.Throws<ArgumentNullException>("field", () => new InputFrame(game, screens, menus, dialogue, null!));
    }

    [Fact]
    public void ControlsCannotAddButtonsOrKeysTheGameDidNotRead()
    {
        dialogue.OnPad = buttons => buttons | B;
        dialogue.OnKeys = keys => [3, .. keys, 4];

        var frame = Frame();

        Assert.Equal(A, frame.Pad(0, A, made: true).Buttons);
        Assert.Equal([1, 2], frame.Keys([1, 2]).Keys);
    }

    [Fact]
    public void KeysKeptAreInTheOrderTheGameReadThem()
    {
        dialogue.OnKeys = keys => [.. keys.Where(key => key != 2).Reverse()];

        Assert.Equal([1, 3], Frame().Keys([1, 2, 3]).Keys);
    }

    [Fact]
    public void WhenNoKeyIsDroppedTheReadItselfIsHandedBack()
    {
        IReadOnlyList<int> read = [1, 2];
        dialogue.OnKeys = keys => [.. keys];

        Assert.Same(read, Frame().Keys(read).Keys);
    }

    // #701, #184: the sticks of a made read go to the controls that take them, in order, each handed what the one before
    // left; a read not made comes back as the game read it.
    [Fact]
    public void TheSticksGoToTheStickControlsInOrder()
    {
        var first = new StickControls(sticks => sticks with { LeftX = 1 });
        var second = new StickControls(sticks => sticks with { LeftY = sticks.LeftX + 1 });
        var frame = new InputFrame(game, screens, [first, new Controls(), second], null, null, null);

        var handed = frame.Sticks(0, A, PadSticks.Rest, made: true);

        Assert.Equal(PadSticks.Rest with { LeftX = 1, LeftY = 2 }, handed);
        Assert.Equal(["0 0x1000 128"], first.Sticked);
        Assert.Equal(PadSticks.Rest, frame.Sticks(0, A, PadSticks.Rest, made: false));
        Assert.Single(first.Sticked);
    }

    // #754, #1483: while the settings menu keeps the pad from the game, the controls and the game get both sticks at
    // rest: neither a stick a control changed nor one the player pushes reaches the game (the character walked with F2
    // open in the field), and no control hears a push the game never gets.
    [Fact]
    public void WhileBlockedTheControlsAndTheGameGetTheSticksAtRest()
    {
        var block = new Block { BlocksPad = true };
        var heard = new List<PadSticks>();
        var controls = new StickControls(sticks =>
        {
            heard.Add(sticks);
            return sticks with { LeftX = 1 };
        });
        var frame = new InputFrame(game, screens, [controls], null, null, null, block: block);
        var pushed = new PadSticks(255, 0, 128, 0);

        Assert.Equal(PadSticks.Rest, frame.Sticks(0, 0, PadSticks.Rest, made: true));
        Assert.Equal(PadSticks.Rest, frame.Sticks(0, 0, pushed, made: true));
        Assert.Equal([PadSticks.Rest, PadSticks.Rest], heard);
        block.BlocksPad = false;
        Assert.Equal(pushed with { LeftX = 1 }, frame.Sticks(0, 0, pushed, made: true));
        Assert.Equal(pushed, heard[^1]);
    }

    // #701: a stick taken while a shoulder is held makes the hold a chord, so the shoulder isn't tapped on release; a
    // stick left alone doesn't.
    [Fact]
    public void AStickTakenWhileAShoulderIsHeldMakesAChord()
    {
        const int RB = ShoulderTaps.RightShoulder;
        var taps = new ShoulderTaps([() => RB], () => 0);
        var take = true;
        var controls = new StickControls(sticks => take ? sticks.RightAtRest() : sticks);
        var frame = new InputFrame(game, screens, [controls], null, null, null, taps: taps);
        var pushed = PadSticks.Rest with { RightX = 255 };

        frame.Pad(0, RB, made: true);
        frame.Sticks(0, RB, pushed, made: true);
        Assert.Equal(0, frame.Pad(0, 0, made: true).Buttons);

        take = false;
        frame.Pad(0, RB, made: true);
        frame.Sticks(0, RB, pushed, made: true);
        Assert.Equal(RB, frame.Pad(0, 0, made: true).Buttons);
    }

    // #1106, ADR 0028: the pad's A on name entry hands the next keyboard read one Enter, its code added to the keys.
    private const int PadA = NameEntryEnter.A;

    private (InputFrame Frame, Block Block) EnterFrame(bool nameEntryUp = true, IInputControls? controls = null)
    {
        var block = new Block();
        var enter = new NameEntryEnter(() => nameEntryUp, () => true, () => 0);
        return (new InputFrame(game, screens, [controls ?? menus], null, null, null, block: block, enter: enter), block);
    }

    // Reads the keys until one hands no Enter, and returns the answers that did.
    private static List<KeysAnswer> HeldEnter(InputFrame frame, IReadOnlyList<int> keys)
    {
        var held = new List<KeysAnswer>();
        while (held.Count <= 10 * NameEntryEnter.HoldReads && frame.Keys(keys) is { Enter: true } answer)
        {
            held.Add(answer);
        }
        return held;
    }

    [Fact]
    public void APressOnNameEntryHoldsEnterOverTheNextKeyboardReadsThenLetsGo()
    {
        var (frame, _) = EnterFrame();

        Assert.Equal(PadA, frame.Pad(0, PadA, made: true).Buttons);
        var held = HeldEnter(frame, [0x10]);
        var after = frame.Keys([0x10]);

        Assert.Equal(NameEntryEnter.HoldReads, held.Count);
        Assert.All(held, answer => Assert.Equal([0x10, 0x0D], answer.Keys));
        Assert.False(after.Enter);
        Assert.Equal([0x10], after.Keys);
    }

    [Fact]
    public void AHeldOnNameEntryHandsNoSecondEnter()
    {
        var (frame, _) = EnterFrame();
        frame.Pad(0, PadA, made: true);
        HeldEnter(frame, []);

        frame.Pad(0, PadA, made: true);

        Assert.False(frame.Keys([]).Enter);
    }

    [Fact]
    public void TheBlockEndsAHeldEnter()
    {
        var (frame, block) = EnterFrame();
        frame.Pad(0, PadA, made: true);
        Assert.True(frame.Keys([]).Enter);

        block.BlocksKeys = true;
        Assert.False(frame.Keys([]).Enter);
        block.BlocksKeys = false;

        Assert.False(frame.Keys([]).Enter);
    }

    [Fact]
    public void AKeyboardReadNotMadeEndsAHeldEnter()
    {
        var (frame, _) = EnterFrame();
        frame.Pad(0, PadA, made: true);
        Assert.True(frame.Keys([]).Enter);

        Assert.False(frame.Keys([], made: false).Enter);

        Assert.False(frame.Keys([]).Enter);
    }

    [Fact]
    public void AElsewhereHandsNoEnterAndReachesTheGameUnchanged()
    {
        var (frame, _) = EnterFrame(nameEntryUp: false);

        Assert.Equal(PadA, frame.Pad(0, PadA, made: true).Buttons);
        var keys = frame.Keys([]);

        Assert.False(keys.Enter);
        Assert.Empty(keys.Keys);
    }

    [Fact]
    public void NoEnterIsHandedWithoutAPress()
    {
        var (frame, _) = EnterFrame();

        frame.Pad(0, B, made: true);

        Assert.False(frame.Keys([]).Enter);
        Assert.False(frame.Keys([0x41]).Enter);
    }

    [Fact]
    public void AnAKeptByAControlForTheModIsNoPress()
    {
        var (frame, _) = EnterFrame(controls: new Controls { OnPad = buttons => buttons & ~PadA });

        frame.Pad(0, PadA, made: true);

        Assert.False(frame.Keys([]).Enter);
    }

    [Fact]
    public void WhileBlockedAPressHandsNoEnterNowOrAfter()
    {
        var (frame, block) = EnterFrame();
        block.BlocksPad = true;
        frame.Pad(0, PadA, made: true);
        block.BlocksPad = false;
        Assert.False(frame.Keys([]).Enter);

        frame.Pad(0, 0, made: true);
        frame.Pad(0, PadA, made: true);
        block.BlocksKeys = true;
        Assert.False(frame.Keys([]).Enter);
        block.BlocksKeys = false;
        Assert.False(frame.Keys([]).Enter);
    }

    [Fact]
    public void AnAHeldThroughTheBlockIsNoPressOnceItLifts()
    {
        var (frame, block) = EnterFrame();
        block.BlocksPad = true;
        frame.Pad(0, PadA, made: true);
        block.BlocksPad = false;

        frame.Pad(0, PadA, made: true);

        Assert.False(frame.Keys([]).Enter);
    }

    [Fact]
    public void AKeyboardReadNotMadeGetsNoEnter()
    {
        var (frame, _) = EnterFrame();
        frame.Pad(0, PadA, made: true);

        var keys = frame.Keys([], made: false);

        Assert.False(keys.Enter);
        Assert.Empty(keys.Keys);
        Assert.False(frame.Keys([]).Enter);
    }

    [Fact]
    public void AnEnterAlreadyHeldOrAFullListIsNotAddedTwice()
    {
        var (frame, _) = EnterFrame();
        frame.Pad(0, PadA, made: true);
        var held = frame.Keys([0x0D]);
        var full = frame.Keys([1, 2, 3, 4, 5, 6]);

        Assert.True(held.Enter);
        Assert.Equal([0x0D], held.Keys);
        Assert.True(full.Enter);
        Assert.Equal([1, 2, 3, 4, 5, 6], full.Keys);
    }

    private sealed class StickControls(Func<PadSticks, PadSticks> onSticks) : Controls, IStickControls
    {
        public List<string> Sticked { get; } = [];

        public PadSticks Sticks(int pad, int buttons, PadSticks sticks)
        {
            Sticked.Add($"{pad} 0x{buttons:x} {sticks.LeftX}");
            return onSticks(sticks);
        }
    }
}
