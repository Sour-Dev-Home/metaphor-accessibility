using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>A settings file held as text, for tests of what persists: a <see cref="TipStore"/> made from it is a
/// launch, and a second one made from the same file is the next launch.</summary>
internal sealed class FakeSettingsFile
{
    public string? Text { get; set; }

    /// <summary>Whether writes fail, as a file that can't be written does.</summary>
    public bool Unwritable { get; set; }

    public ModSettings Current => ModSettings.Parse(Text, SettingCatalogue.Of<MenusFeature>(), _ => { });

    public bool Set(IReadOnlyList<string> path, string value)
    {
        if (Unwritable || SettingsText.Set(Text, path, value) is not { } after)
        {
            return false;
        }
        Text = after;
        return true;
    }

    public TipStore Tips() => new(() => Current, Set);
}
