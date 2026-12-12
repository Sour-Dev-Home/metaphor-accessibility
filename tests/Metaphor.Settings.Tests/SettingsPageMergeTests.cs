using Metaphor.Core.Settings;
using Metaphor.SettingsReference;

namespace Metaphor.Settings.Tests;

/// <summary>Issue #1953: parallel PRs that each added a setting conflicted on this page, both appending a row at the
/// end of the same section and both editing the one line listing a whole F2 group's keys. Two branches that each add a
/// setting, after every existing one and in neighbouring F2 groups, must merge line by line into the page the merged
/// code renders, which the stale check compares against.</summary>
[Trait("Category", "Unit")]
public sealed class SettingsPageMergeTests
{
    private static readonly SettingsLayout.Place[] Places =
    [
        new("speech.alpha", "Menus", "Screens", false),
        new("speech.golf", "Menus", "Screens", false),
        new("speech.mike", "Menus", "Screen details", true),
    ];

    [Fact]
    public void TwoBranchesAddingASettingEachMergeIntoTheCurrentPage()
    {
        var echo = new SettingsLayout.Place("speech.echo", "Menus", "Screens", false);
        var kilo = new SettingsLayout.Place("speech.kilo", "Menus", "Screen details", true);

        var (conflicts, merged) = GitMergeFile.Merge(
            Page([Base.Alpha, Base.Golf, Base.Mike], Places),
            Page([Base.Alpha, Base.Golf, Base.Mike, Ours.Echo], [.. Places[..2], echo, Places[2]]),
            Page([Base.Alpha, Base.Golf, Base.Mike, Theirs.Kilo], [.. Places, kilo]));

        Assert.True(conflicts == 0, merged);
        Assert.Equal(Page([Base.Alpha, Base.Golf, Base.Mike, Ours.Echo, Theirs.Kilo], [.. Places[..2], echo, Places[2], kilo]), merged);
    }

    private static string Page(Enum[] features, SettingsLayout.Place[] places) =>
        SettingsPage.Render(SettingCatalogue.From(features), places);

    private enum Base
    {
        [SettingKey("speech", "alpha", "Alpha", Order = 1, Description = "Alpha.")]
        Alpha,

        [SettingKey("speech", "golf", "Golf", Order = 2, Description = "Golf.")]
        Golf,

        [SettingKey("speech", "mike", "Mike", Order = 3, Description = "Mike.")]
        Mike,
    }

    // Each branch's new setting comes last by Order, as a new feature's does.
    private enum Ours
    {
        [SettingKey("speech", "echo", "Echo", Order = 10, Description = "Echo.")]
        Echo,
    }

    private enum Theirs
    {
        [SettingKey("speech", "kilo", "Kilo", Order = 10, Description = "Kilo.")]
        Kilo,
    }
}
