using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The first-launch welcome (#617): the first time the title screen opens with the mod, it says which version
/// is running and the help key, in the names of the device last used (#2066) from the bindings now, both when none has
/// been used yet; queued after the title screen's own speech and the load message before it. It is a first-time tip
/// (ADR 0029, <see cref="TipStore"/>): remembered once spoken in full, since the help key comes last, so a press that
/// cuts it at any point leaves it for the next launch, and "Replay tips" brings it back there too. The settings file's <c>welcomed</c> flag is set when it is queued, so a player from before this change is not
/// welcomed again, and the "welcome-started" tip id says it was queued. Its own setting turns it off without setting
/// the flag. Safe to use from several threads.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.Welcome)]
public sealed class WelcomeMessage : IScreenObserver
{
    private readonly Screen titleScreen;
    private readonly IAnnouncer announcer;
    private readonly Func<ModSettings> settings;
    private readonly Action markWelcomed;
    private readonly string modVersion;
    private readonly TipStore tips;
    private readonly Func<InputDevice?> device;
    private readonly WhatsNewMessage? whatsNew;
    private int said;

    /// <summary>The tip's id in the list of tips heard.</summary>
    public const string TipId = "welcome";

    /// <summary>Marks that the welcome was queued once, so a cut one is said again though the flag is set.</summary>
    public const string StartedId = TipId + TipStore.MarkerSuffix;

    /// <param name="modVersion">The mod's own version, from its ModConfig.json.</param>
    /// <param name="titleScreen">The title screen, as the menus feature names it.</param>
    /// <param name="announcer">Where the welcome is said.</param>
    /// <param name="settings">The settings in force, read on the title screen's first visit.</param>
    /// <param name="markWelcomed">Sets the flag in the settings file; a failure only means it is said again next
    /// launch.</param>
    /// <param name="tips">The first-time tips' store, which remembers the welcome was heard.</param>
    /// <param name="device">The device last used, or null before any.</param>
    /// <param name="whatsNew">What's new after an update (#2078), said at a launch where the welcome isn't; the welcome
    /// marks it heard, since a fresh install has nothing new to hear.</param>
    public WelcomeMessage(
        string modVersion, Screen titleScreen, IAnnouncer announcer, Func<ModSettings> settings, Action markWelcomed,
        TipStore tips, Func<InputDevice?> device, WhatsNewMessage? whatsNew = null)
    {
        ArgumentNullException.ThrowIfNull(tips);
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(modVersion);
        ArgumentNullException.ThrowIfNull(titleScreen);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(markWelcomed);
        this.modVersion = modVersion;
        this.tips = tips;
        this.device = device;
        this.whatsNew = whatsNew;
        this.titleScreen = titleScreen;
        this.announcer = announcer;
        this.settings = settings;
        this.markWelcomed = markWelcomed;
    }

    /// <summary>The welcome for <paramref name="modVersion"/> (#617, 2026-11-22; the help key #2066): "Press F1 for
    /// help." for the keyboard, "Press LT and RT with Y for help." for the pad, "Press F1, or LT and RT with Y, for
    /// help." when no device is known; the version alone when the help has no binding there.</summary>
    public static string Text(string modVersion, ModSettings settings, InputDevice? device)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var running = $"Metaphor accessibility {modVersion} is running.";
        string?[] names = device switch
        {
            InputDevice.Keyboard => [MenuKeys.Help.KeysOn(settings, InputDevice.Keyboard)],
            InputDevice.Controller => [MenuKeys.Help.KeysOn(settings, InputDevice.Controller)],
            _ => [MenuKeys.Help.KeysOn(settings, InputDevice.Keyboard),
                MenuKeys.Help.KeysOn(settings, InputDevice.Controller)],
        };
        var bound = names.OfType<string>().ToList();
        return bound.Count switch
        {
            0 => running,
            1 => $"{running} Press {bound[0]} for help.",
            _ => $"{running} Press {bound[0]}, or {bound[1]}, for help.",
        };
    }

    [SuppressMessage("Design", "CA1031", Justification = "A flag that can't be written must never reach the game.")]
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != titleScreen || change.Change != ScreenChange.Entered || Volatile.Read(ref said) != 0)
        {
            return;
        }
        var now = settings();
        if (!now.Welcomed && now.HasHeardTip(TipId))
        {
            tips.Forget(TipId); // The player set "welcomed" back to false to hear it again.
        }
        // Due: never welcomed, or queued before and not heard in full. A flag from before this tip, with no mark, is not.
        if (!now.IsOn(MenusFeature.Welcome))
        {
            // The welcome is off: a player who was welcomed once still hears what's new.
            if (now.Welcomed && now.IsOn(MenusFeature.WhatsNew) && whatsNew?.Tell(now) == true)
            {
                Volatile.Write(ref said, 1);
            }
            return;
        }
        if ((now.Welcomed && now.HasHeardTip(TipId)) || (now.Welcomed && !now.HasHeardTip(StartedId)))
        {
            // Not due: a player from an earlier version, or one who heard it. An update says what's new instead (#2078).
            if (now.IsOn(MenusFeature.WhatsNew) && whatsNew?.Tell(now) == true)
            {
                Volatile.Write(ref said, 1);
            }
            return;
        }
        if (!tips.Say(TipId, Text(modVersion, now, device()), announcer, inFull: true))
        {
            return;
        }
        Volatile.Write(ref said, 1); // Said once a launch; the settings file may not have reloaded yet.
        try
        {
            tips.Remember(StartedId);
            whatsNew?.Skip(); // A fresh install has nothing new to hear; nobody hears both at a launch.
            if (!now.Welcomed)
            {
                markWelcomed();
            }
        }
        catch (Exception)
        {
            // Said again next launch; this launch remembers it said it.
        }
    }
}
