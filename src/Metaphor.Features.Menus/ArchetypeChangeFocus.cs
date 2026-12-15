using System.Text.RegularExpressions;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the Akademeia's archetype change (#1973), which said only "1 of 2". When it asks, its question and
/// the focused choice, then each move's choice ("Yes, 1 of 2"). When it only tells that the equipment changed, as after
/// the story gives a character an archetype, that line with the archetype and the new equipment, and no position. Which
/// it is comes from the text the screen fetched as it opened; with none known, its name and the choice. Another text
/// fetched while it is open, as the notice after Yes, is said at once, since no cursor input need follow. Each line
/// cuts off the last. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the screen is <c>AcademiaClassChangeConfirm</c>. Its layout sets
/// <c>MainMenu_Equip_Archetype</c> or <c>MainMenu_Equip_24</c> when it asks and <c>MainMenu_Equip_15</c> when it tells,
/// and takes its choices from <c>System_Choice_YESNO</c> (docs/findings/archetype-details-one-tab-and-change-confirm.md).
/// Only the telling one has been seen in play: the asking one is <c>[NEEDS VERIFICATION]</c>.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.ArchetypeChange)]
public sealed partial class ArchetypeChangeFocus : IScreenObserver, ISerialResolveObserver, ICursorObserver
{
    /// <summary>The screen, by its owner's class on build 548ddc95. Named as one outside the menus so that opening it
    /// twice running is told twice: the tree between has no cursor, so nothing leaves it.</summary>
    public static Screen Screen { get; } = new("Archetype change", "AcademiaClassChangeConfirm@ope@ui@app",
        OutsideMenus: true);

    private const string ChangedLabel = "MainMenu_Equip_15";
    private const string ChoicesLabel = "System_Choice_YESNO";
    private const int ArchetypeFlags = 9;
    private const int EquipmentFlags = 8;

    private readonly MessageSerials serials;
    private readonly IMessageLookup messages;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Lock gate = new();

    // What was fetched since the last cursor input of any screen, and what the open screen shows.
    private Shown pending = Shown.None;
    private Shown current = Shown.None;
    private bool open;

    public ArchetypeChangeFocus(
        MessageSerials serials, IMessageLookup messages, IAnnouncer announcer, TextCleaner cleaner)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.serials = serials;
        this.messages = messages;
        this.announcer = announcer;
        this.cleaner = cleaner;
    }

    /// <summary>Takes the screen's text, and the archetype and equipment names fetched with it.</summary>
    public void Observe(SerialResolved resolve)
    {
        var equipment = resolve.Flags == EquipmentFlags && serials.InFile(resolve.Serial, MessageSerials.EquipmentNames);
        var archetype = resolve.Flags == ArchetypeFlags && serials.InFile(resolve.Serial, MessageSerials.ClassNames);
        var text = !equipment && !archetype && serials.FindBySerial(resolve.Serial)?.Label
            is ChangedLabel or "MainMenu_Equip_24" or "MainMenu_Equip_Archetype";
        if (!equipment && !archetype && !text)
        {
            // The tree focusing an archetype: the screen closed, and the tree has no cursor to tell it by.
            if (resolve.Flags == ArchetypeTreeFocus.NodeFlags
                && serials.InFile(resolve.Serial, MessageSerials.ClassNames))
            {
                lock (gate)
                {
                    open = false;
                }
            }
            return;
        }
        Shown? changed = null;
        lock (gate)
        {
            // An archetype's name starts the list of equipment, so what came before it is another's; a question may come
            // before it.
            pending = archetype ? pending with { Archetype = resolve.Serial, Equipment = [] }
                : text ? pending with { Text = resolve.Serial }
                : pending.Equipment.Contains(resolve.Serial) ? pending
                : pending with { Equipment = [.. pending.Equipment, resolve.Serial] };
            if (text && open && resolve.Serial != current.Text)
            {
                // The text comes last of a drawing, as logged.
                changed = current = pending with { Archetype = pending.Archetype ?? current.Archetype };
                pending = Shown.None;
            }
        }
        if (changed is { } shown && TextOf(shown) is { } said)
        {
            announcer.Announce(new Announcement(
                Tells(shown) ? ListFocus.Headed(said, string.Join(", ", Names(shown))) : said, Interrupt: true));
        }
    }

    /// <summary>Takes what was fetched as the screen's, before the menu screens tell its focus; another screen's input
    /// forgets it.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        lock (gate)
        {
            open = input.ScreenClass == Screen.ScreenClass;
            if (!open)
            {
                current = Shown.None;
            }
            else if (pending.Text is not null)
            {
                current = pending;
            }
            pending = Shown.None;
        }
    }

    /// <summary>Speaks the screen when it is entered, and each move of its focus.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change == ScreenChange.Left || change.Index < 0)
        {
            return;
        }
        Shown shown;
        lock (gate)
        {
            shown = current;
        }
        var text = TextOf(shown);
        string line;
        if (text is not null && Tells(shown))
        {
            // Nothing to choose: a move, if the game takes one, says its position as an unknown screen's does.
            line = change.Change == ScreenChange.Entered
                ? ListFocus.Headed(text, string.Join(", ", Names(shown)))
                : change.Position();
        }
        else
        {
            var choice = change.Positioned(MessageLines.Line(messages, cleaner, ChoicesLabel, change.Index));
            line = change.Change == ScreenChange.Entered ? ListFocus.Headed(text ?? Screen.Name, choice) : choice;
        }
        announcer.Announce(new Announcement(line, Interrupt: true));
    }

    private bool Tells(Shown shown) => shown.Text is { } serial && serials.FindBySerial(serial)?.Label == ChangedLabel;

    // The screen's text, with the fetched archetype in place of the tag that stands for it; null when not known.
    private string? TextOf(Shown shown)
    {
        if (shown.Text is not { } serial || serials.FindBySerial(serial) is not { } message)
        {
            return null;
        }
        var raw = ArchetypeOf(shown) is { } name ? ArchetypeTag().Replace(message.Text, _ => name) : message.Text;
        return cleaner.Clean(raw) is { Length: > 0 } text ? text : null;
    }

    private string? ArchetypeOf(Shown shown) =>
        shown.Archetype is { } serial ? ClassNames.Text(serials, serial, cleaner) : null;

    private IEnumerable<string> Names(Shown shown) =>
        new[] { ArchetypeOf(shown) }.Concat(shown.Equipment.Select(serial => serials.TextOf(serial, cleaner))).OfType<string>();

    // The tag for an archetype given at run time.
    [GeneratedRegex(@"<CLASS 65535 \d+>")]
    private static partial Regex ArchetypeTag();

    private sealed record Shown(int? Text, int? Archetype, IReadOnlyList<int> Equipment)
    {
        public static Shown None { get; } = new(null, null, []);
    }
}
