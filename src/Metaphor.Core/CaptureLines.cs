using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Metaphor.Core.Settings;

namespace Metaphor.Core;

/// <summary>The capture probes' message-log lines: dev-mode-only probes that log what a by-ear session needs to pin a
/// blocked issue's read (#693, #949, #950, #702, #930, #809, #253, #199, #937, #935, #1092, #1091). Numbers and class names only, no game text.
/// Each line starts with its probe's name, which the session checklist names. Dev mode only: in a Release build only
/// the hook layer's capture probes call this type (<c>Rules.DebugOnlyTypes</c> in the architecture tests). Every offset
/// is a static lead on game build 548ddc95… (Steam build 18330018) and <c>[NEEDS VERIFICATION]</c> until a session
/// reads it; each one's source is cited where the hook layer reads it (<c>CaptureProbes</c>).</summary>
public static class CaptureLines
{
    /// <summary>Zone 1 of a field enemy's sight on its controller: origin, forward and axis vectors (16 bytes each),
    /// then radius and angle floats, <c>C+0x1c0</c> to <c>C+0x1f8</c> (docs/findings/field-enemy-sight-zones-static.md).
    /// </summary>
    public const int ZoneStart = FieldEnemyState.SightZoneOffset;

    /// <summary>How many bytes of the zone <see cref="Zone"/> reads.</summary>
    public const int ZoneLength = FieldEnemyState.SightZoneLength;

    /// <summary>The start of a chest's block the opened-state diff covers (docs/findings/field-units-names-exits-static.md,
    /// stop 3).</summary>
    public const int ChestBlockStart = 0x2880;

    /// <summary>How many bytes of the chest's block are diffed.</summary>
    public const int ChestBlockLength = 0x50;

    /// <summary>The follower rank array's size: 23 followers, an <c>int</c> each
    /// (docs/findings/money-follower-rank-and-shop-static.md).</summary>
    public const int FollowerRanksLength = 23 * 4;

    // The pad buttons a press line names: Start (#809), Back, the triggers (RT for #263), and the stick clicks (R3 for
    // Auto Battle #257, L3 for Retry #262). Bits from BindingNames.
    private static readonly string[] Watched = ["Start", "Back", "LT", "RT", "LS", "RS"];

    // The game's key list holds Windows virtual-key codes; Enter is VK_RETURN (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
    private const int EnterCode = 0x0D;

    // How many of a used archetype slot's first bytes Archetypes shows (#935).
    private const int SlotHead = 0x10;

    /// <summary>#693: zone 1 of the nearest enemy, its distance from the player and its AI state as
    /// <c>FieldEnemyState</c> describes it.</summary>
    public static string Zone(long enemy, double distance, string ai, ReadOnlySpan<byte> zone)
    {
        if (zone.Length < ZoneLength)
        {
            return Text($"zone enemy=0x{enemy:x} dist={distance:F2} zone=? {ai}");
        }
        var (origin, forward, axis) = (Vector(zone, 0x00), Vector(zone, 0x10), Vector(zone, 0x20));
        var (radius, angle) = (Float(zone, 0x30), Float(zone, 0x34));
        return Text(
            $"zone enemy=0x{enemy:x} dist={distance:F2} origin={origin} forward={forward} axis={axis} radius={radius:F2} angle={angle:F4} {ai}");
    }

    /// <summary>#949, #950: one pickup (<c>fldGmcGather</c>), its database row, its link and its taken bit.</summary>
    public static string Pickup(long unit, float x, float z, int? row, int? link, int? bit, bool? taken) =>
        Text($"pickup unit=0x{unit:x} at={x:F0},{z:F0} row={Number(row)} link={Number(link)} bit={Number(bit)} taken={Flag(taken)}");

    private static string Flag(bool? value) => value is { } set ? set ? "1" : "0" : "?";

    /// <summary>Bit <paramref name="bit"/> mod 8 of a flag bank byte, as the game's bank set and test (<c>0x70cf20</c>,
    /// <c>0x70d3f0</c>) address it: byte <c>n &gt;&gt; 3</c>, bit <c>n &amp; 7</c>.</summary>
    public static bool BitSet(byte value, int bit) => GatherPoint.BitSet(value, bit);

