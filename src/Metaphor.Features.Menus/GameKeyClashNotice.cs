using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>A clash the player made, a saved mod key sharing a key with a game action live in the same place (#1207), is
/// said once: a line naming the mod key and the game action. Nothing is changed; F2 rebinds it. Two defaults that meet
/// are the mod's own doing and never said (#2530). It waits for a quiet moment: the player in control of the field for
/// <see cref="QuietFor"/> with nothing being spoken. Each line is a <see cref="TipStore"/> tip, so it is remembered
/// across launches; one dropped unsaid (#2490) is said in a later quiet moment, and one cut is said again as the store
/// decides. A clash F2 asked about counts as said (<see cref="IdOf"/>).</summary>
[FeatureSetting<SettingsMenuFeature>(SettingsMenuFeature.KeyRebinding)]
public sealed class GameKeyClashNotice
{
    /// <summary>How long the player must have roamed freely, in milliseconds: past an area's own lines starting.</summary>
    public const long QuietFor = 3000;

    // How often, at most, the game is asked, in milliseconds: the poll runs on every input read.
    private const long AskEvery = 250;

    private readonly Func<IEnumerable<KeyEntry>> entries;
    private readonly Func<ModSettings> settings;
    private readonly BoundKeys game;
    private readonly Func<int, string?> keyName;
    private readonly TipStore tips;
    private readonly IAnnouncer announcer;
    private readonly Func<bool> roaming;
    private readonly Func<bool> speaking;
    private readonly Func<long> clock;
    private long? lastAsked;
    private long? roamingSince;
    private bool looked; // In this stretch of free roam.

    /// <param name="entries">Every listed mod key.</param>
    /// <param name="settings">The settings now.</param>
    /// <param name="game">The game's bindings, which say when they are <see cref="BoundKeys.IsLive"/>.</param>
    /// <param name="keyName">A key's name on the player's keyboard, or null for none.</param>
    /// <param name="tips">Remembers which clashes were said.</param>
    /// <param name="announcer">Where they are said, queued.</param>
    /// <param name="roaming">Whether the player has the field's controls, with none of the mod's menus open and automatic
    /// speech on; asked again as a held line is handed on.</param>
    /// <param name="speaking">Whether something is being spoken.</param>
    /// <param name="clock">The time now, in milliseconds.</param>
    public GameKeyClashNotice(
        Func<IEnumerable<KeyEntry>> entries, Func<ModSettings> settings, BoundKeys game, Func<int, string?> keyName,
        TipStore tips, IAnnouncer announcer, Func<bool> roaming, Func<bool> speaking, Func<long> clock)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(keyName);
        ArgumentNullException.ThrowIfNull(tips);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(roaming);
        ArgumentNullException.ThrowIfNull(speaking);
        ArgumentNullException.ThrowIfNull(clock);
        this.entries = entries;
        this.settings = settings;
        this.game = game;
        this.keyName = keyName;
        this.tips = tips;
        this.announcer = announcer;
        this.roaming = roaming;
        this.speaking = speaking;
        this.clock = clock;
    }

    /// <summary>One input read, on the game's input thread: looks for clashes once in each quiet stretch of free roam.
    /// </summary>
    public void Poll()
    {
        var now = clock();
        if (lastAsked is { } asked && now - asked < AskEvery)
        {
            return;
        }
        lastAsked = now;
        if (!roaming())
        {
            roamingSince = null;
            looked = false;
            return;
        }
        roamingSince ??= now;
        if (looked || now - roamingSince < QuietFor || !game.IsLive || speaking())
        {
            return;
        }
        looked = true;
        foreach (var (id, line) in Lines(settings()).ToList())
        {
            tips.Say(id, line, announcer, inFull: true, fits: roaming);
        }
    }

    /// <summary>The tip that remembers the clash of <paramref name="bound"/> on <paramref name="code"/>.</summary>
    public static string IdOf(BoundKey bound, int code)
    {
        ArgumentNullException.ThrowIfNull(bound);
        return $"key-clash-{bound.Group}.{bound.Name}-{code:X2}";
    }

    private IEnumerable<(string Id, string Line)> Lines(ModSettings now)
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
            // A key that shares by hold or tap (#1739) clashes only with a key the game holds or repeats, and two
            // defaults on one key are the mod's choice, not the player's.
            var uses = GameKeyUses.Clashing(code, entry.Places, game)
                .Where(use => (!key.HoldOrTap || use.Held) && !(code == bound.Default && code == use.Action.DefaultKey))
                .ToList();
            var id = IdOf(bound, code);
            if (uses.Count == 0 || !seen.Add(id))
            {
                continue;
            }
            var name = keyName(code) ?? BindingNames.SpokenKey(code);
            yield return (id, $"{key.Does} is saved as {name}. That is also {GameKeyUses.Said(uses)}.");
        }
    }
}
