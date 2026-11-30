using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Audio;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The mod's own spoken settings menu (#754, the maintainer's decisions of 2026-11-23): F2, or the chord, opens
/// it on any screen and says its name, the section and the focused row (ADR 0023); Up and Down move, interrupting;
/// Left and Right change the value by one rule for every kind (#959): left is off, the first choice or less, right is
/// on, the last choice or more, stopping at either end; a number moves by its step (Shift: 5 steps); Enter or A turns
/// a toggle over or steps a choice round; and each change is saved to the settings file at once and said, then "saved"; F or R3 says what the row
/// does; Page Down and Page Up, or RT and LT, jump a group (a long section's sub-group, a short section, #1098), and
/// with Shift, or RB and LB, a section; Escape, B or F2 again closes. While it is open the game
/// gets nothing (<see cref="IInputBlock"/>), and after it closes the keys or buttons that closed it stay kept until they
/// are let go, so the game never sees half a press. Opened while a dialogue line is up, its first line waits behind the
/// one being read instead of cutting it off. Safe to call from any of the game's threads.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.SettingsMenu)]
public sealed class SettingsMenu : IWindowInputControls, IInputBlock
{
    /// <summary>What the menu calls itself as it opens.</summary>
    public const string Name = "Mod settings";

    // Virtual-key codes (VK_* in WinUser.h, Windows SDK 10.0.26100.0). The game's keyboard read lists each when held:
    // it skips only codes in two bit tables, below 32 (0xF7E71000, which leaves Enter 0x0D and Escape 0x1B) and from
    // 0xA6, so the arrows, Page Up and Down and either Shift (0xA0, 0xA1) are listed
    // (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, build 548ddc95).
    private const int Enter = 0x0D;
    private const int Escape = 0x1B;
    private const int PageUp = 0x21;
    private const int PageDown = 0x22;
    private const int Left = 0x25;
    private const int Up = 0x26;
    private const int Right = 0x27;
    private const int Down = 0x28;
    private const int LeftShift = 0xA0;
    private const int RightShift = 0xA1;

    // The game's pad mask on build 548ddc95 (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
    private const int PadUp = 0x0010;
    private const int PadDown = 0x0040;
    private const int PadLeft = 0x0080;
    private const int PadRight = 0x0020;
    private const int PadA = 0x4000;
    private const int PadB = 0x2000;
    private const int PadLb = 0x0400;
    private const int PadRb = 0x0800;
    private const int PadLt = 0x0100;
    private const int PadRt = 0x0200;

    /// <summary>How many steps Shift moves a number by (#754).</summary>
    public const int ShiftSteps = 5;

    private readonly Lock gate = new();
    private readonly Func<IReadOnlyList<PlayerSetting>> rows;
    private readonly Func<ModSettings> settings;
    private readonly Func<IReadOnlyList<string>, string, bool> save;
    private readonly IAnnouncer speech;
    private readonly Func<SettingsMenuBindings> bindings;
    private readonly Func<MenuBindings> details;
    private readonly Func<bool> on;
    private readonly Func<bool, bool> positions;
    private readonly Dictionary<int, int> padsBefore = [];
    private readonly HashSet<int> keysBefore = [];
    private readonly HashSet<int> keysKept = [];
    private IReadOnlyList<PlayerSetting>? listed;
    private int padKept;
    private bool open;
    private int index;
    private long? window;

