using Metaphor.ScreenCensus;
using Metaphor.Settings.Tests;

namespace Metaphor.Features.Menus.Tests;

// Issue #1953: seven screen PRs jammed the merge queue because each regenerated the census, and git conflicted on the
// totals line, on the one line of the mod's own screen names and on neighbouring rows. Two branches that each voice a
// different class, even the next one along, and each add a screen name of their own must merge line by line into the
// page the merged mod renders, which the census check then passes.
[Trait("Category", "Unit")]
public sealed class CensusMergeTests
{
    private static readonly CensusRow[] Before =
    [
        new("A@ope@ui@app", ScreenStatus.Unhandled, "none", "choice, vtable 0x10", 1),
        new("B@ope@ui@app", ScreenStatus.Unhandled, "none", "choice, vtable 0x20", 2),
        new("C@ope@ui@app", ScreenStatus.Unhandled, "none", "choice, vtable 0x30", 3),
        new("D@ope@ui@app", ScreenStatus.Unhandled, "none", "choice, vtable 0x40", 4),
    ];

    [Fact]
    public void TwoBranchesVoicingNeighbouringClassesMergeIntoTheCurrentPage()
    {
        var ours = Voice(Before, "B@ope@ui@app");
        var theirs = Voice(Before, "C@ope@ui@app");
        var both = Voice(ours, "C@ope@ui@app");

        var (conflicts, merged) = GitMergeFile.Merge(
            Render(Before, ["a:screen", "m:screen", "z:screen"]),
            Render(ours, ["a:screen", "f:screen", "m:screen", "z:screen"]),
            Render(theirs, ["a:screen", "m:screen", "t:screen", "z:screen"]));

        Assert.True(conflicts == 0, merged);
        Assert.Equal(Render(both, ["a:screen", "f:screen", "m:screen", "t:screen", "z:screen"]), merged);
        Assert.Empty(CensusCheck.Problems(merged, Mod("B@ope@ui@app", "C@ope@ui@app")));
    }

    private static CensusRow[] Voice(CensusRow[] rows, string screenClass) =>
        [.. rows.Select(r => r.Class == screenClass ? r with { Status = ScreenStatus.Voiced, Evidence = "X." + r.Class } : r)];

    private static string Render(CensusRow[] rows, string[] madeUpNames) =>
        CensusPage.Render(rows, "548ddc95", 5, madeUpNames);

    private static ModScreens Mod(params string[] voiced) => new(
        voiced.ToDictionary(c => c, c => "X." + c, StringComparer.Ordinal),
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal));
}