    /// <summary>#950: the nearest chest's block, whole the first time (<paramref name="before"/> empty), then only the
    /// bytes that changed, as <c>+offset:old&gt;new</c>.</summary>
    public static string Chest(long unit, int? layout, ReadOnlySpan<byte> before, ReadOnlySpan<byte> after)
    {
        var head = Text($"chest unit=0x{unit:x} layout={Number(layout)}");
        if (before.Length != after.Length)
        {
            return head + " block=" + Convert.ToHexString(after).ToLowerInvariant();
        }
        var changed = new StringBuilder();
        for (var i = 0; i < after.Length; i++)
        {
            if (before[i] != after[i])
            {
                changed.Append(changed.Length == 0 ? "" : ",").Append(
                    Text($"+0x{ChestBlockStart + i:x}:{before[i]:x2}>{after[i]:x2}"));
            }
        }
        return head + " changed=" + (changed.Length == 0 ? "-" : changed.ToString());
    }

    /// <summary>#702: the player's lock words as <c>IFieldReads.PlayerLocks</c> words them, free roam and the map.</summary>
    public static string Locks(string? locks, bool freeRoam, int? map) =>
        Text($"locks {locks ?? "lock34CC=?"} freeRoam={(freeRoam ? 1 : 0)} map={Number(map)}");

    /// <summary>#809, #263, #257, #262: the watched pad buttons that went down between two reads, or null for none.</summary>
    public static string? Presses(int pad, int before, int after)
    {
        var pressed = Watched.Where(name => BindingNames.Buttons(name) is { } bit && (after & bit) != 0 && (before & bit) == 0)
            .ToList();
        return pressed.Count == 0 ? null : Text($"press pad{pad} {string.Join(',', pressed)}");
    }

    /// <summary>#1737: a pad's whole mask when it changed between two reads, the bits newly down and up, and those held
    /// through, each named from <see cref="BindingNames"/>, the table the bindings use; null when it didn't change.
    /// </summary>
    public static string? PadBits(int pad, int before, int after)
    {
        if (before == after)
        {
            return null;
        }
        return Text($"pad-bits pad{pad} mask=0x{after:x4} down={Named(after & ~before)} up={Named(before & ~after)} held={Named(before & after)}");
    }

    private static string Named(int bits) => Text($"0x{bits:x4}({BindingNames.ButtonsName(bits)})");

    /// <summary>#930: the name entry keyboard object's event bits (<c>+0xa0</c>, read by <c>vf20</c>;
    /// docs/findings/name-entry-static.md).</summary>
    public static string NameEntryEvents(long keyboard, int? bits) =>
        Text($"name-entry-events keyboard=0x{keyboard:x} bits={(bits is { } value ? Text($"0x{value:x8}") : "?")}");

    /// <summary>#1106 and #930: a key or character message at the game window while name entry is up, which the game's
    /// text input handler (<c>0x7e1f90</c>) takes (docs/findings/name-entry-enter-is-a-window-character.md). Only Enter,
    /// Backspace, Tab and Esc are named, since any other code may spell the name (#585); null for those and for every
    /// other message. An IME composition is named without its text.</summary>
    public static string? NameEntryWindowKey(uint message, long wParam)
    {
        var kind = message switch
        {
            0x100 => "keydown",
            0x102 => "char",
            0x10F => "ime-composition",
            _ => null,
        };
        if (kind is null)
        {
            return null;
        }
        if (message == 0x10F)
        {
            return Text($"name-entry-wm msg={kind}");
        }
        return wParam is 0x08 or 0x09 or 0x0D or 0x1B ? Text($"name-entry-wm msg={kind} code={wParam:x2}") : null;
    }

    /// <summary>#1106 and #930: the name entry screen's state at <c>+0x18</c> after its typing update: 2 while typing,
    /// 3 once typing ended, 6 on to the confirm question (docs/findings/name-entry-enter-is-a-window-character.md).</summary>
    public static string NameEntryState(int? state) =>
        Text($"name-entry-state state={(state is { } value ? Text($"{value}") : "?")}");

