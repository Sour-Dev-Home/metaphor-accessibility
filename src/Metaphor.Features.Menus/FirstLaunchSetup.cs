using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The first-launch setup (#876): the first time the title screen opens with the mod, after the welcome, it
/// says that speech works, asks for full or brief speech (positions on or off, <see cref="SpokenChoices.Positions"/>),
/// saves the answer, and says where the mod's settings and its key help are. Enter or A picks full, Escape or B
/// brief, and any other key or button skips it. While it waits the game gets no keys or buttons
/// (<see cref="IInputBlock"/>), and the press that ended it stays kept until let go. It sets the settings file's
/// <c>welcomed</c> flag when it ends, so later launches say nothing; the settings menu's row starts it again
/// (<see cref="Row"/>). The idea of a first-run setup at the title screen comes from Unseen Desire 0.1.7, a Persona 5
/// Royal accessibility mod (heavenay.com/unseenDesire, GPL-3.0 per its docs, source not published), from its docs
/// (docs/raw-sources/unseen-desire-0.1.7-2026-11-17.md); the idea only, no code (CREDITS.md). Safe to call from any of
/// the game's threads.</summary>
/// <remarks>First launch is the settings in force when the mod started having no <c>welcomed</c> flag, the same flag
/// the welcome (<see cref="WelcomeMessage"/>) reads and sets, so the setup's lines queue after the welcome's on the
/// same title screen: the setup speaks on the first input read after the screen opens, not on the screen event.
/// </remarks>
[FeatureSetting<MenusFeature>(MenusFeature.FirstLaunchSetup)]
public sealed class FirstLaunchSetup : IScreenObserver, IInputControls, IInputBlock
{
    /// <summary>The settings menu's section for the row that runs the setup again.</summary>
    public const string Section = "Setup";

    // Virtual-key codes and the game's pad mask on build 548ddc95, as SettingsMenu cites them
    // (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
    private const int Enter = 0x0D;
    private const int Escape = 0x1B;
    private const int PadA = 0x4000;
    private const int PadB = 0x2000;

    private readonly Lock gate = new();
    private readonly Screen titleScreen;
    private readonly Func<ModSettings> settings;
    private readonly Func<IReadOnlyList<string>, string, bool> save;
    private readonly IAnnouncer speech;
    private readonly Func<bool> on;
    private readonly bool firstLaunch;
    private readonly HeldInput held = new();
    private bool titleSeen;
    private bool pending;
    private bool asking;
    private bool fresh;

    /// <param name="titleScreen">The title screen, where the setup runs on a first launch.</param>
    /// <param name="settings">The settings in force; read once here for the first launch, then for each line.</param>
    /// <param name="save">Sets a path in the settings file to JSON text and puts it in force; false when it couldn't
    /// (<see cref="SettingsEditor.Set"/>).</param>
    /// <param name="speech">Where the setup speaks: straight to speech, behind its setting, so it works with the
    /// reader off.</param>
    /// <param name="on">Whether the feature is on: off, it never starts and hands every read on.</param>
    public FirstLaunchSetup(
        Screen titleScreen, Func<ModSettings> settings, Func<IReadOnlyList<string>, string, bool> save,
        IAnnouncer speech, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(titleScreen);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(speech);
        ArgumentNullException.ThrowIfNull(on);
        this.titleScreen = titleScreen;
        this.settings = settings;
        this.save = save;
        this.speech = speech;
        this.on = on;
        firstLaunch = !settings().Welcomed;
    }

    /// <summary>The first question, read at the start (#876).</summary>
    public const string Question = "Quick setup. If you can hear this, the mod's speech works. Choose how much lists " +
        "and menus say. Press Enter or A for full, which says positions such as 3 of 37, or Escape or B for brief, " +
        "which says just the name. Any other key or button skips the setup.";

    /// <summary>Whether the setup is asking or about to.</summary>
    public bool IsRunning
    {
        get
        {
            lock (gate)
            {
                return pending || asking;
            }
        }
    }

    public bool BlocksPad
    {
        get
        {
            lock (gate)
            {
                return on() && (asking || held.KeepsPad);
            }
        }
    }

    public bool BlocksKeys
    {
        get
        {
            lock (gate)
            {
                return on() && (asking || held.KeepsKeys);
            }
        }
    }

    /// <summary>Starts the setup on the title screen's first opening this launch, on a first launch only.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != titleScreen || change.Change != ScreenChange.Entered || !firstLaunch)
        {
            return;
        }
        lock (gate)
        {
            if (titleSeen)
            {
                return;
            }
            titleSeen = true;
        }
        if (on())
        {
            Start();
        }
    }

    /// <summary>Runs the setup again, from the settings menu's row: it asks on the next input read.</summary>
    public void Start()
    {
        lock (gate)
        {
            if (!asking)
            {
                pending = true;
            }
        }
    }

    /// <summary>The time in milliseconds, for how long a pad has gone unread.</summary>
    public required Func<long> MillisecondsNow { get; init; }

    /// <summary>The settings menu's row that runs the setup again (#876).</summary>
    public PlayerSetting Row() => new RunAgainRow(this);

    public void KeysUnread()
    {
        lock (gate)
        {
            held.KeysUnread();
        }
    }

    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            lock (gate)
            {
                held.Unread(pad, MillisecondsNow());
            }
            return buttons;
        }
        lock (gate)
        {
            var down = held.Pad(pad, buttons);
            if (!Ask())
            {
                return held.Hand(buttons);
            }
            if (fresh)
            {
                // What was held as it started isn't an answer.
                fresh = false;
                return 0;
            }
            if ((down & PadA) != 0)
            {
                Answer(full: true);
            }
            else if ((down & PadB) != 0)
            {
                Answer(full: false);
            }
            else if (down != 0)
            {
                Skip();
            }
            if (!asking)
            {
                held.KeepPad(buttons);
            }
            return 0;
        }
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        lock (gate)
        {
            var down = held.Keys(keys);
            if (!Ask())
            {
                return held.Hand(keys);
            }
            if (fresh)
            {
                fresh = false;
                return [];
            }
            if (down.Contains(Enter))
            {
                Answer(full: true);
            }
            else if (down.Contains(Escape))
            {
                Answer(full: false);
            }
            else if (down.Count > 0)
            {
                Skip();
            }
            if (!asking)
            {
                held.KeepKeys(keys);
            }
            return [];
        }
    }

    // Starts asking when a start is pending; true while asking. Called under the lock.
    private bool Ask()
    {
        if (!on())
        {
            pending = false;
            asking = false;
            return false;
        }
        if (pending)
        {
            pending = false;
            asking = true;
            fresh = true;
            // Queued, so the title screen's line and the welcome before it are heard whole.
            speech.Announce(new Announcement(Question, Interrupt: false));
        }
        return asking;
    }

    private void Answer(bool full)
    {
        asking = false;
        var positions = SpokenChoices.Positions;
        var saved = save([positions.Group, positions.Name], full ? "\"always\"" : "\"never\"");
        var chosen = saved ? $"{(full ? "Full" : "Brief")}, saved." : "Not saved.";
        Finish(Joined(chosen, Where(settings()), "Setup done."));
    }

    private void Skip()
    {
        asking = false;
        Finish(Joined("Setup skipped.", Where(settings())));
    }

    private static string Joined(params string[] parts) => string.Join(" ", parts.Where(part => part.Length > 0));

    private void Finish(string said)
    {
        if (!settings().Welcomed)
        {
            // A flag that can't be written means the setup runs again next launch.
            save([WelcomeFlag.Key], "true");
        }
        speech.Announce(new Announcement(said, Interrupt: true));
    }

    /// <summary>Where the settings and the key help are, with the bindings in force: "For the mod's settings, press F2,
    /// or ... You can run this setup again from there."</summary>
    public static string Where(ModSettings now)
    {
        ArgumentNullException.ThrowIfNull(now);
        var parts = new List<string>();
        if (now.IsOn(MenusFeature.SettingsMenu) && MenuKeys.Settings.Keys(now) is { } menu)
        {
            parts.Add($"For the mod's settings, press {menu}. You can run this setup again from there.");
        }
        if (now.IsOn(MenusFeature.KeyHelp) && MenuKeys.Help.Keys(now) is { } help)
        {
            parts.Add($"Press {help} for the mod's keys where you are.");
        }
        return string.Join(" ", parts);
    }

    // Enter or A on it closes the settings menu and asks again (#876).
    private sealed record RunAgainRow(FirstLaunchSetup Setup)
        : PlayerSetting(FirstLaunchSetup.Section, "Run the first-launch setup again", "Closes the settings menu and asks again for " +
            "full or brief speech, then says where the settings and the key help are."), IActionRow
    {
        // In Start and in Help and tips (#1174).
        public override string Key => SettingsLayout.SetupKey;

        public override string Value(ModSettings settings) => "press Enter or A";

        public override SettingChange? Change(ModSettings settings, int steps) => null;

        public void Run() => Setup.Start();
    }
}

