using Metaphor.ChoiceCatalogue;
using Metaphor.ScreenCensus;
using Metaphor.Settings.Tests;

namespace Metaphor.Features.Menus.Tests;

// Issue #1964: the choice page's Totals section held running counts, so two pull requests that each voiced a different
// route edited the same lines and conflicted (the generated-pages rule, #1953). Two branches that each speak a
// different route must merge line by line into the page the merged mod renders, which the page check then passes.
[Trait("Category", "Unit")]
public sealed class ChoiceMergeTests
{
    private const string ReplyScreen = "CommonTalkChoice@ope@ui@app";
    private const string YesNoScreen = "YesNoChoiceSample@ope@ui@app";

    [Fact]
    public void TwoBranchesSpeakingDifferentRoutesMergeIntoTheCurrentPage()
    {
        var before = Catalogue(Routes());
        var ours = Catalogue(Routes("DialogueChoices"));
        var theirs = Catalogue(Routes("YesNoDialogFocus"));
        var both = Catalogue(Routes("DialogueChoices", "YesNoDialogFocus"));

        var (conflicts, merged) = GitMergeFile.Merge(
            ChoicePage.Render(before, Routes()),
            ChoicePage.Render(ours, Routes("DialogueChoices")),
            ChoicePage.Render(theirs, Routes("YesNoDialogFocus")));

        Assert.True(conflicts == 0, merged);
        Assert.Equal(ChoicePage.Render(both, Routes("DialogueChoices", "YesNoDialogFocus")), merged);
        Assert.Empty(ChoicePage.Problems(both.Write(), merged, Routes("DialogueChoices", "YesNoDialogFocus")));
    }

    [Fact]
    public void ThePageHoldsNoRunningTotals()
    {
        var page = ChoicePage.Render(Catalogue(Routes()), Routes());

        Assert.DoesNotContain("## Totals", page, StringComparison.Ordinal);
        Assert.DoesNotContain(" choices: ", page, StringComparison.Ordinal);
    }

    // Three neighbouring choices, one per route, then one nobody has seen.
    private static Catalogue Catalogue(ChoiceRoutes routes) => new Catalogue(1946, new string('c', 64), "EN", 3, 0, 0,
    [
        new Choice("A", "field/a.msg", 2, [new ScriptSite("MsgRequestSelect", null, 1, "a.cnut")], [], 0, [], 0, ChoiceStatus.Unknown),
        new Choice("B", "field/b.msg", 2, [], ["b01"], 0, [], 0, ChoiceStatus.Unknown),
        new Choice("C", "field/c.msg", 2, [new ScriptSite(ScriptChoiceSites.Confirm, null, 1, "c.cnut")], [], 0, [], 0, ChoiceStatus.Unknown),
        new Choice("D", "field/d.msg", 2, [], [], 0, [], 0, ChoiceStatus.Unknown),
    ]).WithStatuses(routes);

    private static ChoiceRoutes Routes(params string[] features) =>
        new(new HashSet<string>(features, StringComparer.Ordinal),
            new ModScreens(new Dictionary<string, string>(StringComparer.Ordinal) { [YesNoScreen] = "YesNo.Screen", [ReplyScreen] = "Talk.Screen" },
                new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)));
}
