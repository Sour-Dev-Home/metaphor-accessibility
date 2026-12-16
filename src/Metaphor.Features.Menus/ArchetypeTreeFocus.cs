using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the Archetype Tree (#220): its character pick, "Archetype Tree", then each row's character and
/// position; on the tree, each archetype the cursor reaches as "&lt;archetype&gt;, rank &lt;n&gt;", the rank the
/// character has earned in it, or "&lt;archetype&gt;, not studied", each cutting off the last (the maintainer's decision
/// of 2026-12-15, #1995: no line and no place in it). The rank is the character's unit's slot for the archetype
/// (<see cref="ArchetypeRank.OfClass"/>), the character the one the tree's layout holds
/// (docs/findings/archetype-tree-character-and-buttons-static.md); unread, the name alone. An archetype the screen shows
/// as "Unknown" is the game's word for that alone, and the details key leaves out its description and affinities, and the
/// name and rank of a needed one the tree doesn't name (#2011, docs/findings/archetype-tree-unknown-static.md). Off (<see cref="CampMenusFeature.ArchetypeTree"/>), the pick says positions only and the tree says nothing, as
/// before. The details key on the tree (#933) says the focused archetype's description, while
/// <see cref="CampMenusFeature.ArchetypeTreeDescription"/> is tested, from <see cref="MessageSerials.ArchetypeHelp"/> at its
/// ClassName position; then, for an "Unknown" one, what
/// unlocks it, the follower and rank its panel shows (#2016); then its study state: "Studied", or the game's requirement line and the archetypes it needs, from
/// the messages the node fetches after its name, and while <see cref="ValuesOn"/> every archetype its study record needs
/// with its rank, and its MAG cost (said until a fetch shows it studied): the game's own figure, follower discounts
/// included, which <see cref="GameCost"/> gives, else the table's, said as before discounts
/// (docs/findings/archetype-study-cost-and-discounts-static.md). Not said, <c>[NEEDS VERIFICATION]</c>:
/// requirements other than archetypes, MAG and that follower (no fetch of them is pinned).
/// Safe to call from several
/// threads.</summary>
/// <remarks>On build 548ddc95 (2026-11-23 evening session, docs/findings/class-name-and-battle-item-tab-serials.md): the
/// pick is <c>AcademiaClassGetCharaSel</c>, which fetches the members' names with flags 9 in row order before its first
/// cursor, the protagonist's row 0 fetching none; the tree has no cursor, and each node it focuses fetches its archetype
/// from <see cref="MessageSerials.ClassNames"/> with flags 10, then a studied node <c>System_Academy_24</c> ("Studied")
/// and one not studied <c>System_Academy_02</c> and a prerequisite archetype with flags 9.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.ArchetypeTree)]
public sealed class ArchetypeTreeFocus : IScreenObserver, ISerialResolveObserver, ICursorObserver, IScreenDetails,
    IArchetypeNodeSpeech
{
    // The study state a node fetches after its name (docs/findings/class-name-and-battle-item-tab-serials.md).
    private const string StudiedLabel = "System_Academy_24";
    private const string RequirementLabel = "System_Academy_02";

    /// <summary>The flags the pick fetches a member's name with.</summary>
    public const int MemberFlags = 9;

    /// <summary>The flags the tree fetches its focused archetype with.</summary>
    public const int NodeFlags = 10;

    /// <summary>The character pick, by its owner's class on build 548ddc95.</summary>
    public static Screen CharacterPick { get; } = new("Archetype Tree", "AcademiaClassGetCharaSel@ope@ui@app");

    // The tree's own choice, which tells no cursor (docs/findings/archetype-tree-scene-and-choice-static.md).
    private const string TreeClass = "AcademiaClassSelectChoice@ope@ui@app";
    private static readonly ScreenEvent OnTheTree = new(ScreenChange.FocusMoved, null, TreeClass, 0, null);

    // The screens of the tree's visit: the pick, and the details and class change it opens
    // (docs/findings/follower-and-archetype-tree-screen-classes-static.md). The tree's own fetches come while one of
    // them is the last screen told.
    private static readonly HashSet<string> TreeScreens = new(StringComparer.Ordinal)
    {
        CharacterPick.ScreenClass,
        TreeClass,
        CursorScreens.AcademiaDetailsClass,
        "AcademiaClassDetailLearnChoice@ope@ui@app",
        ArchetypeChangeFocus.Screen.ScreenClass,
    };

    private readonly MessageSerials serials;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly ArchetypeNodeNames names;
    private readonly Func<bool> on;
    private readonly Lock gate = new();
    private readonly List<int> members = [];
    private bool runOpen;
    private bool inTree;
    private bool onPick;

    // The node focused since the last cursor input, and what it fetched after its name: "Studied", or the requirement
    // line and the archetypes it needs (#933).
    private int? node;
    private int? studyState;
    private readonly List<int> prerequisites = [];

    // What unlocks the focused node when it is shown as Unknown, from the tree's panel (#2016).
    private ArchetypeUnlock? unlock;

    // The archetype the list's step says itself (#1728), by its ClassName serial: its next focus isn't said, nor, while
    // the step is on its way (quietOthers), any other.
    private int? quiet;
    private bool quietOthers;

    // The MAG the game gave for an archetype as the tree shows it (#933), by class ID.
    private (int Id, int Mag)? gameCost;

    /// <param name="serials">The game's messages by serial.</param>
    /// <param name="announcer">Where the lines are said: the menus' speech.</param>
    /// <param name="cleaner">Cleans a message's text for speech.</param>
    /// <param name="on">Whether the names and the tree are said, read at each line.</param>
    public ArchetypeTreeFocus(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(on);
        this.serials = serials;
        this.announcer = announcer;
        this.cleaner = cleaner;
        names = new ArchetypeNodeNames(serials, cleaner);
        this.on = on;
    }

    /// <summary>The protagonist's name as the player typed it, or null when it can't be read: the pick's row 0.</summary>
    public Func<string?>? ProtagonistName { get; init; }

    /// <summary>The party units' archetypes, for the earned ranks (#1995); null says none.</summary>
    public IUnitArchetypes? Units { get; init; }

    /// <summary>The tree's frames as the list last saw them (#1995); null before it is made.</summary>
    public Func<IArchetypeTreeShown?> Shown { get; init; } = () => null;

    /// <summary>Whether the details key says the archetype's description first (#933), read at each press; unset, it
    /// doesn't.</summary>
    public Func<bool>? Describe { get; init; }

    /// <summary>Told when a node is focused on the tree's visit (#2026): the pick's cursor reporting again after it is
    /// back on the pick, not a redraw, so it is said again. Unset, nothing.</summary>
    public Action? Visited { get; init; }

    /// <summary>Speaks the pick's row, and notes whether the tree's visit goes on.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Change != ScreenChange.Left)
        {
            lock (gate)
            {
                onPick = change.ScreenClass == CharacterPick.ScreenClass;
                // The details the tree opens may reach here named as any details view is (#1973): no end of the visit.
                inTree = TreeScreens.Contains(change.ScreenClass)
                    || (inTree && change.ScreenClass == SkillGetScreens.ScreenClass);
                // A step left unfinished when the tree closed, or before a new pick, quiets nothing after it.
                if (!inTree || (change.Screen == CharacterPick && change.Change == ScreenChange.Entered))
                {
                    quiet = null;
                }
            }
        }
        if (change.Change == ScreenChange.Left)
        {
            lock (gate)
            {
                onPick = false;
            }
        }
        if (change.Screen != CharacterPick || change.Change == ScreenChange.Left || change.Index < 0)
        {
            return;
        }
        string? name = null;
        if (on())
        {
            int? member;
            lock (gate)
            {
                member = change.Index >= 1 && change.Index <= members.Count ? members[change.Index - 1] : null;
            }
            name = change.Index == 0 ? ProtagonistName?.Invoke()
                : member is { } serial ? serials.TextOf(serial, cleaner) : null;
        }
        var row = change.Positioned(name);
        announcer.Announce(new Announcement(
            change.Change == ScreenChange.Entered ? $"{CharacterPick.Name}, {row}" : row, Interrupt: true));
    }

    /// <summary>Takes the pick's member names, and speaks each archetype the tree focuses.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (resolve.Flags == MemberFlags && serials.InFile(resolve.Serial, MessageSerials.CharacterNames))
        {
            lock (gate)
            {
                if (!runOpen)
                {
                    members.Clear();
                    runOpen = true;
                }
                members.Add(resolve.Serial);
            }
            return;
        }
        if (resolve.Flags != NodeFlags)
        {
            TakeStudyState(resolve);
            return;
        }
        if (!on())
        {
            return;
        }
        // Opened from a talk, the tree has no pick before it: its own frames say it is up (#1995). A scene shows the tree
        // too, so without a visit its nodes are said only while it takes input: that a scene's takes none, and that a tree
        // opened from a talk takes it by its first fetch, are [NEEDS VERIFICATION] by ear.
        var shown = Shown();
        var up = shown is { IsShown: true };
        bool visiting;
        bool fromPick;
        lock (gate)
        {
            visiting = inTree;
            fromPick = onPick;
        }
        if (!visiting && !up)
        {
            return;
        }
        // An Unknown node fetches no archetype, so the one under the cursor tells which it is (#2011).
        var secret = names.IsSecret(resolve.Serial);
        var id = secret ? shown?.Focused : names.ClassIdOf(resolve.Serial);
        if ((secret ? names.Unknown : names.Line(resolve.Serial, Slots(shown))) is { } line)
        {
            bool said;
            lock (gate)
            {
                node = resolve.Serial;
                studyState = null;
                unlock = null;
                prerequisites.Clear();
                var awaited = quiet is not null && quiet == (id is { } some ? names.SerialOf(some) : resolve.Serial);
                said = (visiting || shown is { TakesInput: true }) && (quiet is null || (!quietOthers && !awaited));
                if (awaited)
                {
                    quiet = null;
                }
            }
            if (fromPick)
            {
                Visited?.Invoke();
            }
            if (said)
            {
                announcer.Announce(new Announcement(line, Interrupt: true));
            }
        }
    }

    /// <inheritdoc/>
    public string? Line(int id)
    {
        var shown = Shown();
        return names.SerialOf(id) is not { } serial ? null
            : shown?.IsUnnamed(id) == true ? names.Unknown
            : names.Line(serial, Slots(shown));
    }

    // The archetype slots of the character whose tree is shown: unit n is character n (MemberRanks).
    private byte[]? Slots(IArchetypeTreeShown? shown) =>
        shown?.Character is { } unit && Units is { } units && unit >= 1 && unit <= units.LastUnit ? units.Read(unit) : null;

    /// <inheritdoc/>
    public ArchetypeNodeName? Name(int id) => names.Name(id);

    /// <summary>The list's step says archetype <paramref name="id"/> itself (#1728): its next focus isn't said, and
    /// with <paramref name="others"/> no other archetype's either until then, since the cursor's way there may cross
    /// them; null clears it.</summary>
    public void Quiet(int? id, bool others)
    {
        var serial = id is { } some ? names.SerialOf(some) : null;
        lock (gate)
        {
            quiet = serial;
            quietOthers = serial is not null && others;
        }
    }

    /// <inheritdoc/>
    public bool WantsCost => on() && Tables is not null && ValuesOn();

    /// <inheritdoc/>
    public void GameCost(int id, int? mag)
    {
        lock (gate)
        {
            gameCost = mag is { } some ? (id, some) : null;
        }
    }

    /// <inheritdoc/>
    public bool WantsUnlock
    {
        get
        {
            lock (gate)
            {
                return unlock is null && node is { } current && names.IsSecret(current);
            }
        }
    }

    /// <inheritdoc/>
    public void Unlock(ArchetypeUnlock unlock)
    {
        lock (gate)
        {
            this.unlock = unlock;
        }
    }

    /// <summary>Whether the tree itself has the focus: a node focused in its visit, and no cursor input since. The tree
    /// has no cursor, so the last screen told is still the one before it (#1973).</summary>
    public bool OnNode
    {
        get
        {
            lock (gate)
            {
                return inTree && node is not null;
            }
        }
    }

    /// <summary>The focus the details key answers for while a node has it and the tree takes input (#1995): the tree has
    /// no cursor, so no screen event tells it, and opened from a talk there is none before it. Null otherwise.</summary>
    public ScreenEvent? NodeFocus
    {
        get
        {
            bool focused;
            lock (gate)
            {
                focused = node is not null;
            }
            return focused && on() && Shown() is { TakesInput: true } ? OnTheTree : null;
        }
    }

    /// <summary>The focused node's details for the details key on the tree (#933): its description when
    /// <see cref="Describe"/> is on, or what unlocks an "Unknown" one, then its study state; null off the tree, before a node is focused, when nothing is
    /// known for it, or when it is off.</summary>
    public string? Details(ScreenEvent focus)
    {
        ArgumentNullException.ThrowIfNull(focus);
        if (!on() || !(TreeScreens.Contains(focus.ScreenClass) || (OnNode && focus.ScreenClass == SkillGetScreens.ScreenClass)))
        {
            return null;
        }
        int focused;
        int? state;
        int[] needed;
        (int Id, int Mag)? shown;
        ArchetypeUnlock? condition;
        lock (gate)
        {
            if (node is not { } current)
            {
                return null;
            }
            focused = current;
            state = studyState;
            needed = [.. prerequisites];
            shown = gameCost;
            condition = unlock;
        }
        var tree = Shown();
        bool IsUnnamed(int id) => tree?.IsUnnamed(id) == true;
        // An Unknown node's fetch doesn't say which it is: the one under the cursor now, if the tree doesn't name that.
        var classId = !names.IsSecret(focused) ? names.ClassIdOf(focused)
            : tree?.Focused is { } under && IsUnnamed(under) ? under : null;
        var secret = names.IsSecret(focused) || (classId is { } which && IsUnnamed(which));
        var description = !secret && Describe?.Invoke() == true ? names.Description(focused) : null;
        var tables = ValuesOn() ? Tables : null;
        var studied = state is { } known && serials.FindBySerial(known)?.Label == StudiedLabel;
        // Every archetype the record needs, from the table, when it names them all; else the ones the tree fetched.
        var listed = !studied && classId is { } own && tables is not null
            ? tables.Prerequisites(own).Select(need => IsUnnamed(need.ClassId) ? names.Unknown : Needed(need)).ToArray()
            : [];
        // The panel shows a studied archetype no condition, so what it was last filled with is another one's.
        var unlocks = !studied && condition is not null ? names.UnlockLine(condition) : null;
        string?[] parts = [description, unlocks, state is { } study ? serials.TextOf(study, cleaner) : null,
            .. listed.Length > 0 && listed.All(name => name is not null)
                ? listed
                : studied ? [] : needed.Select(serial => Needed(tables, classId, serial)),
            studied || classId is not { } costly || tables is null ? null : Cost(tables, costly, shown),
            !secret && classId is { } id && tables?.Affinities(id) is { } affinities ? AffinityWords.Describe(affinities) : null];
        var said = SpeechJoin.Parts(parts);
        return said.Length > 0 ? said : null;
    }

    /// <summary>The archetype tables (#160, #933): the details add each archetype the focused one needs with its rank,
    /// its MAG cost (unless it is studied) and its affinities while <see cref="ValuesOn"/>. Null says none.
    /// </summary>
    public IArchetypeTables? Tables { get; init; }

    /// <summary>Whether <see cref="Tables"/> is used, read at each press; off when not given.</summary>
    public Func<bool> ValuesOn { get; init; } = () => false;

    // A needed archetype's name, with the rank studying the focused one needs of it when the tables give it (#933).
    private string? Needed(IArchetypeTables? tables, int? classId, int neededSerial)
    {
        if (neededSerial == ArchetypeNodeNames.UnnamedNeed)
        {
            return names.Unknown;
        }
        var name = ClassNames.Text(serials, neededSerial, cleaner);
        return name is not null && classId is { } id && names.ClassIdOf(neededSerial) is { } needed
            && tables?.NeededRank(id, needed) is { } rank
                ? string.Create(CultureInfo.InvariantCulture, $"{name} rank {rank}")
                : name;
    }

    // A needed archetype from the study table as "<name> rank <n>", or null when it has no name (#933).
    private string? Needed(ArchetypePrerequisite need) =>
        names.SerialOf(need.ClassId) is { } serial && ClassNames.Text(serials, serial, cleaner) is { } name
            ? string.Create(CultureInfo.InvariantCulture, $"{name} rank {need.Rank}")
            : null;

    // The MAG studying class classId costs: the game's own figure, discounts included, when it gave one for this
    // archetype; else the table's, said as before discounts, since a follower's ability can lower it (#933).
    private static string? Cost(IArchetypeTables tables, int classId, (int Id, int Mag)? shown)
    {
        if (shown is { } game && game.Id == classId)
        {
            return game.Mag > 0 ? string.Create(CultureInfo.InvariantCulture, $"{game.Mag} MAG") : null;
        }
        return tables.StudyCost(classId) is { } cost
            ? string.Create(CultureInfo.InvariantCulture, $"{cost} MAG before discounts")
            : null;
    }

    /// <summary>Ends the pick's run of names, and the node's focus: a cursor input means a screen with a cursor has it.
    /// </summary>
    public void Observe(CursorInput input)
    {
        lock (gate)
        {
            runOpen = false;
            node = null;
        }
    }

    // After a node's name: "Studied", or the archetypes it needs (flags 9, or "???" for one the tree doesn't name) and the
    // requirement line, in either order: the 2026-12-15 log has the archetypes first.
    private void TakeStudyState(SerialResolved resolve)
    {
        var label = serials.FindBySerial(resolve.Serial)?.Label;
        lock (gate)
        {
            if (node is null)
            {
                return;
            }
            if (label is StudiedLabel or RequirementLabel)
            {
                studyState = resolve.Serial;
            }
            else if (resolve.Serial == ArchetypeNodeNames.UnnamedNeed
                || (resolve.Flags == MemberFlags && serials.InFile(resolve.Serial, MessageSerials.ClassNames)
                    && !prerequisites.Contains(resolve.Serial)))
            {
                prerequisites.Add(resolve.Serial);
            }
        }
    }
}
