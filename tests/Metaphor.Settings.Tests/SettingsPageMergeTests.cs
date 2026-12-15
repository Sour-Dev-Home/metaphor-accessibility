using Metaphor.Core.Settings;
using Metaphor.SettingsReference;

namespace Metaphor.Settings.Tests;

/// <summary>Issue #1953: parallel PRs that each added a setting conflicted on this page, both editing the one line
/// that listed a whole F2 group's keys. Two branches that each add a setting, in different sections of the page but the
/// same F2 group, must merge line by line into the page the merged code renders, which the stale check compares
/// against. A section lists its rows by Order, so two settings that both come last in one section still conflict, by
/// design: those pull requests merge one at a time.</summary>
[Trait("Category", "Unit")]
public sealed class SettingsPageMergeTests
{
    private static readonly SettingsLayout.Place[] Places =
    [
        new("speech.alpha", "Menus", "Screens", false),
        new("field.golf", "Menus", "Screens", false),
        new("speech.mike", "Menus", "Screens", false),
    ];

    [Fact]
    public void TwoBranchesAddingASettingEachMergeIntoTheCurrentPage()
    {
        var echo = new SettingsLayout.Place("speech.echo", "Menus", "Screens", false);
        var kilo = new SettingsLayout.Place("field.kilo", "Menus", "Screens", false);

        var (conflicts, merged) = GitMergeFile.Merge(
            Page([Base.Alpha, Base.Golf, Base.Mike], Places),
            Page([Base.Alpha, Base.Golf, Base.Mike, Ours.Echo], [Places[0], echo, Places[1], Places[2]]),
            Page([Base.Alpha, Base.Golf, Base.Mike, Theirs.Kilo], [.. Places, kilo]));

        Assert.True(conflicts == 0, merged);
        Assert.Equal(Page([Base.Alpha, Base.Golf, Base.Mike, Ours.Echo, Theirs.Kilo], [Places[0], echo, Places[1], Places[2], kilo]), merged);
    }

    private static string Page(Enum[] features, SettingsLayout.Place[] places) =>
        SettingsPage.Render(SettingCatalogue.From(features), places);

    private enum Base
    {
        [SettingKey("speech", "alpha", "Alpha", Order = 1, Description = "Alpha.")]
        Alpha,

        [SettingKey("field", "golf", "Golf", Order = 1, Description = "Golf.")]
        Golf,

        [SettingKey("speech", "mike", "Mike", Order = 2, Description = "Mike.")]
        Mike,
    }

    private enum Ours
    {
        [SettingKey("speech", "echo", "Echo", Order = 10, Description = "Echo.")]
        Echo,
    }

    private enum Theirs
    {
        [SettingKey("field", "kilo", "Kilo", Order = 10, Description = "Kilo.")]
        Kilo,
    }
}
