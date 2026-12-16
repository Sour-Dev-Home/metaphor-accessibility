using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>What the speech switch is called and what it says (#2077). It silences what the mod says by itself:
/// dialogue lines, menu and battle speech, the field's automatic lines. What the player asks for still speaks with it
/// off: the keys (repeat, who is speaking, the line on screen, details, help), the settings menu, and the load and
/// settings messages. So the name is "automatic speech", not "speech", which would promise silence. Used by the key
/// page, both forms of the key help, the settings menu's key rows and the spoken lines. The settings file keeps its
/// <c>dialogue.readerKey</c> and <c>readerButtons</c> names.</summary>
public static class ReaderSwitchWords
{
    /// <summary>The switch's name.</summary>
    public const string Name = "Automatic speech";

    /// <summary>What the key does, as the help and the settings menu list it.</summary>
    public const string Does = "Turn automatic speech on or off";

    /// <summary>The line said when the switch is turned on.</summary>
    public const string OnLine = Name + " on";

    /// <summary>The line said when the switch is turned off: the way back in the buttons of <paramref name="device"/>
    /// (both devices when null, as before any press names one); with no binding there, the settings menu.</summary>
    public static string OffLine(ModSettings settings, InputDevice? device) => Name + " off" + WayBack(settings, device);

    /// <summary>The one short sentence said once as the menus open while the switch is off.</summary>
    public static string Reminder(ModSettings settings, InputDevice? device) =>
        Name + " is off" + WayBack(settings, device);

    private static string WayBack(ModSettings settings, InputDevice? device)
    {
        var keys = device is null ? MenuKeys.Reader.Keys(settings) : MenuKeys.Reader.KeysOn(settings, device);
        if (keys is not null)
        {
            return $": press {keys} to turn it on.";
        }
        var menu = device is null ? MenuKeys.Settings.Keys(settings) : MenuKeys.Settings.KeysOn(settings, device);
        return menu is null ? "." : $": open the settings menu with {menu} to set a button for it.";
    }
}
