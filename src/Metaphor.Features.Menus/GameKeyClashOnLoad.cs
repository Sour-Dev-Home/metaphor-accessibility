using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Once a session, when the game's bindings are first read (#1207): a saved mod key that now shares a key with
/// a game action live in the same place, because the player rebound the game since choosing it, is said, one line
/// naming the mod key and the game action. Nothing is changed; F2 rebinds it. Not at the title screen, where a new
/// player has no battle or field yet to hear it about (#2162): the first other screen says it. Safe to call from several
/// threads.
/// </summary>
[FeatureSetting<SettingsMenuFeature>(SettingsMenuFeature.KeyRebinding)]
public sealed class GameKeyClashOnLoad : IScreenObserver
{
    private readonly Lock gate = new();
    private readonly Func<IEnumerable<KeyEntry>> entries;
    private readonly Func<ModSettings> settings;
    private readonly BoundKeys game;
    private readonly Func<int, string?> keyName;
    private readonly IAnnouncer announcer;
    private readonly Screen titleScreen;
    private bool done;

    /// <param name="entries">Every listed mod key.</param>
    /// <param name="settings">The settings now.</param>
    /// <param name="game">The game's bindings, which say when they are <see cref="BoundKeys.IsLive"/>.</param>
    /// <param name="keyName">A key's name on the player's keyboard, or null for none.</param>
    /// <param name="announcer">Where it is said, queued after the screen's line.</param>
    /// <param name="titleScreen">The title screen, where it waits.</param>
    public GameKeyClashOnLoad(
        Func<IEnumerable<KeyEntry>> entries, Func<ModSettings> settings, BoundKeys game, Func<int, string?> keyName,
        IAnnouncer announcer, Screen titleScreen)
    {
        ArgumentNullException.ThrowIfNull(titleScreen);
        this.titleScreen = titleScreen;
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(keyName);
        ArgumentNullException.ThrowIfNull(announcer);
        this.entries = entries;
        this.settings = settings;
        this.game = game;
        this.keyName = keyName;
        this.announcer = announcer;
    }

    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Change != ScreenChange.Entered || change.Screen == titleScreen || !game.IsLive)
        {
            return;
        }
        lock (gate)
        {
            if (done)
            {
                return;
            }
            done = true;
        }
        foreach (var line in Lines(settings()))
        {
            announcer.Announce(new Announcement(line, Interrupt: false) { Kind = SpeechKind.Help });
        }
    }

    private IEnumerable<string> Lines(ModSettings now)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (var entry in entries())
        {
            var key = entry.Key;
            if (key.Hidden || key.Fixed is not null || key.WithCtrl || !now.IsOn(entry.Feature) || key.Key is not { } bound)
            {
                continue;
            }
            var code = bound.From(now);
            // A key that shares by hold or tap (#1739) clashes only with a key the game holds or repeats.
            var clashing = GameKeyUses.Clashing(code, entry.Places, game);
            var uses = key.HoldOrTap ? [.. clashing.Where(use => use.Held)] : clashing.ToList();
            if (uses.Count == 0 || !seen.Add($"{bound.Group}.{bound.Name}"))
            {
                continue;
            }
            var name = keyName(code) ?? BindingNames.SpokenKey(code);
            yield return $"{key.Does} is saved as {name}. That is also {GameKeyUses.Said(uses)}.";
        }
    }
}
