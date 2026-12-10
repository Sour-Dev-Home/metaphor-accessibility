using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The map cursor with bookmarks (#877, option 2 of its spike, the maintainer's decision of 2026-11-24). In free
/// roam, holding <see cref="CursorBindings.CursorKey"/> (V) puts a cursor on the player ("Map cursor"); each arrow key
/// moves it <see cref="MoveSteps"/> steps on the screen's frame (up is ahead, <see cref="CameraFrame"/>) and says
/// what's there: a bookmark, an icon point of the map, the nearest thing of the field, "open" or "wall" from the
/// walking map, and its distance and direction from the player ("Door, open, 5 steps ahead"). Letting go returns it to
/// the player. While it is held, <see cref="CursorBindings.BookmarkKey"/> (B) bookmarks its spot on this map, the list's
/// next and previous keys (K, J) jump it to this map's bookmarks, and the guide key (Y) starts the beacon toward it, or
/// toward the bookmark it is on. On the pad, the field's hold buttons (LB) with the right stick move it a step per push
/// (the game gets the right stick at rest, so the camera stays still and LB becomes a chord), and while it is out LB
/// with the bookmark button (R3), D-pad Down and Up and D-pad Right do the same; letting go of LB ends it. It only reads
/// the game: the player is never moved. The idea of a map cursor with bookmarks comes from Unseen Desire, a Persona 5
/// Royal accessibility mod (heavenay.com/unseenDesire, 0.1.7, GPL-3.0 per its docs), from its docs only; no code was
/// read (CREDITS.md). The <see cref="CursorOptions"/> (#1028), a north-up frame, hearing from the cursor, walls that
/// stop it and auto-walk to it, are ideas from its 0.1.8 release notes
/// (docs/raw-sources/unseen-desire-0.1.8-2026-11-25.md), likewise ideas only. Closed doors don't stop it: no door-state
/// read exists yet [NEEDS VERIFICATION].</summary>
[FeatureSetting<FieldFeature>(
    FieldFeature.MapCursor, FieldFeature.CursorNorthUp, FieldFeature.CursorListener, FieldFeature.CursorWalls,
    FieldFeature.CursorWalk)]
public sealed class MapCursor : IInputControls, IStickControls
{
    /// <summary>How far one move goes, in the nearby list's steps: the maintainer's 5.</summary>
    public const int MoveSteps = 5;

    /// <summary>How near the cursor a bookmark is said as there, in steps.</summary>
    public const double BookmarkSteps = 2.5;

    /// <summary>How near the cursor an icon point or a thing is said as there, in steps.</summary>
    public const double ThereSteps = 3;

    /// <summary>How far short of a wall a move stops (<see cref="CursorOptions.Walls"/>), in game units: half a step.
    /// </summary>
    public const double WallMargin = Nearby.UnitsPerStep / 2;

    private const int KeyLeft = 0x25;
    private const int KeyUp = 0x26;
    private const int KeyRight = 0x27;
    private const int KeyDown = 0x28;
    private const int KeyboardSource = -1;

    // The arrows' moves, left positive (VK_LEFT to VK_DOWN, WinUser.h, Windows SDK 10.0.26100.0).
    private static readonly (int Key, double Bearing)[] Arrows =
        [(KeyUp, 0), (KeyLeft, Math.PI / 2), (KeyRight, -Math.PI / 2), (KeyDown, Math.PI)];

    private readonly Lock gate = new();
    private readonly CursorActions actions;
    private readonly Func<bool> on;
    private readonly Func<CursorBindings> keys;
    private readonly Func<FieldBindings> fieldKeys;
    private readonly Func<CursorOptions> options;
    private readonly Func<WalkBindings>? walkKeys;
    private readonly Dictionary<int, int> swallowedButtons = [];
    private int swallowedKey;
    private readonly HashSet<int> keysDown = [];
    private readonly Dictionary<int, int> padDown = [];
    private readonly Dictionary<int, int?> stickSaid = [];

    /// <summary>A cursor over what <paramref name="field"/> reads, speaking through <paramref name="announcer"/> while
    /// <paramref name="on"/>, on <paramref name="keys"/> and the field's <paramref name="fieldKeys"/>, keeping
    /// <paramref name="bookmarks"/>. <paramref name="edges"/> gives a map's walking map once loaded (null before),
    /// <paramref name="marks"/> a map's icon points in world from a height, and <paramref name="guide"/> starts the beacon
    /// (false when guidance is off). <paramref name="options"/> are #1028's, all off when null, and
    /// <paramref name="walkKeys"/> auto-walk's keys, for <see cref="CursorOptions.Walk"/>, with <paramref name="walking"/>
    /// whether it walks already: then the beacon moving to the cursor turns that walk, and the key goes no further.
    /// </summary>
    public MapCursor(
        IFieldReads field, IAnnouncer announcer, Func<bool> on, Func<CursorBindings> keys, Func<FieldBindings> fieldKeys,
        MapBookmarks bookmarks, Func<int, NavEdges?> edges,
        Func<int?, float, IReadOnlyList<(float X, float Z, bool Objective)>> marks, Func<BeaconTarget, bool> guide,
        NamesTable? names = null, Func<CursorOptions>? options = null, Func<WalkBindings>? walkKeys = null,
        Func<bool>? walking = null)
    {
        this.options = options ?? (() => CursorOptions.Off);
        this.walkKeys = walkKeys;
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(fieldKeys);
        ArgumentNullException.ThrowIfNull(bookmarks);
        ArgumentNullException.ThrowIfNull(edges);
        ArgumentNullException.ThrowIfNull(marks);
        ArgumentNullException.ThrowIfNull(guide);
        this.on = on;
        this.keys = keys;
        this.fieldKeys = fieldKeys;
        var roam = new FreeRoamGate(field);
        actions = new CursorActions(
            new CursorWorld(field, bookmarks, edges, marks, names, this.options),
            text => announcer.Announce(new Announcement(text, Interrupt: true)), on, () => roam.Open(), guide,
            walking ?? (() => false));
    }

    /// <summary>Where the sounds are heard from (#1028): the player's pose moved to the cursor's spot while it is out and
    /// <see cref="CursorOptions.Listener"/> is on, keeping the player's facing and the camera; null otherwise, for the
    /// player's own.</summary>
    public FieldPose? Listener() => actions.Listener();

    /// <summary>Takes one read of the keys: with the cursor key held in free roam, acts on the arrows and the cursor's
    /// keys and hides them from the game; otherwise hands them on.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var handed = Handle(keys);
        var swallowed = Swallowed(keys);
        return swallowed == 0 ? handed : [.. handed.Where(key => key != swallowed)];
    }

    private IReadOnlyList<int> Handle(IReadOnlyList<int> keys)
    {
        var k = this.keys();
        var f = fieldKeys();
        var held = k.CursorKey != 0 && keys.Contains(k.CursorKey);
        var pressed = new List<int>();
        bool mine;
        bool starting;
        lock (gate)
        {
            pressed.AddRange(keys.Where(key => !keysDown.Contains(key)));
            keysDown.Clear();
            keysDown.UnionWith(keys);
            var active = actions.IsOutFrom(KeyboardSource);
            if (!held && active)
            {
                actions.Hide();
            }
            starting = held && !active && pressed.Contains(k.CursorKey);
            mine = held && (active || starting);
        }
        if (starting && !actions.Begin(KeyboardSource))
        {
            return keys;
        }
        if (!mine)
        {
            return keys;
        }
        foreach (var key in pressed)
        {
            if (Arrows.FirstOrDefault(arrow => arrow.Key == key) is { Key: not 0 } arrow)
            {
                actions.Move(arrow.Bearing);
            }
            else if (Of(key, k.BookmarkKey, f.NextKey, f.PreviousKey, f.GuideKey, WalkBinding(w => w.WalkKey)) is { } act &&
                !actions.Do(act) && act == CursorAct.Walk)
            {
                lock (gate)
                {
                    swallowedKey = key;
                }
            }
        }
        int[] hidden = [k.CursorKey, k.BookmarkKey, f.NextKey, f.PreviousKey, f.GuideKey, .. Arrows.Select(a => a.Key)];
        return [.. keys.Where(key => !hidden.Contains(key))];
    }

    // The walk key while it is kept from auto-walk until let go, or 0: so a walk to the cursor that started nothing, or
    // that only turned a walk already going toward it, never reaches auto-walk as a press that toggles it.
    private int Swallowed(IReadOnlyList<int> keys)
    {
        lock (gate)
        {
            if (swallowedKey != 0 && !keys.Contains(swallowedKey))
            {
                swallowedKey = 0;
            }
            return swallowedKey;
        }
    }

    /// <summary>Takes one read of the pad's buttons: while the pad's cursor is out, acts on the bookmark button and the
    /// next, previous and guide buttons and hides them; letting go of the hold buttons ends it.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        var handed = HandlePad(pad, buttons);
        lock (gate)
        {
            // As the walk key: a walk chord that went no further stays from auto-walk until let go.
            swallowedButtons.TryGetValue(pad, out var swallowed);
            swallowed &= buttons;
            swallowedButtons[pad] = swallowed;
            return handed & ~swallowed;
        }
    }

    private int HandlePad(int pad, int buttons)
    {
        var f = fieldKeys();
        var k = keys();
        int pressed;
        bool active;
        lock (gate)
        {
            padDown.TryGetValue(pad, out var before);
            padDown[pad] = buttons;
            pressed = buttons & ~before;
            active = actions.IsOutFrom(pad);
            if (active && (f.HoldButtons == 0 || (buttons & f.HoldButtons) != f.HoldButtons))
            {
                actions.Hide();
                stickSaid.Remove(pad);
                return buttons;
            }
        }
        if (!active)
        {
            return buttons;
        }
        (int Button, CursorAct Act)[] chords =
        [
            (k.BookmarkButton, CursorAct.Bookmark), (f.NextButton, CursorAct.Next),
            (f.PreviousButton, CursorAct.Previous), (f.GuideButton, CursorAct.Guide),
            (WalkBinding(w => w.WalkButton), CursorAct.Walk),
        ];
        var hidden = 0;
        foreach (var (button, act) in chords)
        {
            if (button == 0)
            {
                continue;
            }
            // The walk chord goes on to auto-walk, which then walks toward the beacon this starts.
            hidden |= act == CursorAct.Walk ? 0 : button;
            if ((pressed & button) == button && !actions.Do(act) && act == CursorAct.Walk)
            {
                lock (gate)
                {
                    swallowedButtons.TryGetValue(pad, out var swallowed);
                    swallowedButtons[pad] = swallowed | button;
                }
            }
        }
        return buttons & ~hidden;
    }

    /// <summary>Takes one read of the sticks: with the hold buttons held in free roam, each new push of the right stick
    /// past <see cref="StickScan.PushThreshold"/> moves the cursor a step that way, putting it out first; while it is
    /// out the game gets the right stick at rest.</summary>
    public PadSticks Sticks(int pad, int buttons, PadSticks sticks)
    {
        var hold = fieldKeys().HoldButtons;
        if (hold == 0 || (buttons & hold) != hold || !on())
        {
            lock (gate)
            {
                stickSaid.Remove(pad);
            }
            return sticks;
        }
        var (x, y) = sticks.Right;
        var length = Math.Sqrt((x * x) + (y * y));
        int? move = null;
        bool active;
        lock (gate)
        {
            active = actions.IsOutFrom(pad);
            stickSaid.TryGetValue(pad, out var before);
            if (length >= StickScan.PushThreshold)
            {
                // Up is ahead and right is right, as the scan's; four ways, a quarter each.
                var at = (int)Math.Round(CameraFrame.Normalised(Math.Atan2(-x, y)) / (Math.PI / 2));
                at = at == -2 ? 2 : at;
                if (at != before)
                {
                    move = at;
                    stickSaid[pad] = at;
                }
            }
            else if (length < StickScan.RestThreshold)
            {
                stickSaid.Remove(pad);
            }
        }
        if (move is { } way && (active || actions.Begin(pad)))
        {
            actions.Move(way * Math.PI / 2);
            active = true;
        }
        return active ? sticks.RightAtRest() : sticks;
    }

    private static CursorAct? Of(int key, int bookmark, int next, int previous, int guideKey, int walk) =>
        key == 0 ? null
        : key == bookmark ? CursorAct.Bookmark
        : key == next ? CursorAct.Next
        : key == previous ? CursorAct.Previous
        : key == guideKey ? CursorAct.Guide
        : key == walk ? CursorAct.Walk
        : null;

    // Auto-walk's key or button while CursorOptions.Walk is on, else 0 for none.
    private int WalkBinding(Func<WalkBindings, int> of) =>
        walkKeys is not null && options().Walk ? of(walkKeys()) : 0;
}
