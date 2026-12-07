using System.Text.Json;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>What adding or clearing an action's pad chord does (#1188, the maintainer's conditions on the issue): a
/// chord needs two buttons or more; one that clashes with another active mod key where both work
/// (<see cref="KeyClashes.PadsClash"/>, the mod's own chords and the player's) is refused and said; one the game's own
/// pad bindings use where the action works is said and asks to keep it. Up to <see cref="PadChords.Slots"/>; a third
/// takes the older one's place.</summary>
internal sealed class PadChordRules(IReadOnlyList<KeyEntry> entries, BoundKeys? game)
{
    private readonly IReadOnlyList<PadChordAction> actions = PadChords.Of(entries);

    /// <summary>The actions that take chords, in registration order.</summary>
    public IReadOnlyList<PadChordAction> Actions => actions;

    public (SettingChange? Change, string? Refusal) Bind(PadChordRow row, ModSettings now, int chord)
    {
        var name = BindingNames.SpokenButtons(chord) ?? BindingNames.None;
        if (!PadChords.IsChord(chord))
        {
            return (null, $"{name} is one button; a chord needs two or more. Nothing changed.");
        }
        var action = row.Action;
        var set = action.Set(now);
        if (set.Contains(chord) || action.Pad(now) == chord)
        {
            return (null, $"{name} is already {action.Does}. Nothing changed.");
        }
        var clashes = ModClashes(action, now, chord);
        if (clashes.Count > 0)
        {
            return (null, $"{name} is {string.Join(" and ", clashes)}. Nothing changed.");
        }
        var gameUses = game is null ? [] : GameKeyUses.ClashingPad(chord, action.Places, game);
        // #1739: a chord's first button reaches the game as it goes down (PadChordAliases) unless a held-back button
        // (ShoulderTaps.Holdable) is in it, so one with a button the game holds or repeats there is refused.
        if ((chord & ShoulderTaps.Holdable) == 0 && gameUses.Where(use => use.Held).ToList() is [_, ..] held)
        {
            return (null, $"{name} is {GameKeyUses.Said(held)}, which the game holds or repeats, so it can't be " +
                "shared. Nothing changed.");
        }
        var slot = Array.IndexOf(set, 0);
        var change = slot >= 0
            ? Write(action.Chords[slot], chord) with { Said = $"{action.Does}, {name}, saved." }
            : Write(action.Chords[0], set[1]) with
            {
                Also = [Write(action.Chords[1], chord)],
                Said = $"{action.Does}, {name}, saved, in place of {BindingNames.SpokenButtons(set[0])}.",
            };
        return (gameUses.Count == 0
            ? change
            : change with { Ask = $"{name} is also {GameKeyUses.Said(gameUses)}. Keep it? Yes or no." }, null);
    }

    public static (SettingChange? Change, string? Refusal) Clear(PadChordRow row, ModSettings now)
    {
        var action = row.Action;
        if (action.Set(now).All(chord => chord == 0))
        {
            return (null, $"{action.Does} has no pad chords of yours. Nothing changed.");
        }
        var cleared = action.Chords.Select(chord => Write(chord, 0)).ToList();
        return (cleared[0] with
        {
            Also = [.. cleared.Skip(1)],
            Said = $"{action.Does}, your pad chords cleared; its own keys still work.",
        }, null);
    }

    /// <summary>The changes clearing every action's chords.</summary>
    public IEnumerable<SettingChange> ClearAll() =>
        actions.SelectMany(action => action.Chords).Select(chord => Write(chord, 0));

    // Written as the player would write it, "LB+Y": the default encoder would write the plus as +. Button names are
    // letters and digits only, so nothing in them needs escaping.
    internal static SettingChange Write(BoundKey chord, int mask) =>
        new(["keys", chord.Group, chord.Name], JsonSerializer.Serialize(BindingNames.ButtonsName(mask), Relaxed));

    private static readonly JsonSerializerOptions Relaxed =
        new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>What each active action whose own chords hold <paramref name="mask"/> where <paramref name="places"/>
    /// are does, for a pad key row's new button (#1188); <paramref name="skipped"/> is the row's own action.</summary>
    public List<string> ChordsHolding(int mask, KeyPlaces places, ModSettings now, BoundKey skipped) =>
    [
        .. actions.Where(action => action.IsOn(now) && KeyClashes.Overlap(action.Places, places) &&
                action.Key.Button != skipped && action.Set(now).Any(chord => PadChordAction.Overlaps(chord, mask)))
            .Select(action => $"in your pad chord for {action.Does}"),
    ];

    // What every other active key whose pad binding or chord overlaps the chord where the action works does
    // (PadChordAction.Overlaps), once each; the open-settings chord too, so a chord can't take the way into F2, even
    // as a part of it.
    private List<string> ModClashes(PadChordAction action, ModSettings now, int chord)
    {
        List<string> found = [];
        foreach (var entry in entries)
        {
            var key = entry.Key;
            if (key.Hidden || key.Fixed is not null || (key.Button is null && key.Key is null) || !now.IsOn(entry.Feature) ||
                !KeyClashes.Overlap(entry.Places, action.Places) || found.Contains(key.Does))
            {
                continue;
            }
            var other = new PadChordAction(key.Does, entry.Places, entry.Feature, key);
            if (other.Chords.SequenceEqual(action.Chords))
            {
                continue;
            }
            var own = other.Pad(now);
            if (PadChordAction.Overlaps(own, chord) || other.Set(now).Any(each => PadChordAction.Overlaps(each, chord)))
            {
                found.Add(key.Does);
            }
        }
        return found;
    }
}
