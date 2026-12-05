using System.Text.Json;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>One mod key's row in F2 (#1166): "Next enemy, K, in battle". Enter or A asks for the new key (a pad row,
/// the new button), Delete or X puts the default back; Left and Right only say it. Its sub-group is where it works:
/// menus (anywhere, menus or the settings menu), dialogue, the field or battle, the first that fits.</summary>
public sealed record KeyBindingRow : PlayerSetting
{
    private readonly KeyRebinding rebinding;
    private readonly Func<int, string?> keyName;

    internal KeyBindingRow(KeyRebinding rebinding, BoundKey binding, string does, KeyPlaces places, Func<int, string?> keyName)
        : base(PlayerSettings.Keys, binding.Buttons ? $"{does} on the pad" : does, "")
    {
        this.rebinding = rebinding;
        this.keyName = keyName;
        Binding = binding;
        Does = does;
        Places = places;
        Description = (binding.Buttons
            ? "Enter or A, then the new button, changes it; Escape or B cancels. "
            : "Enter or A, then the new key, changes it; Escape or B cancels. ") +
            $"Delete or X puts it back to {Name(binding.Default)}.";
    }

    /// <summary>The binding it changes.</summary>
    public BoundKey Binding { get; }

    /// <summary>What the key does, as the help says it.</summary>
    public string Does { get; }

    /// <summary>Everywhere the key works.</summary>
    public KeyPlaces Places { get; }

    public override string Key => SettingsLayout.KeyRowsKey(
        (Places & (KeyPlaces.Anywhere | KeyPlaces.Menu | KeyPlaces.SettingsMenu)) != 0 ? "menus"
        : Places.HasFlag(KeyPlaces.Dialogue) ? "dialogue"
        : Places.HasFlag(KeyPlaces.Field) ? "field"
        : "battle");

    public override string Value(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return $"{Name(Binding.From(settings))}, {Where()}";
    }

    public override SettingChange? Change(ModSettings settings, int steps) => null;

    /// <summary>A code as said: a key by the player's keyboard's name for it, a pad mask by its buttons; "none" for 0.
    /// </summary>
    public string Name(int code) =>
        code == 0 ? BindingNames.None
        : Binding.Buttons ? BindingNames.SpokenButtons(code)!
        : keyName(code) ?? BindingNames.SpokenKey(code)!;

    internal (SettingChange? Change, string? Refusal) Bind(ModSettings now, int code, bool reset) =>
        rebinding.Bind(this, now, code, reset);

    // "anywhere", "in battle", "in menus and dialogue".
    private string Where()
    {
        if (Places.HasFlag(KeyPlaces.Anywhere))
        {
            return "anywhere";
        }
        var names = new (KeyPlaces Place, string Name)[]
        {
            (KeyPlaces.Menu, "menus"), (KeyPlaces.Dialogue, "dialogue"), (KeyPlaces.Field, "the field"),
            (KeyPlaces.Battle, "battle"), (KeyPlaces.SettingsMenu, "the settings menu"),
        }.Where(pair => Places.HasFlag(pair.Place)).Select(pair => pair.Name).ToList();
        return names.Count switch
        {
            0 => "nowhere",
            1 => $"in {names[0]}",
            _ => $"in {string.Join(", ", names[..^1])} and {names[^1]}",
        };
    }
}

/// <summary>"Reset all keys" (#1166): after a Yes, every key row's binding back to its default, in one write. A default
/// another action has since taken is resolved as at load (<see cref="KeyClashes"/>): the later action is left unbound
/// and said. <paramref name="ClashesAfter"/> finds the clashes in the settings a reset would leave.</summary>
public sealed record ResetAllKeysRow(
    IReadOnlyList<KeyBindingRow> KeyRows, Func<ModSettings, IReadOnlyList<KeyClash>> ClashesAfter)
    : PlayerSetting(PlayerSettings.Keys, "Reset all keys", "Puts every key in this list back to its default and clears your own pad chords, after a Yes.")
{
    public override string Key => SettingsLayout.ResetAllKeysKey;

    public override string Value(ModSettings settings) => "press Enter or A";

    /// <summary>The changes clearing the player's own pad chords too (#1188); none by default.</summary>
    public Func<IEnumerable<SettingChange>> Cleared { get; init; } = () => [];

    public override SettingChange? Change(ModSettings settings, int steps) => null;

    public override SettingChange? Activate(ModSettings settings)
    {
        var changes = KeyRows.Select(row => KeyRebinding.Write(row, row.Binding.Default)).Concat(Cleared()).ToList();
        if (changes.Count == 0)
        {
            return null;
        }
        var reset = settings.WithBindings(KeyRows.Select(
            row => new KeyValuePair<string, int>($"{row.Binding.Group}.{row.Binding.Name}", row.Binding.Default)));
        // As at load the later action is left unbound; but a key this row doesn't reset (the open-settings key moved in
        // the file) keeps its key, so the row's action is the one left unbound.
        var rowPaths = KeyRows.Select(row => $"{row.Binding.Group}.{row.Binding.Name}").ToHashSet(StringComparer.Ordinal);
        List<string> told = [];
        foreach (var clash in ClashesAfter(reset))
        {
            var (unbound, unboundAction, keeper) = rowPaths.Contains(clash.UnboundPath) || !rowPaths.Contains(clash.FirstPath)
                ? (clash.UnboundPath, clash.SecondAction, clash.FirstAction)
                : (clash.FirstPath, clash.FirstAction, clash.SecondAction);
            if (!rowPaths.Contains(unbound))
            {
                continue;
            }
            var at = unbound.IndexOf('.', StringComparison.Ordinal);
            var path = new[] { "keys", unbound[..at], unbound[(at + 1)..] };
            changes.RemoveAll(change => change.Path.SequenceEqual(path));
            changes.Add(new(path, JsonSerializer.Serialize(
                BindingNames.IsButtons(path[2]) ? BindingNames.ButtonsName(0) : BindingNames.KeyName(0))));
            told.Add($"{unboundAction} is unbound: {clash.Binding} is used by {keeper}.");
        }
        var said = told.Count == 0 ? "Every key back to its default, saved." : "Reset all keys. " + string.Join(" ", told);
        return changes[0] with
        {
            Also = [.. changes.Skip(1)],
            Ask = "Put every key back to its default? Yes or no.",
            Said = said,
        };
    }
}