    /// <summary>#930: whether Enter is in the key list, said without the other keys, which may spell the name (#585).</summary>
    public static string Enter(IReadOnlyList<int> keys) => keys.Contains(EnterCode) ? "enter=held" : "enter=-";

    /// <summary>#253: a text pane's element and its class, once per element.</summary>
    public static string PaneOwner(long element, string? className) =>
        Text($"pane-owner elem=0x{element:x} class={className ?? "?"}");

    /// <summary>#199: each follower's rank, in the array's order.</summary>
    public static string Ranks(ReadOnlySpan<byte> ranks)
    {
        var values = new List<string>();
        for (var at = 0; at + 4 <= ranks.Length; at += 4)
        {
            values.Add(BinaryPrimitives.ReadInt32LittleEndian(ranks[at..]).ToString(CultureInfo.InvariantCulture));
        }
        return "follower-ranks " + string.Join(',', values);
    }

    /// <summary>#1092: the purse, the game data block's money (<c>+0x22c58</c>) and MAG (<c>+0x233fc</c>)
    /// (docs/findings/battle-results-rewards-static.md), so a session times when a battle's money lands against
    /// "Victory".</summary>
    public static string Purse(int? money, int? mag) => Text($"purse money={Number(money)} mag={Number(mag)}");

    /// <summary>How many bytes of the lip-sync controller <see cref="Voice"/> reads, from its <c>+0x50</c>.</summary>
    public const int VoiceControllerLength = 8;

    /// <summary>#1091, #57: whether a line's voice clip is playing, so a session times its end against the speech. The
    /// lip-sync controller's playing byte (<c>+0x50</c>), its <c>+0x51</c> and the <c>u32</c> at <c>+0x54</c> (a length
    /// or a time), from <paramref name="controller"/> (<see cref="VoiceControllerLength"/> bytes, empty when unread),
    /// and the last line's voice-table value (-1 with no voice), as docs/findings/message-voice-play-path-static.md
    /// reads them.</summary>
    public static string Voice(ReadOnlySpan<byte> controller, int? table)
    {
        var read = controller.Length >= VoiceControllerLength;
        var playing = read ? controller[0].ToString(CultureInfo.InvariantCulture) : "?";
        var flag = read ? controller[1].ToString(CultureInfo.InvariantCulture) : "?";
        var value = read ? BinaryPrimitives.ReadUInt32LittleEndian(controller[4..]).ToString(CultureInfo.InvariantCulture)
            : "?";
        return Text($"voice playing={playing} flag51={flag} value54={value} table={Number(table)}");
    }

    /// <summary>#564: Key Configuration's rebind state while nothing moves its cursor: the choice's mode
    /// (<see cref="Menus.SettingsPages.KeyConfigModeOffset"/>, 2 while waiting for a key), the prompt's serial, the cell
    /// being rebound, the device tab and sub-tab, and the staged binding's bytes
    /// (<see cref="Menus.KeyConfigTable"/>, docs/findings/key-config-bindings-and-capture-static.md).</summary>
    public static string KeyConfigWait(
        long choice, int? mode, int? prompt, int? cell, int? device, int? subTab, ReadOnlySpan<byte> staged) =>
        Text($"keyconfig choice=0x{choice:x} mode={Number(mode)} prompt={Hex(prompt)} cell={Number(cell)} ") +
        Text($"device={Number(device)} subtab={Number(subTab)} staged={(staged.IsEmpty ? "?" : Convert.ToHexStringLower(staged))}");

    private static string Hex(int? value) => value is { } read ? Text($"0x{read:x}") : "?";

    /// <summary>#937: the battle item list's rows, a <c>fw::StaticArray&lt;datItemContents_tag,511&gt;</c> at
    /// <c>BTL_ItemSelect</c> <c>+0x23e8</c>: its vtable here, its <c>uint</c> count at <c>+0x23f0</c> and its rows inline
    /// from <c>+0x23f8</c>, 8 bytes each, the first <c>int</c> the item ID and the second the quantity candidate
    /// (docs/findings/battle-item-list-rows-hold-item-ids-static.md). The 2026-11-29 capture's
    /// <c>end=0x430220110000000b</c> was this count (11) and 4 unused bytes, not a pointer.</summary>
    public const int BattleItemArrayOffset = 0x23e8;

