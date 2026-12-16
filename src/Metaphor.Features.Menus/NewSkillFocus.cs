using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the Archetype details skill list that opens after a battle when a member learns a skill (#219), as the
/// camp Skill list speaks its own (<see cref="SkillFocus"/>): on opening the archetype and member, then the tab, the
/// skill and its position; each move the skill and position; each tab switch the tab's name first. The details key
/// reads the skill's description. A view with one tab fetches no tab names, so it opens with <see cref="OneTabName"/>
/// instead (#1973); what <see cref="Facts"/> knows of the archetype follows an opening, queued. Names are the ones the
/// game fetched: the tabs' (<c>MainMenu_Skill_06</c> to <c>_08</c>, in the order fetched), each row's skill name, the
/// member's and the archetype's. Each line cuts off the last. The Akademeia's study page opens with its cursor held
/// (<see cref="ScreenModes.CursorHeld"/>, #1997), so it names every skill as it opens, with no position, and the details
/// key reads every skill's description; once the page's skills button frees the cursor, the focused skill is said and
/// the list reads as any other. A view that opened with its cursor free says nothing as it is held or freed. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam 18330018) the view fetched each row's description (flags 7) just before its name
/// (flags 9), the reverse of the camp list, and each tab has its own cursor manager; going back to a tab fetched nothing
/// (docs/raw-sources/new-skill-view-message-log-2026-12-01.md). The camp's details views (from Equipment or Status) come
/// the same way. A view opens with a fetch of <c>System_Class_Detail</c>, which a tab switch doesn't make, though some
/// switches fetch the tab names again (docs/findings/archetype-details-open-and-tab-switch-logged.md); the opening
/// says "&lt;archetype&gt;, &lt;character&gt;, &lt;tab&gt;". The game's own tab index (<c>+0x1738</c> of the view's
/// owner) isn't read: no hook sees the owner, since its tab getter is byte-identical in three classes and a hook needs
/// one match. So a view opens on its first tab, as the setup sets it, and the tab names follow the managers in the order
/// they first show after that: a first switch to the left would name the wrong tab, <c>[NEEDS VERIFICATION]</c> by ear
/// (#219). Which row is the skill just learned isn't known, so the opening doesn't say it.</remarks>
// The details views this list is, each reaching the cursor events as details:skills: the new-skill view
// (docs/findings/result-class-detail-owner-static.md), the camp's from Status and Equipment
// (docs/findings/archetype-details-open-and-tab-switch-logged.md), and battle's archetype change, which on build
// 548ddc95 is a ClassDetailBase<CampArchetypeDetailLayout> with the camp's getter and setup
// (docs/findings/battle-class-change-and-order-move-static.md); that battle's fetches match is [NEEDS VERIFICATION].
[CoversScreen("ResultClassDetail@ope@ui@app", SkillGetScreens.ScreenClass)]
[CoversScreen("StatusMenuClassDetailChoice@ope@ui@app", SkillGetScreens.ScreenClass)]
[CoversScreen("EquipClassDetailChoice@ope@ui@app", SkillGetScreens.ScreenClass)]
[CoversScreen("BTL_ClassChange@ope@ui@app", SkillGetScreens.ScreenClass)]
// The Archetype Tree's (#1973): the tree's details share the camp view's layout and getter, and the study view has a
// getter of the same code; which of the two the 2026-12-15 session opened is [NEEDS VERIFICATION]
// (docs/findings/archetype-details-one-tab-and-change-confirm.md).
[CoversScreen(CursorScreens.AcademiaDetailsClass, SkillGetScreens.ScreenClass)]
[CoversScreen("AcademiaClassDetailLearnChoice@ope@ui@app", SkillGetScreens.ScreenClass)]
[FeatureSetting<CampMenusFeature>(CampMenusFeature.NewSkillView)]
public sealed class NewSkillFocus : IScreenObserver, ISerialResolveObserver, ICursorObserver, IScreenDetails
{
    /// <summary>The view, named from its unclassed cursor by <see cref="SkillGetScreens"/>; shown outside the menus.
    /// </summary>
    public static Screen Screen { get; } = new("New skill", SkillGetScreens.ScreenClass, OutsideMenus: true);

    /// <summary>What a view with no tab names says it is (#1973).</summary>
    public const string OneTabName = "Archetype details";

    /// <summary>What the study page says when its skill cursor is held again.</summary>
    public const string CursorHeldAgain = "Back to the study choice.";

    /// <summary>The pad mask the skills button defaults to, Y: the number <c>&lt;PAD_ICON 10&gt;</c> names. That the
    /// study page's skills action is the one of that default is <c>[NEEDS VERIFICATION]</c> by ear (#2012).</summary>
    public const int SkillsButtonDefault = 0x1000;

    private const int NameFlags = SkillFocus.NameFlags;
    private const int DescriptionFlags = SkillFocus.DescriptionFlags;

    private readonly MessageSerials serials;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Lock gate = new();
    private readonly List<int> tabNames = [];
    private readonly List<long> managers = [];
    private readonly Dictionary<long, FetchedRows> rows = [];
    private readonly Dictionary<int, int> descriptions = [];
    // Takes every fetch until a new tab's manager first shows, then becomes its rows.
    private FetchedRows spare = new(Screen.ScreenClass);
    private int? pendingDescription;
    private bool takingHeading;
    private int? member;
    private int? archetype;
    private int? viewMember;
    private long? lastManager;
    private string?[] toSay = [];
    private (int Archetype, string? Member)? opened;
    private int? lastIndex;
    private int? lastMode;
    // Whether the view opened with its cursor held, as only the study page does; the others hold it while their own
    // page over the skills shows, which changes nothing here.
    private bool openedHeld;

    public NewSkillFocus(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.serials = serials;
        this.announcer = announcer;
        this.cleaner = cleaner;
    }

    /// <summary>The protagonist's name as the player typed it, or null when it can't be read: said when the view fetched
    /// no member name.</summary>
    public Func<string?>? ProtagonistName { get; init; }

    /// <summary>What else is known of the archetype with this name serial, for the member with this name (null for the
    /// protagonist), or null for nothing: queued after a view's first line (#1973).</summary>
    public Func<int, string?, string?>? Facts { get; init; }

    /// <summary>The paragraph on how the archetype with this name serial plays (#2027), or null for none: the details key
    /// says it on every second press on a page, the first saying what it always did. Null leaves the key as it was.
    /// </summary>
    public Func<int, string?>? Profile { get; init; }

    // Whether the last details press on this page, at this row, said the row's own text.
    private bool detailsSaid;
    private int detailsIndex;

    /// <summary>The words for the button that frees the study page's skill cursor, or null when it can't be told (#2012):
    /// said after the skills' names, queued. Null leaves the hint out.</summary>
    public Func<string?>? SkillsButton { get; init; }

    /// <summary>Whether the view speaks now, read at each details press; on by default.</summary>
    public Func<bool> On { get; init; } = () => true;

    /// <summary>Takes the tab names, each skill name with the description fetched just before it, and the member and
    /// archetype fetched after the tab names.</summary>
    public void Observe(SerialResolved resolve)
    {
        var label = serials.FindBySerial(resolve.Serial)?.Label;
        lock (gate)
        {
            if (label == SkillGetScreens.OpenLabel)
            {
                // A view opening, not a tab switch: the switches fetch the tab names again, but not this.
                Forget();
                // A one-tab view fetches no tab names: none of the last view's are this one's, and its heading comes
                // without them.
                tabNames.Clear();
                takingHeading = true;
                member = null;
                archetype = null;
            }
            else if (label == SkillGetScreens.FirstTabLabel)
            {
                tabNames.Clear();
                tabNames.Add(resolve.Serial);
                takingHeading = true;
                member = null;
                archetype = null;
            }
            else if (label is "MainMenu_Skill_07" or "MainMenu_Skill_08" && tabNames.Count is > 0 and < 3)
            {
                tabNames.Add(resolve.Serial);
            }
            else if (resolve.Flags == DescriptionFlags && serials.InFile(resolve.Serial, MessageSerials.SkillDescriptions))
            {
                pendingDescription = resolve.Serial;
            }
            else if (resolve.Flags == NameFlags && serials.InFile(resolve.Serial, MessageSerials.SkillNames))
            {
                Named(resolve.Serial);
            }
            else if (takingHeading && resolve.Flags == NameFlags)
            {
                Heading(resolve.Serial);
            }
        }
    }

    /// <summary>Takes each cursor input, named or not, before the menu screens tell it: a manager first shown is a new
    /// tab, or a new view after a full set of tabs or for another member.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        lock (gate)
        {
            var ours = CursorScreens.IdOf(input.ScreenClass) == CursorScreenId.SkillGet;
            var other = input with { ScreenClass = null };
            foreach (var (manager, list) in rows)
            {
                list.Cursor(ours && manager == input.Manager ? input : other);
            }
            var shown = ours && !input.IsMove && !managers.Contains(input.Manager);
            if (!shown)
            {
                spare.Cursor(other);
            }
            if (!ours)
            {
                if (input.ScreenClass is not null)
                {
                    Forget();
                }
                return;
            }
            if (input.IsMove)
            {
                return;
            }
            takingHeading = false;
            if (shown)
            {
                Shown(input);
            }
            if (input.Manager != lastManager)
            {
                var tab = managers.IndexOf(input.Manager);
                var name = tab < tabNames.Count ? serials.TextOf(tabNames[tab], cleaner) : null;
                toSay = [.. toSay, name];
                lastManager = input.Manager;
            }
        }
    }

    /// <summary>Speaks the focus when the view is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change == ScreenChange.Left || change.Index < 0)
        {
            return;
        }
        string? said;
        (int Archetype, string? Member)? view;
        var studyPage = false;
        var heldAgain = false;
        lock (gate)
        {
            detailsSaid = false;
            var shows = change.Change == ScreenChange.Entered || toSay.Length > 0;
            var moved = change.Index != lastIndex;
            var switched = change.Mode != lastMode;
            var wasFree = lastMode == ScreenModes.CursorFree;
            lastIndex = change.Index;
            lastMode = change.Mode;
            var held = change.Mode == ScreenModes.CursorHeld;
            if (switched && !shows && !moved && (held || !openedHeld))
            {
                // Held where it was, as a page opened over the skills, or freed again in a view that isn't the study page.
                // The study page held again says so, queued: only a later cursor read shows it (#2012).
                heldAgain = held && openedHeld && wasFree;
                said = null;
                view = null;
            }
            else
            {
                var all = held && openedHeld && shows ? Skills(change) : [];
                said = all.Count > 0
                    ? string.Join(", ", toSay.OfType<string>().Concat(all.Select(skill => skill.Name)))
                    : change.Positioned([.. toSay, SkillAt(change.Index)]);
                studyPage = all.Count > 0;
                toSay = [];
                view = opened;
                opened = null;
            }
        }
        if (said is null)
        {
            if (heldAgain)
            {
                announcer.Announce(new Announcement(CursorHeldAgain, Interrupt: false));
            }
            return;
        }
        announcer.Announce(new Announcement(said, Interrupt: true));
        if (said.Length > 0 && studyPage && SkillsButton?.Invoke() is { Length: > 0 } button)
        {
            announcer.Announce(new Announcement($"{button} goes through the skills.", Interrupt: false));
        }
        if (view is { } shown && Facts?.Invoke(shown.Archetype, shown.Member) is { Length: > 0 } facts)
        {
            announcer.Announce(new Announcement(facts, Interrupt: false));
        }
    }

    /// <summary>The focused skill's description for the details key: the one fetched just before its name; every skill's,
    /// each after its name, while the study page's cursor is held (#1997). Null on another screen, for a skill with none, or while
    /// <see cref="On"/> is off.</summary>
    public string? Details(ScreenEvent focus)
    {
        ArgumentNullException.ThrowIfNull(focus);
        if (focus.Screen != Screen || !On())
        {
            return null;
        }
        int description;
        string? profile = null;
        lock (gate)
        {
            profile = archetype is { } kind ? Profile?.Invoke(kind) : null;
            if (detailsSaid && detailsIndex == focus.Index && profile is not null)
            {
                detailsSaid = false;
                return profile;
            }
            detailsSaid = false;
            if (openedHeld && focus.Mode == ScreenModes.CursorHeld && Skills(focus) is { Count: > 0 } all)
            {
                detailsSaid = true;
                detailsIndex = focus.Index;
                return string.Join(" ", all.Select(skill =>
                    skill.Description is { Length: > 0 } known ? $"{skill.Name}: {known}" : $"{skill.Name}."));
            }
            if (Row(focus.Index) is not { } name || !descriptions.TryGetValue(name, out description))
            {
                return profile;
            }
            detailsSaid = true;
            detailsIndex = focus.Index;
        }
        return serials.TextOf(description, cleaner);
    }

    private void Named(int name)
    {
        if (pendingDescription is { } description)
        {
            descriptions[name] = description;
            pendingDescription = null;
        }
        spare.Fetched(name);
        foreach (var list in rows.Values)
        {
            list.Fetched(name);
        }
    }

    private void Heading(int serial)
    {
        if (member is null && serials.InFile(serial, MessageSerials.CharacterNames))
        {
            member = serial;
        }
        else if (archetype is null && serials.InFile(serial, MessageSerials.ClassNames))
        {
            archetype = serial;
        }
    }

    // A manager first shown: a new view when the tabs are all seen or the member changed, then this tab's rows.
    private void Shown(CursorInput input)
    {
        if (managers.Count > 0
            && (managers.Count >= Math.Max(tabNames.Count, 1) || (member is { } now && now != viewMember)))
        {
            Forget();
        }
        if (managers.Count == 0)
        {
            viewMember = member;
            openedHeld = input.Mode == ScreenModes.CursorHeld;
            // The protagonist's view fetches no member name, as the Archetype Tree's pick doesn't for its row 0.
            var character = member is { } fetched ? Text(fetched) : archetype is null ? null : ProtagonistName?.Invoke();
            toSay = [tabNames.Count == 0 ? OneTabName : null, Text(archetype), character];
            opened = archetype is { } kind ? (kind, Text(member)) : null;
        }
        managers.Add(input.Manager);
        rows[input.Manager] = spare;
        spare.Cursor(input);
        spare = new FetchedRows(Screen.ScreenClass);
    }

    private void Forget()
    {
        managers.Clear();
        rows.Clear();
        lastManager = null;
        toSay = [];
        opened = null;
    }

    private int? Row(int index) => lastManager is { } manager && rows.TryGetValue(manager, out var list)
        ? list.SerialAt(index) : null;

    // Every skill of the shown tab whose name is known, in the list's order, with its description when it has one.
    private List<(string Name, string? Description)> Skills(ScreenEvent shown)
    {
        var skills = new List<(string Name, string? Description)>();
        for (var index = 0; index < (shown.Total ?? 0); index++)
        {
            if (Row(index) is { } serial && Text(serial) is { Length: > 0 } name)
            {
                skills.Add((name, descriptions.TryGetValue(serial, out var description) ? Text(description) : null));
            }
        }
        return skills;
    }

    private string? SkillAt(int index) => Row(index) is { } serial ? serials.TextOf(serial, cleaner) : null;

    private string? Text(int? serial) => serial is { } known ? serials.TextOf(known, cleaner) : null;
}
