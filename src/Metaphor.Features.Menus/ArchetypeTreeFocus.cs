using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the Archetype Tree (#220): its character pick, "Archetype Tree", then each row's character and
/// position; on the tree, each archetype the cursor reaches as "&lt;archetype&gt;, &lt;line&gt;, rank &lt;n&gt;", each
/// cutting off the last. The rank is the archetype's place in its line (<see cref="ClassNames"/>), the tree's position
/// until #220 settles another. Off (<see cref="CampMenusFeature.ArchetypeTree"/>), the pick says positions only and the tree says nothing, as
/// before. The details key on the tree (#933) says the focused archetype's description, while
/// <see cref="CampMenusFeature.ArchetypeTreeDescription"/> is tested, from <see cref="MessageSerials.ArchetypeHelp"/> at its
/// ClassName position; then its study state: "Studied", or the game's requirement line and the archetypes it needs, from
/// the messages the node fetches after its name, and while <see cref="ValuesOn"/> every archetype its study record needs
/// with its rank, and its MAG cost (said until a fetch shows it studied): the game's own figure, follower discounts
/// included, which <see cref="GameCost"/> gives, else the table's, said as before discounts
/// (docs/findings/archetype-study-cost-and-discounts-static.md). Not said, <c>[NEEDS VERIFICATION]</c>:
/// requirements other than archetypes and MAG (no fetch of them is pinned), and the follower each archetype is tied to.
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

    // An archetype's description, numbered from 1 by its ClassName position.
    private const string HelpPrefix = "Academy_Text_HELP_CLASS";

    /// <summary>The flags the pick fetches a member's name with.</summary>
    public const int MemberFlags = 9;

    /// <summary>The flags the tree fetches its focused archetype with.</summary>
    public const int NodeFlags = 10;

    // The archetype lines' first serial, ATCategoryName_01 (docs/findings/equipment-character-archetype-serials-static.md):
    // line n is the serial before it plus n, checked against its label.
    private const int LinesBeforeFirst = 9440;

    /// <summary>The character pick, by its owner's class on build 548ddc95.</summary>
    public static Screen CharacterPick { get; } = new("Archetype Tree", "AcademiaClassGetCharaSel@ope@ui@app");

    // The screens of the tree's visit: the pick, and the details and class change it opens
    // (docs/findings/follower-and-archetype-tree-screen-classes-static.md). The tree's own fetches come while one of
    // them is the last screen told.
    private static readonly HashSet<string> TreeScreens = new(StringComparer.Ordinal)
    {
        CharacterPick.ScreenClass,
        "AcademiaClassSelectChoice@ope@ui@app",
        CursorScreens.AcademiaDetailsClass,
        "AcademiaClassDetailLearnChoice@ope@ui@app",
        "AcademiaClassChangeConfirm@ope@ui@app",
    };

    private readonly MessageSerials serials;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<bool> on;
    private readonly Lock gate = new();
    private readonly List<int> members = [];
    private bool runOpen;
    private bool inTree;

    // The node focused since the last cursor input, and what it fetched after its name: "Studied", or the requirement
    // line and the archetypes it needs (#933).
    private int? node;
    private int? studyState;
    private readonly List<int> prerequisites = [];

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
        this.on = on;
    }

    /// <summary>The protagonist's name as the player typed it, or null when it can't be read: the pick's row 0.</summary>
    public Func<string?>? ProtagonistName { get; init; }

    /// <summary>Whether the details key says the archetype's description first (#933), read at each press; unset, it
    /// doesn't.</summary>
    public Func<bool>? Describe { get; init; }

    /// <summary>Speaks the pick's row, and notes whether the tree's visit goes on.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Change != ScreenChange.Left)
        {
            lock (gate)
            {
                inTree = TreeScreens.Contains(change.ScreenClass);
                // A step left unfinished when the tree closed, or before a new pick, quiets nothing after it.
                if (!inTree || (change.Screen == CharacterPick && change.Change == ScreenChange.Entered))
                {
                    quiet = null;
                }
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
        lock (gate)
        {
            if (!inTree)
            {
                return;
            }
        }
        if (Node(resolve.Serial) is { } line)
        {
            bool said;
            lock (gate)
            {
                node = resolve.Serial;
                studyState = null;
                prerequisites.Clear();
                said = quiet is null || (!quietOthers && quiet != resolve.Serial);
                if (quiet == resolve.Serial)
                {
                    quiet = null;
                }
            }
            if (said)
            {
                announcer.Announce(new Announcement(line, Interrupt: true));
            }
        }
    }

    /// <summary>"&lt;archetype&gt;, &lt;line&gt;, rank &lt;n&gt;" for class id <paramref name="id"/> (its ClassName
    /// position from 1: docs/findings/class-id-is-class-name-position.md), or null when it isn't a used archetype.
    /// </summary>
    public string? Line(int id) => SerialOf(id) is { } serial ? Node(serial) : null;

    /// <summary>Class id <paramref name="id"/>'s name, line and rank in its line, from its ClassName label; null when it
    /// isn't a used archetype.</summary>
    public ArchetypeNodeName? Name(int id)
    {
        if (SerialOf(id) is not { } serial || ClassNames.Place(serials, serial) is not { } place
            || ClassNames.Text(serials, serial, cleaner) is not { } name)
        {
            return null;
        }
        return new ArchetypeNodeName(name, place.Line, LineText(place.Line), place.Rank);
    }

    /// <summary>The list's step says archetype <paramref name="id"/> itself (#1728): its next focus isn't said, and
    /// with <paramref name="others"/> no other archetype's either until then, since the cursor's way there may cross
    /// them; null clears it.</summary>
    public void Quiet(int? id, bool others)
    {
        var serial = id is { } some ? SerialOf(some) : null;
        lock (gate)
        {
            quiet = serial;
            quietOthers = serial is not null && others;
        }
    }

    /// <summary>"studied" or "not studied" once the focused archetype <paramref name="id"/> fetched its study state
    /// (System_Academy_24 or _02); null before, or when another archetype is focused.</summary>
    public string? State(int id)
    {
        if (SerialOf(id) is not { } serial)
        {
            return null;
        }
        int? state;
        lock (gate)
        {
            if (node != serial)
            {
                return null;
            }
            state = studyState;
        }
        return state is { } fetched
            ? serials.FindBySerial(fetched)?.Label == StudiedLabel ? "studied" : "not studied"
            : null;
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

    private int? SerialOf(int id) => id is >= 1 and <= ArchetypeTreeLayout.MaxNodes
        ? serials.SerialAt(MessageSerials.ClassNames, id - 1)
        : null;

    /// <summary>The focused node's details for the details key on the tree (#933): its description when
    /// <see cref="Describe"/> is on, then its study state; null off the tree, before a node is focused, when nothing is
    /// known for it, or when it is off.</summary>
    public string? Details(ScreenEvent focus)
    {
        ArgumentNullException.ThrowIfNull(focus);
        if (!on() || !TreeScreens.Contains(focus.ScreenClass))
        {
            return null;
        }
        int focused;
        int? state;
        int[] needed;
        (int Id, int Mag)? shown;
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
        }
        var description = Describe?.Invoke() == true ? Description(focused) : null;
        var tables = ValuesOn() ? Tables : null;
        var classId = ClassIdOf(focused);
        var studied = state is { } known && serials.FindBySerial(known)?.Label == StudiedLabel;
        // Every archetype the record needs, from the table, when it names them all; else the ones the tree fetched.
        var listed = !studied && classId is { } own && tables is not null
            ? tables.Prerequisites(own).Select(Needed).ToArray()
            : [];
        string?[] parts = [description, state is { } study ? serials.TextOf(study, cleaner) : null,
            .. listed.Length > 0 && listed.All(name => name is not null)
                ? listed
                : needed.Select(serial => Needed(tables, classId, serial)),
            studied || classId is not { } costly || tables is null ? null : Cost(tables, costly, shown),
            classId is { } id && tables?.Affinities(id) is { } affinities ? AffinityWords.Describe(affinities) : null];
        var said = string.Join(", ", parts.OfType<string>().Where(part => part.Length > 0));
        return said.Length > 0 ? said : null;
    }

    /// <summary>The archetype tables (#160, #933): the details add each archetype the focused one needs with its rank,
    /// its MAG cost (unless it is studied) and its affinities while <see cref="ValuesOn"/>. Null says none.
    /// </summary>
    public IArchetypeTables? Tables { get; init; }

    /// <summary>Whether <see cref="Tables"/> is used, read at each press; off when not given.</summary>
    public Func<bool> ValuesOn { get; init; } = () => false;

    // A node's class ID: its ClassName.msg position from 1 (docs/findings/class-id-is-class-name-position.md).
    private int? ClassIdOf(int classSerial) =>
        serials.InFile(classSerial, MessageSerials.ClassNames) && serials.SerialAt(MessageSerials.ClassNames, 0) is { } first
            ? classSerial - first + 1
            : null;

    // A needed archetype's name, with the rank studying the focused one needs of it when the tables give it (#933).
    private string? Needed(IArchetypeTables? tables, int? classId, int neededSerial)
    {
        var name = ClassNames.Text(serials, neededSerial, cleaner);
        return name is not null && classId is { } id && ClassIdOf(neededSerial) is { } needed
            && tables?.NeededRank(id, needed) is { } rank
                ? string.Create(CultureInfo.InvariantCulture, $"{name} rank {rank}")
                : name;
    }

    // A needed archetype from the study table as "<name> rank <n>", or null when it has no name (#933).
    private string? Needed(ArchetypePrerequisite need) =>
        SerialOf(need.ClassId) is { } serial && ClassNames.Text(serials, serial, cleaner) is { } name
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

    // After a node's name: "Studied", or the requirement line followed by the archetypes it needs (flags 9).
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
                prerequisites.Clear();
            }
            else if (resolve.Flags == MemberFlags && serials.InFile(resolve.Serial, MessageSerials.ClassNames)
                && studyState is { } state && serials.FindBySerial(state)?.Label == RequirementLabel
                && !prerequisites.Contains(resolve.Serial))
            {
                prerequisites.Add(resolve.Serial);
            }
        }
    }

    // The archetype's description: the help message at its ClassName position, which the tree looks up by that position
    // (docs/findings/archetype-description-serials-static.md); null when the file isn't kept, the label isn't that
    // position's or the slot is unused.
    private string? Description(int classSerial)
    {
        if (serials.SerialAt(MessageSerials.ClassNames, 0) is not { } first
            || serials.SerialAt(MessageSerials.ArchetypeHelp, classSerial - first) is not { } help
            || serials.FindBySerial(help)?.Label != FormattableString.Invariant($"{HelpPrefix}{classSerial - first + 1:00}"))
        {
            return null;
        }
        return serials.TextOf(help, cleaner) is { } text && !text.StartsWith('@') ? text : null;
    }

    // "<archetype>, <line>, rank <n>", or null for a serial that isn't a used archetype.
    private string? Node(int serial)
    {
        if (ClassNames.Place(serials, serial) is not { } place || ClassNames.Text(serials, serial, cleaner) is not { } name)
        {
            return null;
        }
        return string.Join(", ", new[] { name, LineText(place.Line), $"rank {place.Rank}" }.OfType<string>());
    }

    // Line n's name, ATCategoryName_n, checked against its label.
    private string? LineText(int line)
    {
        var lineSerial = LinesBeforeFirst + line;
        return ClassNames.Line(serials, lineSerial) == line ? serials.TextOf(lineSerial, cleaner) : null;
    }
}