/// <summary>A settings menu row that does something when Enter or A is pressed on it, after the menu closes, instead
/// of changing a setting (#876).</summary>
internal interface IActionRow
{
    /// <summary>Whether the menu closes before <see cref="Run"/>; false for a row that speaks with it open (#1199).
    /// </summary>
    bool ClosesMenu => true;

    /// <summary>Does the row's action; the menu has closed unless <see cref="ClosesMenu"/> is false.</summary>
    void Run();
}

/// <summary>Keeps reads from the game while any of its blocks does (#876): the settings menu, the setup and the key list
/// (#2074), and those other features add (#2160).</summary>
public sealed class EitherInputBlock(params IInputBlock[] blocks) : IInputBlock
{
    /// <summary>The blocks it asks, in order.</summary>
    public IReadOnlyList<IInputBlock> Blocks { get; } = [.. blocks];

    public bool BlocksPad => Blocks.Any(block => block.BlocksPad);

    public bool BlocksKeys => Blocks.Any(block => block.BlocksKeys);

    public bool BlocksMouse => Blocks.Any(block => block.BlocksMouse);

    public void WindowLeft()
    {
        foreach (var block in Blocks)
        {
            block.WindowLeft();
        }
    }

    public void KeysUnread()
    {
        foreach (var block in Blocks)
        {
            block.KeysUnread();
        }
    }
}
