using System.Text.Json;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>F2's key rows (#1166, the maintainer's decisions of 2026-11-30): a row for each keyboard key and each single
/// pad button (<see cref="ModKey.ButtonRebindable"/>) a mod key reads, said with where it works, then a row of the
/// player's own pad chords for each action (<see cref="PadChordRow"/>, #1188), then "Reset all keys".
/// Pad chords, Ctrl keys, fixed keys and the keys in <c>fixedKeys</c> (the open-settings key) have none. A new binding
/// that clashes with an active key in the same place (<see cref="KeyClashes.Overlap"/>) asks to swap; the same key in
/// another place is fine.</summary>
public sealed class KeyRebinding
{
    private readonly IReadOnlyList<KeyEntry> entries;
    private readonly List<KeyBindingRow> keyRows = [];
    private readonly BoundKeys? game;
    private readonly PadChordRules chords;

    // The keys that share a tap-only game key by hold or tap (ModKey.HoldOrTap, #1739).
    private readonly HashSet<string> sharedPaths;

    /// <param name="entries">Every listed key, as registered.</param>
    /// <param name="fixedKeys">Keys F2 never changes, though they claim their key in a clash.</param>
    /// <param name="keyName">A key's name on the player's keyboard (Windows' name, #589), or null for none.</param>
    /// <param name="game">The game's own bindings now: a new key that one of its actions holds where the mod key works
    /// asks to keep it (#1207). Null checks nothing.</param>
    public KeyRebinding(
        IEnumerable<KeyEntry> entries, IEnumerable<BoundKey> fixedKeys, Func<int, string?> keyName,
        BoundKeys? game = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(fixedKeys);
        ArgumentNullException.ThrowIfNull(keyName);
        this.game = game;
        this.entries = [.. entries];
        sharedPaths = this.entries.Where(entry => entry.Key.HoldOrTap && entry.Key.Key is not null)
            .Select(entry => Path(entry.Key.Key!)).ToHashSet(StringComparer.Ordinal);
        var fixedPaths = fixedKeys.Select(Path).ToHashSet(StringComparer.Ordinal);
        List<(BoundKey Binding, string Does, KeyPlaces Places)> found = [];
        foreach (var entry in this.entries.Where(entry => entry.Key.Fixed is null && !entry.Key.Hidden))
        {
            var key = entry.Key;
            if (key.Key is { } bound && !key.WithCtrl && !fixedPaths.Contains(Path(bound)))
            {
                Add(found, bound, key.Does, entry.Places);
            }
            if (key.Button is { } button && key.Hold is null && key.ButtonRebindable && !fixedPaths.Contains(Path(button)))
            {
                Add(found, button, key.Does, entry.Places);
            }
        }
        // A binding another entry reads too works in that entry's places as well, such as R3, which also says what a
        // setting does in F2.
        foreach (var entry in this.entries.Where(entry => entry.Key.Fixed is null && !entry.Key.Hidden))
        {
            var key = entry.Key;
            foreach (var bound in new[] { key.WithCtrl ? null : key.Key, key.Hold is null ? key.Button : null })
            {
                var at = bound is null ? -1 : found.FindIndex(row => Path(row.Binding) == Path(bound));
                if (at >= 0)
                {
                    found[at] = found[at] with { Places = found[at].Places | entry.Places };
                }
            }
        }
        keyRows.AddRange(found.Select(row => new KeyBindingRow(this, row.Binding, row.Does, row.Places, keyName)));
        // Each action's own pad chords (#1188), after the key rows.
        chords = new PadChordRules(this.entries, game);
        PadChordRow[] chordRows = [.. chords.Actions.Select(action => new PadChordRow(this, action))];
        Rows =
        [
            .. keyRows, .. chordRows,
            new ResetAllKeysRow(keyRows, after => KeyClashes.Find(after, this.entries)) { Cleared = chords.ClearAll },
        ];
    }

    /// <summary>What adding <paramref name="chord"/> to <paramref name="row"/>'s action does (#1188).</summary>
    internal (SettingChange? Change, string? Refusal) BindChord(PadChordRow row, ModSettings now, int chord) =>
        chords.Bind(row, now, chord);

    /// <summary>What clearing <paramref name="row"/>'s chords does (#1188).</summary>
    internal static (SettingChange? Change, string? Refusal) ClearChords(PadChordRow row, ModSettings now) =>
        PadChordRules.Clear(row, now);

