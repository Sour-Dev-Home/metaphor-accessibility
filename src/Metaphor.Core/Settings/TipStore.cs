using Metaphor.Core.Announcements;

namespace Metaphor.Core.Settings;

/// <summary>First-time tips (#1109, ADR 0029): one short sentence, queued and never interrupting, said once and
/// remembered in the settings file as <c>"tipsHeard": ["id", ...]</c>, beside <c>welcomed</c>
/// (<see cref="WelcomeFlag"/>). The speech layer (<see cref="IAnnouncer"/>, <see cref="ISpeechBackend"/>) has no
/// completion report, and no saved source shows Prism offering one <c>[NEEDS VERIFICATION]</c>, so a tip is marked
/// heard when queued, not when finished: a tip cut off by the next line is not said again (gap, #1109). A write that fails is still remembered
/// for this run, so the tip doesn't repeat on every trigger; it is said again next launch.
/// <see cref="Replay"/> forgets every tip. Safe to call from several threads.</summary>
public sealed class TipStore
{
    private readonly Func<ModSettings> settings;
    private readonly Func<IReadOnlyList<string>, string, bool> set;
    private readonly Lock gate = new();
    private readonly HashSet<string> saidThisRun = new(StringComparer.Ordinal);

    /// <param name="settings">The settings in force now.</param>
    /// <param name="set">Writes one setting's JSON value at a path, as <see cref="SettingsEditor.Set"/> does; false
    /// when it couldn't.</param>
    public TipStore(Func<ModSettings> settings, Func<IReadOnlyList<string>, string, bool> set)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(set);
        this.settings = settings;
        this.set = set;
    }

    /// <summary>Says <paramref name="text"/> queued through <paramref name="announcer"/> if the tip
    /// <paramref name="id"/> is still due, and remembers it. False when it was already heard or the text is empty.
    /// </summary>
    public bool Say(string id, string? text, IAnnouncer announcer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(announcer);
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }
        lock (gate)
        {
            if (settings().HasHeardTip(id) || !saidThisRun.Add(id))
            {
                return false;
            }
            announcer.Announce(new Announcement(text, Interrupt: false));
            // A failed write is said again next launch; saidThisRun keeps this run from repeating it.
            set([ModSettings.TipsHeardKey], ModSettings.TipsJson(settings().HeardTips.Append(id)));
            return true;
        }
    }

    /// <summary>Forgets every tip, so each is said again at its trigger (the settings menu's "Replay tips"). False when
    /// the file couldn't be written.</summary>
    public bool Replay()
    {
        lock (gate)
        {
            saidThisRun.Clear();
            return set([ModSettings.TipsHeardKey], "[]");
        }
    }
}
