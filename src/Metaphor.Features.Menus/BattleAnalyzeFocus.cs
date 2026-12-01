using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks battle's Analyse screen (#255): entering it "Analyse, enemy, skill, n of total", a move "skill, n of
/// total", switching enemy the new enemy's name then its first skill, and on the details key the focused skill's
/// description and the enemy's spoils. Its rows are the skill names fetched after the enemy's name, in the order
/// fetched. Safe to call from several threads.</summary>
/// <remarks>
/// <para>On build 548ddc95 the screen's cursor (<c>BTL_AnalyzeChoice</c>) is on the enemy's skill list, its count the
/// enemy's skills. For each enemy shown the game fetches, in one burst, the enemy's name from the enemy names file with
/// flags 9, then each skill's name (flags 9) and description (flags 7), then the spoils with flags 8. Entering, the burst
/// comes just before the cursor; switching enemy, just after it, with the cursor at 0 and only its count changed, which
/// is no screen change, or, from a row below the top, a move to 0 with the new count, said by neither. Seen in the
/// message logs of two by-ear sessions on build 548ddc95 (Steam build 18330018): 2026-11-24 14.37.01 (3642071 to
/// 3643321 ms, two enemies, the switch's order; replayed in BattleAnalyzeFocusTests) and 2026-11-22 13.05.43 (1437239
/// to 1475926 ms, one enemy, the cursor moving over 3 rows; its name serial 151 is in the enemy names file's range but
/// was unlabelled that run). Enemy names were fetched with flags 9 nowhere else in either; with flags 8 they were, by
/// other screens, so those are never spoils. A flags 8 serial the mod can't name (9283 on 2026-11-22) is left out.
/// Opened again from battle's commands, which are no screen, the name may be said before the entering line repeats it.
/// </para>
/// <para>The race, level, HP and affinity grid the screen shows aren't fetched as messages. The battle project gives
/// the level, HP and found affinities from the enemy tables and the battle's units, by the enemy's name serial
/// (<see cref="EnemyOf"/>), said after the name; the race isn't located, so it isn't said. Which spoil is the common
/// one and which the rare is <c>[NEEDS VERIFICATION]</c>; they are said in the order fetched.</para>
/// </remarks>
[FeatureSetting<MenusFeature>(MenusFeature.BattleAnalyse)]
public sealed class BattleAnalyzeFocus : IScreenObserver, ISerialResolveObserver, IScreenDetails
{
    /// <summary>The flags the screen fetches the enemy's name and its skills' names with.</summary>
    public const int NameFlags = 9;

    /// <summary>The flags it fetches a skill's description with.</summary>
    public const int DescriptionFlags = 7;

    /// <summary>The flags it fetches a spoil's name with.</summary>
    public const int SpoilsFlags = 8;

    /// <summary>Battle's Analyse screen, by its owner's class on build 548ddc95 (#255).</summary>
    public static Screen Screen { get; } = new("Analyse", "BTL_AnalyzeChoice@ope@ui@app", OutsideMenus: true);

    private readonly MessageSerials serials;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<long> millisecondsNow;
    private readonly Func<bool> on;
    private readonly Lock gate = new();
    private Page? page;
    private bool onScreen;
    // Whether the page is the one the screen shows now: fetched as it was entered, or on a switch while on it.
    private bool pageShown;
    // The focus's count when last told: a move with another count is a switch of enemy, said by the name fetched after.
    private int? lastCount;

    // One enemy's page: its name serial, its skills' name serials in order, each one's description, its spoils, and
    // when its last fetch came. Saying is whether its name was said on a switch and its first skill is still to say.
    private sealed class Page(int name, long at)
    {
        public int Name { get; } = name;
        public List<int> Skills { get; } = [];
        public Dictionary<int, int> Descriptions { get; } = [];
        public List<int> Spoils { get; } = [];
        public long LastAt { get; set; } = at;
        public bool SayFirstSkill { get; set; }
    }

    /// <summary>Speaks through <paramref name="announcer"/> while <paramref name="on"/>, its names from
    /// <paramref name="serials"/>, timed by <paramref name="millisecondsNow"/>.</summary>
    public BattleAnalyzeFocus(
        MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner, Func<long> millisecondsNow, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(millisecondsNow);
        ArgumentNullException.ThrowIfNull(on);
        this.serials = serials;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.millisecondsNow = millisecondsNow;
        this.on = on;
    }

    /// <summary>What the battle project says after the enemy named by a name serial (#255): its found affinities,
    /// level and HP ("Weak to Fire. Level 67. HP 357 of 1440"), or null for none; none when unset.</summary>
    public Func<int, string?> EnemyOf { get; init; } = _ => null;

    // The enemy's line only while on, so an unspoken one isn't read or logged.
    private string? Enemy(int nameSerial) => on() ? EnemyOf(nameSerial) : null;

