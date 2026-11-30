using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The generated navigation sounds (#841, #928, #929) the sonar, the wall tones, the route pings and the
/// blocked-bump cue play: the files <c>tools/Metaphor.NavSounds</c> writes to <c>data/sounds/</c>, which ship in the
/// mod folder in two shortlisted A/B sets (<see cref="SoundSet"/>). Each lookup gives the active set's file while
/// <see cref="FieldFeature.SoundFiles"/> is on and the file loaded (falling back to set A when a set-B file is
/// missing); null otherwise, and the feature then plays its synthesized tone, so a missing or malformed file is never
/// silence. <see cref="Reload"/> re-reads the folder live so sound edits can be compared in-game.</summary>
public sealed class NavSamples
{
    private readonly Lock gate = new();
    private readonly Func<bool> on;
    private readonly Func<int> set;
    private readonly Action<string>? onSetLogged;
    private SoundBank bank;
    private int loggedSet;

    /// <summary>The sounds in <paramref name="bank"/>, played while <paramref name="on"/> says so, choosing set A (1)
    /// or B (2) from <paramref name="set"/> on each lookup and reporting changes to <paramref name="onSetLogged"/>.
    /// </summary>
    public NavSamples(SoundBank bank, Func<bool> on, Func<int>? set = null, Action<string>? onSetLogged = null)
    {
        ArgumentNullException.ThrowIfNull(bank);
        ArgumentNullException.ThrowIfNull(on);
        this.bank = bank;
        this.on = on;
        this.set = set ?? (() => SoundSet.Default);
        this.onSetLogged = onSetLogged;
        NoteActiveSet();
    }

    /// <summary>The settings file's <c>limits.field.soundSet</c> (#928): 1 for set A, 2 for set B (<c>-b.wav</c>).</summary>
    public static SliderLimit SoundSet { get; } = new("field", "soundSet", 1, 1, 2, 1)
    {
        Spoken = "Navigation sound set",
        Description = "Which navigation sound set (`soundFiles`) plays: 1 is the designed sounds (a mallet for people, " +
            "a bell for objects, a plucked string for exits, and a bending give-up cue), 2 the earlier ones.",
        Order = 95,
    };

    /// <summary>No sounds: every feature plays its tones. Declared after <see cref="SoundSet"/>, which the
    /// constructor reads, so static initialisation order matters.</summary>
    public static NavSamples None { get; } = new(SoundBank.Empty, () => false);

    /// <summary>The active sound-set number, 1 or 2.</summary>
    public int ActiveSet => Math.Clamp(set(), 1, 2);

    /// <summary>The active sound set's label, <c>A</c> or <c>B</c>, logged on F8 marks and reloads (#928).</summary>
    public string ActiveSetName => ActiveSet == 2 ? "B" : "A";

    /// <summary>The file a sonar kind plays: <c>sonar-people.wav</c> in set 1, <c>sonar-people-b.wav</c> in set 2.
    /// </summary>
    public static string FileName(SonarKind kind, int set = 1) => WithSet($"sonar-{Lower(kind)}", set);

    /// <summary>The loop a wall direction plays: <c>wall-ahead.wav</c> in set 1, <c>wall-ahead-b.wav</c> in set 2.
    /// </summary>
    public static string FileName(WallDirection direction, int set = 1) => WithSet($"wall-{Lower(direction)}", set);

    /// <summary>The file a route ping kind plays: <c>route-straight.wav</c>, <c>route-around.wav</c>,
    /// <c>route-nopath.wav</c> (with <c>-b</c> in set 2).</summary>
    public static string FileName(RoutePingKind kind, int set = 1) => WithSet($"route-{Lower(kind)}", set);

    /// <summary>The file the blocked-bump cue (#929) plays: <c>bump.wav</c> in set 1, <c>bump-b.wav</c> in set 2.
    /// </summary>
    public static string BumpFileName(int set = 1) => WithSet("bump", set);

    /// <summary>The loop a distance tier plays (#904): <c>tier-far.wav</c> for the sonar, <c>wall-tier-far.wav</c>
    /// for the walls; one set only, so set B plays these too.</summary>
    public static string FileName(DistanceTier tier, bool wall) => $"{(wall ? "wall-tier" : "tier")}-{Lower(tier)}.wav";

    /// <summary>The landmark chime's file (#905), one set only.</summary>
    public const string LandmarkFileName = "landmark.wav";

    /// <summary>The designed give-up cue's file (#1085), set 1 only: set 2 plays the cue's notes.</summary>
    public const string EnemyGaveUpFileName = "enemy-gave-up.wav";

    /// <summary>Replaces the loaded bank in place (#928 reload key), returning how many files loaded.</summary>
    public int Reload(Func<SoundBank> load)
    {
        ArgumentNullException.ThrowIfNull(load);
        var loaded = load();
        lock (gate)
        {
            bank = loaded;
            return loaded.Count;
        }
    }

    /// <summary>The sonar kind's sound, or null for its tone.</summary>
    public CueSample? For(SonarKind kind) => FindGated(s => FileName(kind, s));

    /// <summary>The wall direction's loop, or null for its tone.</summary>
    public CueSample? For(WallDirection direction) => FindGated(s => FileName(direction, s));

    /// <summary>A distance tier's loop for the sonar or, when <paramref name="wall"/>, the walls (#904); null for the
    /// steady tone.</summary>
    public CueSample? For(DistanceTier tier, bool wall) => FindGated(_ => FileName(tier, wall));

    /// <summary>The landmark chime (#905), <see cref="LandmarkFileName"/>; null for its tone.</summary>
    public CueSample? Landmark() => FindGated(_ => LandmarkFileName);

    /// <summary>A one-shot cue's designed sound (#1085) in set 1, or null for its notes: only
    /// <see cref="Cue.EnemyGaveUp"/> has one so far.</summary>
    public CueSample? For(Cue cue) =>
        cue == Cue.EnemyGaveUp && on() && ActiveSet == 1 ? FindFromBank(_ => EnemyGaveUpFileName) : null;

    /// <summary>The route ping kind's sound, or null for its notes.</summary>
    public CueSample? For(RoutePingKind kind) => FindGated(s => FileName(kind, s));

    /// <summary>The blocked-bump thud (#929) from the active set, regardless of <see cref="FieldFeature.SoundFiles"/>
    /// (since <see cref="FieldFeature.BlockedBump"/> gates it directly); null when the bank holds none.</summary>
    public CueSample? Bump() => FindFromBank(BumpFileName);

    private CueSample? FindGated(Func<int, string> nameForSet) => on() ? FindFromBank(nameForSet) : null;

    private CueSample? FindFromBank(Func<int, string> nameForSet)
    {
        var chosen = NoteActiveSet();
        SoundBank current;
        lock (gate)
        {
            current = bank;
        }
        return current.Find(nameForSet(chosen)) ?? (chosen != 1 ? current.Find(nameForSet(1)) : null);
    }

    private int NoteActiveSet()
    {
        var chosen = ActiveSet;
        var report = false;
        lock (gate)
        {
            if (loggedSet != chosen)
            {
                loggedSet = chosen;
                report = true;
            }
        }
        if (report)
        {
            onSetLogged?.Invoke(chosen == 2 ? "B" : "A");
        }
        return chosen;
    }

    private static string WithSet(string stem, int set) => set == 2 ? $"{stem}-b.wav" : $"{stem}.wav";

#pragma warning disable CA1308 // The files are named in lower case; nothing compares these names as identifiers.
    private static string Lower(Enum value) => value.ToString().ToLowerInvariant();
#pragma warning restore CA1308
}
