using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the camp Party, Status and Tactics screens' focus (#218), each cutting off the last. Party: "Party" on
/// entry, then each member's name and position ("n of total", or "n" when the game's count can't be read), row 0 the
/// protagonist by his typed name (<see cref="ProtagonistName"/>), another row named from the members the list fetched
/// (<see cref="MemberRun"/>). Status: "Status" and the character's name on entry, the Party row's when the page fetched
/// none; then on each move the member it fetched, as switching character. Tactics: "Tactics" on entry, then each
/// option's position of <see cref="TacticsOptions"/> when the game's count can't be read. A name that isn't known is left
/// out, never another row's. Values (HP, conditions, Front/Back, "party is full") are #156. Safe to call from several
/// threads.</summary>
/// <remarks>Classes on build 548ddc95 (Steam 18330018), each reached through <c>ChoiceGetCursor</c> in vtable slot 11
/// (docs/findings/camp-skill-party-status-tactics-screens-static.md; logged in
/// docs/raw-sources/screen-class-session-2026-11-17.md and paired with Status in
/// docs/raw-sources/screen-class-link-2026-11-17.md). Tactics' six options are its six <c>ListInfoItem</c> entries
/// and layout parts (same finding). <c>[NEEDS VERIFICATION]</c> by ear (session #497, stop 1): that the Party list
/// fetches its members as the Item target list does and row 0 is the protagonist, that switching character on Status
/// moves its cursor and fetches the member's name, and the Tactics options' labels, which aren't spoken.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.PartyMenu)]
public sealed class PartyFocus : IScreenObserver, ISerialResolveObserver, ICursorObserver
{
    /// <summary>The Tactics list's options (docs/findings/camp-skill-party-status-tactics-screens-static.md).</summary>
    public const int TacticsOptions = 6;

    /// <summary>Party's member list, by its owner's class on build 548ddc95.</summary>
    public static Screen Party { get; } = new("Party", "StatusCharaSelChoice@ope@ui@app");

    /// <summary>A member's Status page (Y on Party).</summary>
    public static Screen Status { get; } = new("Status", "StatusMenuChoice@ope@ui@app");

    /// <summary>The Tactics list (X on Party).</summary>
    public static Screen Tactics { get; } = new("Tactics", "TacticalChangeChoice@ope@ui@app");

    /// <summary>All three screens.</summary>
    public static IReadOnlyList<Screen> Screens { get; } = [Party, Status, Tactics];

    private readonly IAnnouncer announcer;
    private readonly MessageSerials serials;
    private readonly TextCleaner cleaner;
    private readonly MemberRun members = new();
    private readonly Lock gate = new();

    // The member fetched since the last cursor input, the one the input before this screen event took, and the name the
    // Party row last focused said, for the Status page it opens.
    private int? pending;
    private int? taken;
    private string? partyName;
    private bool onStatus;

    public PartyFocus(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.serials = serials;
        this.announcer = announcer;
        this.cleaner = cleaner;
    }

    /// <summary>The protagonist's name as the player typed it, or null when it can't be read.</summary>
    public Func<string?>? ProtagonistName { get; init; }

    /// <summary>Speaks the focus when one of the three screens is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen is null || !Screens.Contains(change.Screen) || change.Change == ScreenChange.Left
            || change.Index < 0)
        {
            return;
        }
        var entered = change.Change == ScreenChange.Entered;
        var heading = entered ? change.Screen.Name : null;
        string line;
        if (change.Screen == Party)
        {
            var name = MemberName(change.Index);
            lock (gate)
            {
                partyName = name;
            }
            line = change.Positioned(heading, name);
        }
        else if (change.Screen == Status)
        {
            string? name;
            lock (gate)
            {
                name = Text(taken) ?? (entered ? partyName : null);
            }
            line = entered ? string.Join(", ", new[] { heading, name }.OfType<string>()) : change.Positioned(name);
        }
        else
        {
            line = (change.Count is null ? change with { Count = TacticsOptions } : change).Positioned(heading);
        }
        announcer.Announce(new Announcement(line, Interrupt: true));
    }

    /// <summary>Takes each member name the game fetches.</summary>
    public void Observe(SerialResolved resolve)
    {
        lock (gate)
        {
            // On the Status page a member's name is the page's character, not a Party row, so it leaves the run alone.
            var member = onStatus ? MemberRun.IsMember(serials, resolve) : members.Fetched(serials, resolve);
            if (member)
            {
                pending = resolve.Serial;
            }
        }
    }

    /// <summary>Takes the member fetched since the last input for the Status event this input brings; on any other
    /// screen, drops it.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.IsMove)
        {
            return;
        }
        lock (gate)
        {
            onStatus = string.Equals(input.ScreenClass, Status.ScreenClass, StringComparison.Ordinal);
            taken = onStatus ? pending : null;
            pending = null;
        }
    }

    private string? MemberName(int row) =>
        row == 0 ? ProtagonistName?.Invoke() : Text(members.At(row));

    private string? Text(int? serial) => serial is { } known ? serials.TextOf(known, cleaner) : null;
}