    /// <summary>Told the binding and code of a clash with the game that its question named, once kept (#2530).</summary>
    public Action<BoundKey, int> ClashTold { get; init; } = (_, _) => { };

    /// <summary>The key rows in registration order, then "Reset all keys".</summary>
    public IReadOnlyList<PlayerSetting> Rows { get; }

    /// <summary>What binding <paramref name="row"/> to <paramref name="code"/> does: a change to save, one that asks to
    /// swap first, or a refusal when the code is a key F2 can't move. <paramref name="reset"/> words it as a reset.
    /// </summary>
    internal (SettingChange? Change, string? Refusal) Bind(KeyBindingRow row, ModSettings now, int code, bool reset)
    {
        var name = row.Name(code);
        if (TakesAMenuKey(row, code))
        {
            return (null, $"{name} is one of the settings menu's own keys. Nothing changed.");
        }
        // A button inside one of the player's own chords (#1188) would take the chord, or be taken by it.
        if (row.Binding.Buttons && chords.ChordsHolding(code, row.Places, now, row.Binding) is [_, ..] inChords)
        {
            return (null, $"{name} is {string.Join(" and ", inChords)}. Nothing changed.");
        }
        var clashes = Clashes(row.Binding, row.Places, now, code, Path(row.Binding));
        var gameUses = reset || game is null || row.Binding.Buttons
            ? []
            : GameKeyUses.Clashing(code, row.Places, game);
        // #1739: a key the game holds or repeats there is never shared.
        if (NeverShared(row, code, reset) is [_, ..] held)
        {
            return (null, $"{name} is {GameKeyUses.Said(held)}, which the game holds or repeats, so it can't be " +
                "shared. Nothing changed.");
        }
        // A key that shares by hold or tap asks nothing: a tap stays the game's.
        var shares = sharedPaths.Contains(Path(row.Binding)) && gameUses.Count > 0;
        var sharedNote = shares ? $" Hold it; a tap is {GameKeyUses.Said(gameUses)}." : "";
        if (shares)
        {
            gameUses = [];
        }
        if (clashes.Count == 0)
        {
            return (Write(row, code) with
            {
                Saved = Told(row, code, gameUses),
                Said = (reset ? $"{row.Does}, back to {name}." : $"{row.Does}, {name}, saved.") + sharedNote,
                Ask = gameUses.Count == 0 ? null : $"{name} is also {GameKeyUses.Said(gameUses)}. Keep it? Yes or no.",
            }, null);
        }
        if (clashes.Count > 1)
        {
            return (null, $"{name} is {string.Join(" and ", clashes.Select(clash => clash.Does))}. Nothing changed.");
        }
        var clash = clashes[0];
        if (keyRows.FirstOrDefault(other => Path(other.Binding) == Path(clash.Binding)) is not { } other)
        {
            return (null, $"{name} is {clash.Does}, which can't be changed here. Nothing changed.");
        }
        // The other key takes this row's old one, which mustn't clash where the other works either.
        var old = row.Binding.From(now);
        var oldName = other.Name(old);
        if (TakesAMenuKey(other, old))
        {
            return (null, $"{name} is {clash.Does}, which can't take {oldName}, one of the settings menu's own keys. " +
                "Nothing changed.");
        }
        if (Clashes(other.Binding, other.Places, now, old, Path(other.Binding), Path(row.Binding)) is [var third, ..])
        {
            return (null,
                $"{name} is {clash.Does}, and {oldName} is {third.Does}, so they can't swap. Nothing changed.");
        }
        return (Write(row, code) with
        {
            Also = [Write(other, old)],
            Saved = Told(row, code, gameUses),
            Ask = gameUses.Count == 0
                ? $"{name} is {clash.Does}. Swap them? Yes or no."
                : $"{name} is {clash.Does}, and also {GameKeyUses.Said(gameUses)}. Swap them anyway? Yes or no.",
            Said = $"{row.Does}, {name}, and {clash.Does}, {oldName}, saved." + sharedNote,
        }, null);
    }

    // A question that names the game's use tells the clash, so the field's notice doesn't say it again (#2530).
    private Action? Told(KeyBindingRow row, int code, IReadOnlyList<GameKeyUse> gameUses) =>
        gameUses.Count == 0 ? null : () => ClashTold(row.Binding, code);

