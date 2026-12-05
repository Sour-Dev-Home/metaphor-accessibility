using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The generated navigation sounds (#841, #928, #929) the sonar, the wall tones, the route pings and the
/// blocked-bump cue play: the files <c>tools/Metaphor.NavSounds</c> writes to <c>data/sounds/</c>, which ship in the
/// mod folder in three sets for A/B checks (<see cref="SoundSet"/>). Each lookup gives the active set's file while
/// <see cref="FieldFeature.SoundFiles"/> is on and the file loaded (falling back to set A when another set's file is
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
    /// to C (3) from <paramref name="set"/> on each lookup and reporting changes to <paramref name="onSetLogged"/>.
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

    /// <summary>The settings file's <c>limits.field.soundSet</c> (#928), Core's <see cref="SampledSounds.SoundSet"/> so
    /// the battle reads it too.</summary>
    public static SliderLimit SoundSet => SampledSounds.SoundSet;

    /// <summary>Whether set 3 plays the sampled sounds (ADR 0033, #636): a <c>sampled-</c> file comes before the set's
    /// own, and the generated one fills any sound without it. Set before the first lookup.</summary>
    public Func<bool> Sampled { get; init; } = () => false;

    /// <summary>No sounds: every feature plays its tones.</summary>
    public static NavSamples None { get; } = new(SoundBank.Empty, () => false);

    /// <summary>The active sound-set number, 1 to 3.</summary>
    public int ActiveSet => Math.Clamp(set(), 1, WholeSet);

    /// <summary>The active sound set's label, <c>A</c>, <c>B</c> or <c>C</c>, logged on F8 marks and reloads (#928).
    /// </summary>
    public string ActiveSetName => Name(ActiveSet);

    /// <summary>How long the sonar plays <paramref name="file"/>, a sound this set gave: the whole file in set 3, whose
    /// sounds carry their own lengths and envelopes (#1085), or null for the sonar length setting's cut.</summary>
    public int? WholeMilliseconds(CueSample? file) =>
        ActiveSet == WholeSet && file is { Samples.Length: > 0 } ? file.Milliseconds : null;

    /// <summary>The file a sonar kind plays: <c>sonar-people.wav</c> in set 1, <c>sonar-people-b.wav</c> in set 2,
    /// <c>sonar-people-c.wav</c> in set 3.</summary>
    public static string FileName(SonarKind kind, int set = 1) => WithSet($"sonar-{Lower(kind)}", set);

    /// <summary>The loop a wall direction plays: <c>wall-ahead.wav</c> in set 1, <c>wall-ahead-b.wav</c> in set 2.
    /// </summary>
    public static string FileName(WallDirection direction, int set = 1) => WithSet($"wall-{Lower(direction)}", set);

    /// <summary>The pad loop a wall direction plays when <c>field.wallSound</c> is pad (#1085): <c>wall-pad-ahead.wav</c>
    /// and so on, one set only.</summary>
    public static string PadFileName(WallDirection direction) => $"wall-pad-{Lower(direction)}.wav";

    /// <summary>The file a route ping kind plays: <c>route-straight.wav</c>, <c>route-around.wav</c>,
    /// <c>route-nopath.wav</c> (with <c>-b</c> in set 2).</summary>
    public static string FileName(RoutePingKind kind, int set = 1) => WithSet($"route-{Lower(kind)}", set);

    /// <summary>The file the blocked-bump cue (#929) plays: <c>bump.wav</c> in set 1, <c>bump-b.wav</c> in set 2.
    /// </summary>
    public static string BumpFileName(int set = 1) => WithSet("bump", set);

    /// <summary>The landmark chime's file (#905), one set only.</summary>
    public const string LandmarkFileName = "landmark.wav";

    /// <summary>The sight-zone sizzle's file (#693, <see cref="SightZoneSound.Sizzle"/>), one set only.</summary>
    public const string SightZoneFileName = "sight-zone.wav";

    /// <summary>The designed give-up cue's file (#1085), set 1 only: set 2 plays the cue's notes.</summary>
    public const string EnemyGaveUpFileName = "enemy-gave-up.wav";

    /// <summary>The designed notice cue's file (#649), played in sets 1 and 3 (<see cref="For(Cue)"/>); set 2 plays the
    /// cue's notes.</summary>
    public const string EnemyNoticedFileName = "enemy-noticed.wav";

    /// <summary>The designed strike-in-reach cue's file (#186), set 1 only, as the give-up cue's.</summary>
    public const string StrikeInReachFileName = "strike-in-reach.wav";

    /// <summary>The designed Squad Battle cue's file (#1583), set 1 only, as the give-up cue's.</summary>
    public const string SquadBattleInReachFileName = "squad-battle-in-reach.wav";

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

    /// <summary>The wall direction's pad loop (#1085), <see cref="PadFileName"/>, regardless of
    /// <see cref="FieldFeature.SoundFiles"/> (choosing the pad asks for it); null when the bank holds none.</summary>
    public CueSample? Pad(WallDirection direction) => FindFromBank(_ => PadFileName(direction));

    /// <summary>The landmark chime (#905), <see cref="LandmarkFileName"/>; null for its tone.</summary>
    public CueSample? Landmark() => FindGated(_ => LandmarkFileName);

    /// <summary>The sight-zone warning's <paramref name="sound"/> (#693), <see cref="SightZoneSounds.FileName"/>; null
    /// for its tone.</summary>
    public CueSample? SightZone(SightZoneSound sound) => FindGated(_ => SightZoneSounds.FileName(sound));

    /// <summary>A one-shot cue's designed sound (#1085) in sets 1 and 3, or null for its notes: only
    /// <see cref="Cue.EnemyNoticed"/> and <see cref="Cue.EnemyGaveUp"/> (#649), <see cref="Cue.StrikeInReach"/> (#186)
    /// and <see cref="Cue.SquadBattleInReach"/> (#1583) have one so far. Set 3 plays the cue's own <c>-c</c> file when
    /// the folder has one (#649), and a <c>sampled-</c> one before it with <see cref="Sampled"/> on (ADR 0033, #636), and set 1's otherwise.</summary>
    public CueSample? For(Cue cue)
    {
        var name = cue switch
        {
            Cue.EnemyNoticed => EnemyNoticedFileName,
            Cue.EnemyGaveUp => EnemyGaveUpFileName,
            Cue.StrikeInReach => StrikeInReachFileName,
            Cue.SquadBattleInReach => SquadBattleInReachFileName,
            _ => null,
        };
        return name is not null && on() && ActiveSet != 2 ? FindFromBank(s => WithSet(Path.GetFileNameWithoutExtension(name), s)) : null;
    }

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
        var sampled = chosen == SampledSounds.Set && Sampled()
            ? current.Find(SampledSounds.FileName(nameForSet(1)))
            : null;
        return sampled ?? current.Find(nameForSet(chosen)) ?? (chosen != 1 ? current.Find(nameForSet(1)) : null);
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
            onSetLogged?.Invoke(Name(chosen));
        }
        return chosen;
    }

    // Set 3 (#1085 round 2) is the highest set and the one whose sonar files play whole.
    private const int WholeSet = 3;

    private static string Name(int set) => set switch
    {
        2 => "B",
        WholeSet => "C",
        _ => "A",
    };

    private static string WithSet(string stem, int set) => set switch
    {
        2 => $"{stem}-b.wav",
        WholeSet => $"{stem}-c.wav",
        _ => $"{stem}.wav",
    };

#pragma warning disable CA1308 // The files are named in lower case; nothing compares these names as identifiers.
    private static string Lower(Enum value) => value.ToString().ToLowerInvariant();
#pragma warning restore CA1308
}