    /// <param name="rows">Every row, asked at the first opening, when every module has listed its keys.</param>
    /// <param name="settings">The settings in force, read for each row's value.</param>
    /// <param name="save">Sets a path in the settings file to JSON text and puts it in force; false when it couldn't
    /// (<see cref="SettingsEditor.Set"/>).</param>
    /// <param name="speech">Where the menu speaks: straight to speech, not the reader switch, behind its setting.
    /// </param>
    /// <param name="bindings">The open key and chord, read on each read.</param>
    /// <param name="details">The menus' details binding, which reads a row's description here too.</param>
    /// <param name="on">Whether the feature is on: off, it closes and hands every read on.</param>
    /// <param name="positions">Whether the "n of total" is said, asked with whether this is a first focus (<see cref="PositionSpeech.Say"/>, #1082).</param>
    public SettingsMenu(
        Func<IReadOnlyList<PlayerSetting>> rows, Func<ModSettings> settings, Func<IReadOnlyList<string>, string, bool> save,
        IAnnouncer speech, Func<SettingsMenuBindings> bindings, Func<MenuBindings> details, Func<bool> on,
        Func<bool, bool> positions)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(speech);
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(positions);
        this.rows = rows;
        this.settings = settings;
        this.save = save;
        this.speech = speech;
        this.bindings = bindings;
        this.details = details;
        this.on = on;
        this.positions = positions;
    }

    /// <summary>Whether the menu is open.</summary>
    public bool IsOpen
    {
        get
        {
            lock (gate)
            {
                return open;
            }
        }
    }

    public bool BlocksPad
    {
        get
        {
            lock (gate)
            {
                return on() && (open || padKept != 0);
            }
        }
    }

    public bool BlocksKeys
    {
        get
        {
            lock (gate)
            {
                return on() && (open || keysKept.Count > 0);
            }
        }
    }

    public void WindowRead(long? currentMessage)
    {
        lock (gate)
        {
            window = currentMessage;
        }
    }

    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        lock (gate)
        {
            var down = buttons & ~padsBefore.GetValueOrDefault(pad);
            padsBefore[pad] = buttons;
            padKept &= buttons;
            if (!open)
            {
                var now = bindings();
                if (now.ChordButtons != 0 && now.SettingsButton != 0 &&
                    (buttons & now.ChordButtons) == now.ChordButtons && (down & now.SettingsButton) != 0)
                {
                    Open();
                    return 0;
                }
                return buttons & ~padKept;
            }
            var said = details().DetailsButtons;
            if ((down & PadB) != 0)
            {
                Close();
                padKept = buttons;
            }
            else if ((down & PadUp) != 0)
            {
                Move(-1);
            }
            else if ((down & PadDown) != 0)
            {
                Move(1);
            }
            else if ((down & PadLeft) != 0)
            {
                Change(-1);
            }
            else if ((down & PadRight) != 0)
            {
                Change(1);
            }
            else if ((down & PadA) != 0)
            {
                Activate();
            }
            else if ((down & PadLb) != 0)
            {
                Section(-1);
            }
            else if ((down & PadRb) != 0)
            {
                Section(1);
            }
            else if ((down & PadLt) != 0)
            {
                Group(-1);
            }
            else if ((down & PadRt) != 0)
            {
                Group(1);
            }
            else if (said != 0 && (buttons & said) == said && (down & said) != 0)
            {
                ReadMore();
            }
            return 0;
        }
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        lock (gate)
        {
            var down = keys.Where(key => !keysBefore.Contains(key)).ToList();
            keysBefore.Clear();
            keysBefore.UnionWith(keys);
            keysKept.IntersectWith(keys);
            var openKey = bindings().SettingsKey;
            if (!open)
            {
                if (openKey != 0 && down.Contains(openKey))
                {
                    Open();
                    return [];
                }
                return keysKept.Count == 0 ? keys : [.. keys.Where(key => !keysKept.Contains(key))];
            }
            var shift = keys.Contains(LeftShift) || keys.Contains(RightShift);
            var steps = shift ? ShiftSteps : 1;
            var more = details().DetailsKey;
            foreach (var key in down)
            {
                if (key == Escape || (openKey != 0 && key == openKey))
                {
                    Close();
                    keysKept.UnionWith(keys);
                    break;
                }
                switch (key)
                {
                    case Up:
                        Move(-1);
                        break;
                    case Down:
                        Move(1);
                        break;
                    case Left:
                        Change(-steps);
                        break;
                    case Right:
                        Change(steps);
                        break;
                    case Enter:
                        Activate();
                        break;
                    // Page Up and Page Down step through the sub-groups (#1098); with Shift, the sections.
                    case PageUp when shift:
                        Section(-1);
                        break;
                    case PageDown when shift:
                        Section(1);
                        break;
                    case PageUp:
                        Group(-1);
                        break;
                    case PageDown:
                        Group(1);
                        break;
                    default:
                        if (more != 0 && key == more)
                        {
                            ReadMore();
                        }
                        break;
                }
            }
            return [];
        }
    }

    /// <summary>The key list's rows (#754): each listed key once, said with its bindings, read-only. A fixed key (the
    /// menu's own arrows) and a Debug-only one aren't settings, so aren't listed.</summary>
    public static IEnumerable<PlayerSetting> KeyRows(IEnumerable<KeyEntry> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return keys.Select(entry => entry.Key)
            .Where(key => key.Fixed is null && !key.Hidden)
            .DistinctBy(key => (key.Does, key.Key, key.Button, key.Hold))
            .Select(key => new KeySetting(PlayerSettings.Keys, key.Does, now => key.Keys(now) ?? "none"));
    }

    private IReadOnlyList<PlayerSetting> BaseRows => listed ??= rows();

    private IReadOnlyList<PlayerSetting> ActiveRows()
    {
        var extra = ExtraRows();
        return extra.Count == 0 ? BaseRows : [.. BaseRows, .. extra];
    }

    /// <summary>Extra rows appended while their own setting is on, such as <see cref="SoundLibrary"/> (#906).</summary>
    public Func<IReadOnlyList<PlayerSetting>> ExtraRows { get; init; } = () => [];

    /// <summary>Silences any preview sound started by an <see cref="IPreviewRow"/> when focus moves or the menu closes
    /// (#906).</summary>
    public Action QuietPreview { get; init; } = () => { };

    private void Open()
    {
        var active = ActiveRows();
        open = true;
        index = Math.Clamp(index, 0, Math.Max(0, active.Count - 1));
        Preview(active[index]);
        // A dialogue line being read is let finish: the menu's first line queues behind it.
        var reading = window is { } message && message != 0;
        var intro = SayIntro() ? $" {Intro(active)}" : "";
        Say($"{Name}.{intro} {Heading(null, active[index])}{Line(active, index, firstFocus: true)}", interrupt: !reading);
        // The first-time tip queues after the opening line (#1099).
        Opened();
        if (QuietGame())
        {
            Volume.Duck();
        }
    }

    /// <summary>Called after each opening's line is said; the first-time tip for the menu's group and section keys
    /// hangs on it (#1099), whose store says it once.</summary>
    public Action Opened { get; init; } = () => { };

    /// <summary>The first-time tip for the menu's keys (#1099): Page Up and Page Down, and LT and RT, step through
    /// sub-groups; with Shift, and LB and RB, through sections (#1098, #1123). The keys are fixed, as the layout line
    /// (<see cref="Intro"/>) names them.</summary>
    public const string TipText = "In settings, Page Down and Page Up, or RT and LT, move between groups, and Shift with " +
        "them, or RB and LB, move between sections.";

    /// <summary>The tip's id in the list of tips heard.</summary>
    public const string TipId = "settings-menu";

    /// <summary>Whether opening says the layout first (#927), read at each opening; off by default.</summary>
    public Func<bool> SayIntro { get; init; } = () => false;

    /// <summary>Whether opening lowers the game's volume (#927), read at each opening; off by default. Closing puts it
    /// back whatever this says now.</summary>
    public Func<bool> QuietGame { get; init; } = () => false;

    /// <summary>The game's volume, lowered while open (#927).</summary>
    public IVolumeDuck Volume { get; init; } = NoVolumeDuck.Instance;

    // "6 sections: General, Speech, ... Shift with Page Down and Page Up, or RB and LB, move between them. ..." (#927,
    // #1098).
    private static string Intro(IReadOnlyList<PlayerSetting> active)
    {
        var sections = active.Select(row => row.Section).Distinct().ToList();
        const string Keys = "Shift with Page Down and Page Up, or RB and LB, move between them. Long sections have " +
            "groups: Page Down and Page Up, or RT and LT, move between groups. Up and Down move, Left is off or less, " +
            "Right is on or more, Escape or B closes.";
        return string.Create(
            CultureInfo.InvariantCulture, $"{sections.Count} sections: {string.Join(", ", sections)}. {Keys}");
    }

    private void Close()
    {
        open = false;
        QuietPreview();
        Volume.Restore();
        Say("Settings closed.");
    }

    private void Move(int by)
    {
        var active = ActiveRows();
        var count = active.Count;
        index = Math.Clamp(index, 0, Math.Max(0, count - 1));
        var next = (((index + by) % count) + count) % count;
        var from = active[index];
        index = next;
        Preview(active[index]);
        Say(Heading(from, active[index]) + Line(active, index));
    }

    private void Section(int by)
    {
        var active = ActiveRows();
        index = Math.Clamp(index, 0, Math.Max(0, active.Count - 1));
        var sections = active.Select(row => row.Section).Distinct().ToList();
        var at = sections.IndexOf(active[index].Section);
        var next = sections[(((at + by) % sections.Count) + sections.Count) % sections.Count];
        index = active.ToList().FindIndex(row => row.Section == next);
        Preview(active[index]);
        Say(Heading(null, active[index]) + Line(active, index));
    }

    // To the first row of the next or previous group (#1098): a sub-group in a long section, a whole section in a
    // short one, round from the last to the first.
    private void Group(int by)
    {
        var active = ActiveRows();
        index = Math.Clamp(index, 0, Math.Max(0, active.Count - 1));
        var starts = Enumerable.Range(0, active.Count).Where(i => i == 0 || !SameGroup(active[i - 1], active[i]))
            .ToList();
        var at = starts.FindLastIndex(start => start <= index);
        var from = active[index];
        index = starts[(((at + by) % starts.Count) + starts.Count) % starts.Count];
        var to = active[index];
        Preview(to);
        // A jump always says where it landed, even back on its own group: the sub-group within the same section, else
        // the section (and sub-group).
        var heading = from.Section == to.Section && to.SubGroup is not null ? $"{to.SubGroup}. " : Heading(null, to);
        Say(heading + Line(active, index));
    }

    private static bool SameGroup(PlayerSetting first, PlayerSetting second) =>
        first.Section == second.Section && first.SubGroup == second.SubGroup;

    // What is said on reaching a row from another (null: from nowhere): "Speech, Battle. " entering a section,
    // "Battle. " entering another sub-group of the same section, nothing within one group.
    private static string Heading(PlayerSetting? from, PlayerSetting to) =>
        from is not null && from.Section == to.Section
            ? from.SubGroup == to.SubGroup || to.SubGroup is null ? "" : $"{to.SubGroup}. "
            : to.SubGroup is null ? $"{to.Section}. " : $"{to.Section}, {to.SubGroup}. ";

    private void Change(int steps) => Apply(row => row.Change(settings(), steps));

    private void Activate()
    {
        var active = ActiveRows();
        index = Math.Clamp(index, 0, Math.Max(0, active.Count - 1));
        if (active[index] is IActionRow action)
        {
            // Its action speaks after the menu has closed (#876).
            Close();
            action.Run();
            return;
        }
        Apply(row => row.Activate(settings()));
    }

    private void Apply(Func<PlayerSetting, SettingChange?> changeOf)
    {
        var active = ActiveRows();
        index = Math.Clamp(index, 0, Math.Max(0, active.Count - 1));
        var row = active[index];
        if (row is KeySetting)
        {
            Say("To change a key, edit settings.json.");
            return;
        }
        if (row is IPreviewRow)
        {
            Preview(row);
            Say($"{row.Spoken}, {row.Value(settings())}");
            return;
        }
        if (changeOf(row) is not { } change)
        {
            Say(row.Value(settings()));
            return;
        }
        Say(save(change.Path, change.Json) ? $"{row.Value(settings())}, saved." : "Not saved.");
    }

    private void ReadMore()
    {
        var active = ActiveRows();
        index = Math.Clamp(index, 0, Math.Max(0, active.Count - 1));
        var row = active[index];
        var text = row.Description.Replace("`", "", StringComparison.Ordinal);
        Say(row.Testing ? $"{text} Still being tested." : text);
    }

    private void Preview(PlayerSetting row)
    {
        QuietPreview();
        if (row is IPreviewRow preview)
        {
            preview.Preview();
        }
    }

    // "Positions, on, 1 of 42", the position within the row's sub-group, or its section when that is flat (#1098).
    private string Line(IReadOnlyList<PlayerSetting> active, int at, bool firstFocus = false)
    {
        var row = active[at];
        var section = active.Select((each, i) => (each, i)).Where(pair => SameGroup(pair.each, row)).ToList();
        var value = row.Testing ? $"testing, {row.Value(settings())}" : row.Value(settings());
        var line = $"{row.Spoken}, {value}";
        if (!positions(firstFocus))
        {
            return line;
        }
        var position = section.FindIndex(pair => pair.i == at) + 1;
        return string.Create(CultureInfo.InvariantCulture, $"{line}, {position} of {section.Count}");
    }

    private void Say(string text, bool interrupt = true) => speech.Announce(new Announcement(text, interrupt));
}
