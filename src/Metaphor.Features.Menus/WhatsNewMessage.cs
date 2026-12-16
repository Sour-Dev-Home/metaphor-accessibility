using System.Text.RegularExpressions;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>What's new after an update (#2078, decided 2026-12-16): at the first title screen of a version whose text
/// is in <c>whats-new.txt</c> (<see cref="WhatsNewFile"/>), one or two sentences, queued after the welcome's place and
/// before the update notice. A first-time tip (ADR 0029): remembered once spoken in full, so a cut at any point leaves
/// it for the next launch, as the welcome is. The player's own record is the tips heard, as
/// <c>whatsnew-VERSION-HASH</c>: a player coming from v0.1.0 has none, so they hear it; a fresh install hears the
/// welcome instead, which <see cref="Skip"/>s it, so nobody hears both at one launch. A version older than one already
/// heard says nothing (going back), and a development build with the same version says nothing unless the text changed
/// (the hash). Several versions skipped say only the latest, as only the running version's text ships. A button is named
/// by its action, <c>{help}</c>, and said as the player's binding on the device in use. Safe to use from several
/// threads.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.WhatsNew)]
public sealed partial class WhatsNewMessage
{
    private static readonly Dictionary<string, ModKey> Actions = new(StringComparer.Ordinal)
    {
        ["help"] = MenuKeys.Help,
        ["settings"] = MenuKeys.Settings,
    };

    private readonly WhatsNewFile? file;
    private readonly string modVersion;
    // Not named "tips": what's new outlives "Replay tips", so it isn't one of FirstTimeLinesTests' replayable lines.
    private readonly TipStore store;
    private readonly IAnnouncer announcer;
    private readonly Func<InputDevice?> device;
    private int said;

    /// <param name="file">This release's text, or null when there is none.</param>
    /// <param name="modVersion">The mod's own version, from its ModConfig.json.</param>
    /// <param name="tips">The first-time tips' store, which remembers it was heard.</param>
    /// <param name="announcer">Where it is said.</param>
    /// <param name="device">The device last used, or null before any.</param>
    public WhatsNewMessage(
        WhatsNewFile? file, string modVersion, TipStore tips, IAnnouncer announcer, Func<InputDevice?> device)
    {
        ArgumentNullException.ThrowIfNull(modVersion);
        ArgumentNullException.ThrowIfNull(tips);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(device);
        this.file = file;
        this.modVersion = modVersion.TrimStart('v');
        store = tips;
        this.announcer = announcer;
        this.device = device;
    }

    /// <summary>The text with each <c>{action}</c> as the player's button on <paramref name="device"/> (both devices'
    /// names when it is unknown); a sentence naming an action with no binding there is left out. Null when nothing is
    /// left.</summary>
    public static string? Render(WhatsNewFile file, ModSettings settings, InputDevice? device)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(settings);
        var sentences = SentenceEnd().Split(file.Text.Trim()).Select(sentence => Fill(sentence, settings, device))
            .OfType<string>().ToList();
        return sentences.Count == 0 ? null : string.Join(" ", sentences);
    }

    private static string? Fill(string sentence, ModSettings settings, InputDevice? device)
    {
        var missing = false;
        var filled = Token().Replace(sentence, match =>
        {
            if (!Actions.TryGetValue(match.Groups[1].Value, out var key))
            {
                missing = true;
                return match.Value;
            }
            InputDevice?[] devices = device is null ? [InputDevice.Keyboard, InputDevice.Controller] : [device];
            var names = devices.Select(d => key.KeysOn(settings, d)).OfType<string>().ToList();
            if (names.Count == 0)
            {
                missing = true;
            }
            return string.Join(", or ", names);
        });
        return missing ? null : filled;
    }

    /// <summary>Whether the text is for this version and not heard: none of its words, under the version it is for, is
    /// in the tips heard, and no later version's is.</summary>
    public bool IsDue(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (file is null || WhatsNewFile.Compare(file.Version, modVersion) != 0 || settings.HasHeardTip(file.Id))
        {
            return false;
        }
        return !settings.HeardTips.Select(WhatsNewFile.VersionOf).OfType<string>()
            .Any(heard => WhatsNewFile.Compare(heard, modVersion) > 0);
    }

    /// <summary>Queues the text if it is due, once a launch, heard once spoken in full. True when queued.</summary>
    public bool Tell(ModSettings settings)
    {
        if (!IsDue(settings) || Volatile.Read(ref said) != 0 || Render(file!, settings, device()) is not { } text
            || !store.Say(file!.Id, text, announcer, inFull: true))
        {
            return false;
        }
        Volatile.Write(ref said, 1);
        return true;
    }

    /// <summary>Marks this version's text heard without saying it: the welcome is said instead, to a fresh install.</summary>
    public void Skip()
    {
        if (file is not null && WhatsNewFile.Compare(file.Version, modVersion) == 0)
        {
            store.Remember(file.Id);
        }
    }

    /// <summary>Says <paramref name="file"/>'s text now, as the settings menu's row does (#2078), whatever version is
    /// running, so a development build can be heard too; what was said, or null when there is none.</summary>
    public static string? Replay(WhatsNewFile? file, ModSettings settings, InputDevice? device, IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(announcer);
        if (file is null || Render(file, settings, device) is not { } text)
        {
            return null;
        }
        // Queued, not interrupting: the menu has just said "Settings closed.", which an interrupt would cut off.
        announcer.Announce(new Announcement(text, Interrupt: false));
        return text;
    }

    [GeneratedRegex(@"(?<=[.!?])\s+")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Token();
}