    // The game's uses of code where row works that it holds or repeats (#1739); none on a reset or with no game
    // bindings. A pad chord with a held-back button (ShoulderTaps.Holdable) keeps its other button from the game, so
    // only a binding without one is checked.
    private IReadOnlyList<GameKeyUse> NeverShared(KeyBindingRow row, int code, bool reset)
    {
        if (reset || game is null || code == 0)
        {
            return [];
        }
        if (row.Binding.Buttons)
        {
            return (code & ShoulderTaps.Holdable) != 0
                ? []
                : [.. GameKeyUses.ClashingPad(code, row.Places, game).Where(use => use.Held)];
        }
        return [.. GameKeyUses.Clashing(code, row.Places, game).Where(use => use.Held)];
    }

    /// <summary>The change setting <paramref name="row"/>'s binding to <paramref name="code"/>.</summary>
    internal static SettingChange Write(KeyBindingRow row, int code) =>
        new(["keys", row.Binding.Group, row.Binding.Name], JsonSerializer.Serialize(
            row.Binding.Buttons ? BindingNames.ButtonsName(code) : BindingNames.KeyName(code)));

    // Every active binding, other than those in skipped, that reads the code in a place shared with places, once per
    // binding; as KeyClashes does at load, dev-mode keys, fixed keys, Ctrl keys, keys whose feature is off and unbound
    // holds claim nothing.
    private List<(BoundKey Binding, string Does)> Clashes(
        BoundKey binding, KeyPlaces places, ModSettings now, int code, params string[] skipped)
    {
        List<(BoundKey Binding, string Does)> found = [];
        if (code == 0)
        {
            return found;
        }
        foreach (var entry in entries)
        {
            var key = entry.Key;
            if (key.Hidden || key.Fixed is not null || !now.IsOn(entry.Feature) || !KeyClashes.Overlap(entry.Places, places))
            {
                continue;
            }
            BoundKey? hit = null;
            if (!binding.Buttons && key.Key is { } bound && !key.WithCtrl && bound.From(now) == code)
            {
                hit = bound;
            }
            if (binding.Buttons && key.Button is { } button)
            {
                var hold = key.Hold is null ? 0 : key.Hold.From(now);
                var mask = hold | button.From(now);

                // The same rule as the load: a single button inside a chord clashes too (KeyClashes.PadsClash).
                if ((key.Hold is null || hold != 0) && KeyClashes.PadsClash(mask, code))
                {
                    hit = button;
                }
            }
            if (hit is null)
            {
                continue;
            }
            var path = Path(hit);
            if (!skipped.Contains(path) && found.All(each => Path(each.Binding) != path))
            {
                found.Add((hit, key.Does));
            }
        }
        return found;
    }

    // A key that works in F2 can't take the menu's own keys, or it would take them from the menu.
    private static bool TakesAMenuKey(KeyBindingRow row, int code) =>
        row.Places.HasFlag(KeyPlaces.SettingsMenu) &&
        (row.Binding.Buttons ? (code & SettingsMenuButtons) != 0 : SettingsMenuKeyCodes.Contains(code));

    // The settings menu's own keys and buttons (SettingsMenu.Input.cs): moving, changing, Enter, Escape, the groups and
    // sections, Delete, and Y and N for its questions; A, B, X, the D-pad and the shoulders on the pad.
    private static readonly HashSet<int> SettingsMenuKeyCodes =
        [0x0D, 0x1B, 0x21, 0x22, 0x25, 0x26, 0x27, 0x28, 0x2E, 0x4E, 0x59];

    private const int SettingsMenuButtons = 0x4000 | 0x2000 | 0x8000 | 0x0010 | 0x0040 | 0x0080 | 0x0020 | 0x0400 |
        0x0800 | 0x0100 | 0x0200;

    private static void Add(List<(BoundKey Binding, string Does, KeyPlaces Places)> found, BoundKey binding, string does, KeyPlaces places)
    {
        var at = found.FindIndex(row => Path(row.Binding) == Path(binding));
        if (at < 0)
        {
            found.Add((binding, does, places));
            return;
        }
        found[at] = found[at] with { Places = found[at].Places | places };
    }

    private static string Path(BoundKey binding) => $"{binding.Group}.{binding.Name}";
}