    /// <summary>Keeps the page the game fetches; on a switch, says the new enemy's name and then its first skill.
    /// </summary>
    public void Observe(SerialResolved resolve)
    {
        string? say = null;
        var interrupt = false;
        lock (gate)
        {
            var now = millisecondsNow();
            if (resolve.Flags == NameFlags && serials.InFile(resolve.Serial, MessageSerials.EnemyNames))
            {
                page = new Page(resolve.Serial, now) { SayFirstSkill = onScreen };
                pageShown = onScreen;
                if (onScreen)
                {
                    // A switch at the top row told no count: the next move's is the new enemy's.
                    lastCount = null;
                    say = string.Join(". ", new[] { serials.TextOf(resolve.Serial, cleaner), Enemy(resolve.Serial) }
                        .OfType<string>());
                    say = say.Length == 0 ? null : say;
                    interrupt = true;
                }
            }
            else if (page is not { } current || now - current.LastAt > BattleListFocus.BurstMilliseconds)
            {
                return;
            }
            else if (resolve.Flags == NameFlags && serials.InFile(resolve.Serial, MessageSerials.SkillNames))
            {
                current.Skills.Add(resolve.Serial);
                current.LastAt = now;
                if (current.SayFirstSkill)
                {
                    current.SayFirstSkill = false;
                    say = serials.TextOf(resolve.Serial, cleaner);
                }
            }
            else if (resolve.Flags == DescriptionFlags && serials.InFile(resolve.Serial, MessageSerials.SkillDescriptions)
                && current.Skills.Count > 0)
            {
                current.Descriptions[current.Skills.Count - 1] = resolve.Serial;
                current.LastAt = now;
            }
            else if (resolve.Flags == SpoilsFlags && !serials.InFile(resolve.Serial, MessageSerials.EnemyNames))
            {
                current.Spoils.Add(resolve.Serial);
                current.LastAt = now;
            }
        }
        if (say is not null && on())
        {
            announcer.Announce(new Announcement(say, Interrupt: interrupt));
        }
    }

    /// <summary>Speaks the focus on entering the screen or moving on it.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        string line;
        lock (gate)
        {
            if (change.Screen != Screen)
            {
                if (change.Change == ScreenChange.Entered)
                {
                    onScreen = false;
                }
                return;
            }
            if (change.Change == ScreenChange.Left)
            {
                onScreen = false;
                return;
            }
            // Shown again while on it with no new fetch (LB/RB, or on its own, 2026-12-01 by ear): the page stays.
            var shownAgain = change.Change == ScreenChange.Entered && onScreen && pageShown && !Fetched();
            onScreen = true;
            var entered = change.Change == ScreenChange.Entered && !shownAgain;
            var switched = !entered && lastCount is not null && change.Count != lastCount;
            lastCount = change.Count;
            // Shown again, nothing is said: on LB/RB the new enemy's name follows, and the old skill would come between.
            if (switched || shownAgain)
            {
                return;
            }
            // The page is the screen's only when fetched just before its cursor settled; one older came from a visit
            // before, or none was fetched (the reader turned back on), so its rows are said by position.
            if (entered)
            {
                pageShown = Fetched();
            }
            var fresh = pageShown;
            var skill = fresh && change.Index >= 0 && change.Index < page!.Skills.Count
                ? serials.TextOf(page.Skills[change.Index], cleaner)
                : null;
            if (fresh)
            {
                page!.SayFirstSkill = false;
            }
            var item = change.Positioned(skill);
            var head = string.Join(", ", new[] { Screen.Name, fresh ? serials.TextOf(page!.Name, cleaner) : null }
                .OfType<string>());
            // The enemy's own line ends in a full stop, so the skill after it starts a sentence.
            line = !entered ? item
                : fresh && Enemy(page!.Name) is { } enemy ? $"{head}. {enemy}. {item}"
                : $"{head}, {item}";
        }
        if (on())
        {
            announcer.Announce(new Announcement(line, Interrupt: true));
        }
    }

    // Whether the page was fetched just now, as the screen is entered; the caller holds the gate.
    private bool Fetched() =>
        page is { } fetched && millisecondsNow() - fetched.LastAt <= BattleListFocus.RunGapMilliseconds;

    /// <summary>The focused skill's description and the enemy's spoils ("description. Spoils: A, B"), or null on
    /// another screen, while off, or with none known. The enemy's own line was said with its name, so isn't repeated
    /// (2026-12-01 by ear, #255).</summary>
    public string? Details(ScreenEvent focus)
    {
        ArgumentNullException.ThrowIfNull(focus);
        if (focus.Screen != Screen || !on())
        {
            return null;
        }
        lock (gate)
        {
            if (!pageShown || page is not { } shown)
            {
                return null;
            }
            var description = shown.Descriptions.TryGetValue(focus.Index, out var serial)
                ? serials.TextOf(serial, cleaner)
                : null;
            var spoils = shown.Spoils.Select(item => serials.TextOf(item, cleaner)).OfType<string>().ToList();
            var said = spoils.Count > 0 ? $"Spoils: {string.Join(", ", spoils)}" : null;
            // A description ends in its own full stop ("May inflict Paralysis."), so none is added after it.
            return (description, said) switch
            {
                (null, null) => null,
                ({ } only, null) => only,
                (null, { } only) => only,
                ({ } first, { } then) => first.TrimEnd().EndsWith('.') ? $"{first} {then}" : $"{first}. {then}",
            };
        }
    }
}