    /// <summary>The array's row count, a <c>uint</c>.</summary>
    public const int BattleItemCountOffset = 0x23f0;

    /// <summary>The first row, inline: the array's data slot returns <c>this + 0x10</c>.</summary>
    public const int BattleItemRowsOffset = 0x23f8;

    /// <summary>One row's bytes: two <c>int</c>s.</summary>
    public const int BattleItemRowSize = 8;

    /// <summary>The array's capacity (its slot 3 returns <c>0x1ff</c>), so a count above it is a bad read.</summary>
    public const int BattleItemCapacity = 511;

    /// <summary>Whether <paramref name="count"/> fits the array, so its rows are worth reading.</summary>
    public static bool BattleItemCountFits(uint count) => count <= BattleItemCapacity;

    /// <summary>#937: each row's two <c>int</c>s as <c>id:quantity candidate</c>, and the focused row's, so a session
    /// matches the second to the count on screen beside the item the mod says. Empty <paramref name="rows"/> when
    /// unread.</summary>
    public static string BattleItems(long choice, int focus, long array, uint count, ReadOnlySpan<byte> rows)
    {
        var head = Text($"battle-items choice=0x{choice:x} focus={focus} array=0x{array:x} count={count}");
        if (count == 0)
        {
            return head + " rows=- focused=?";
        }
        if (rows.Length == 0)
        {
            return head + " rows=? focused=?";
        }
        var each = new List<string>();
        for (var at = 0; at + BattleItemRowSize <= rows.Length; at += BattleItemRowSize)
        {
            each.Add(Row(rows, at));
        }
        var focused = focus >= 0 && focus < each.Count ? each[focus] : "?";
        return head + " rows=" + string.Join(',', each) + " focused=" + focused;
    }

    private static string Row(ReadOnlySpan<byte> rows, int at) =>
        Text($"0x{BinaryPrimitives.ReadInt32LittleEndian(rows[at..]):x}:{BinaryPrimitives.ReadInt32LittleEndian(rows[(at + 4)..])}");

    /// <summary>#935: what <see cref="ArchetypeRank.Of"/> reads when R3 asks for a member's rank: the current slot,
    /// the rank it finds, and each used slot (flag bit 0 set) as <c>index:class:rank:first bytes</c>, so a session
    /// checks the rank byte against the screen.</summary>
    public static string Archetypes(int unit, ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < ArchetypeRank.Length)
        {
            return Text($"archetype-rank unit={unit} bytes=?");
        }
        var slots = bytes[(LearnClassCall.SlotsOffset - ArchetypeRank.Offset)..];
        var used = new List<string>();
        for (var i = 0; i < LearnClassCall.SlotCount; i++)
        {
            var slot = slots.Slice(i * LearnClassCall.SlotSize, LearnClassCall.SlotSize);
            if ((slot[0] & 1) != 0)
            {
                used.Add(Text(
                    $"{i}:{BinaryPrimitives.ReadInt32LittleEndian(slot[LearnClassCall.SlotClassOffset..])}:{slot[ArchetypeRank.RankOffset]}:") +
                    Convert.ToHexString(slot[..SlotHead]).ToLowerInvariant());
            }
        }
        return Text($"archetype-rank unit={unit} current={BinaryPrimitives.ReadUInt16LittleEndian(bytes)} ") +
            Text($"rank={Number(ArchetypeRank.Of(bytes))} used=") + (used.Count == 0 ? "-" : string.Join(',', used));
    }

    private static string Vector(ReadOnlySpan<byte> bytes, int at) =>
        Text($"{Float(bytes, at):F2},{Float(bytes, at + 4):F2},{Float(bytes, at + 8):F2}");

    private static float Float(ReadOnlySpan<byte> bytes, int at) => BinaryPrimitives.ReadSingleLittleEndian(bytes[at..]);

    private static string Number(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "?";

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
