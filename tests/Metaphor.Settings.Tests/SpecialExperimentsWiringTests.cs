using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Settings.Tests;

/// <summary>Special Experiments as the mod composes it (#2124): off, its screens say positions only; on, they name
/// themselves, and the recipes' table and the item tables are read.</summary>
[Trait("Category", "Unit")]
public sealed class SpecialExperimentsWiringTests
{
    private readonly RecordingAnnouncer announcer = new();
    private int opened;

    private ComposedMod Compose(string speech)
    {
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("{ \"tipsHeard\": [\"menu-keys\"], \"speech\": { " + speech + " } }");
        var scheduler = new FrameScheduler();
        var reads = FakeReads.Make() with
        {
            Background = scheduler,
            OpenArchive = () =>
            {
                opened++;
                return TestCpk.Archive();
            },
        };
        var composed = ModComposition.Compose(
            modules, reads, new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings,
            report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        composed.Screens.MenusRead(open: true);
        foreach (var control in composed.Context.Controls)
        {
            _ = control.Pad(0, 0, true);
            _ = control.Keys([]);
        }
        scheduler.RunPending();
        return composed;
    }

    private string Said(ComposedMod composed, string screenClass)
    {
        composed.Cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, 0x1, Result: 1, Top: 0, Row: 0, Flags: 0x46,
            screenClass, Count: 2, Shown: 1));
        return announcer.Said[^1].Text;
    }

    [Theory]
    [InlineData("AcademiaShopTopChoice@ope@ui@app", "Special Experiments")]
    [InlineData("AcademiaShopChoicePersona@ope@ui@app", "Masks to make")]
    [InlineData("AcademiaShopChoiceSummon@ope@ui@app", "Vessels to make")]
    [InlineData("AcademiaShopConfirmChoicePersona@ope@ui@app", "Make this mask?")]
    [InlineData("AcademiaShopConfirmChoiceSummon@ope@ui@app", "Make this vessel?")]
    public void TheScreensNameThemselvesOnlyWhileTheSettingIsOn(string screenClass, string name)
    {
        Assert.Equal($"{name}, 1 of 2", Said(Compose("\"specialExperiments\": true"), screenClass));
        Assert.Equal("1 of 2", Said(Compose("\"specialExperiments\": false"), screenClass));
    }

    [Fact]
    public void TheCountScreenNamesItselfOnlyWhileTheSettingIsOn()
    {
        const string screenClass = "AcademiaPurchaseNumSelectChoicePersona@ope@ui@app";

        Assert.StartsWith("How many to make", Said(Compose("\"specialExperiments\": true"), screenClass), StringComparison.Ordinal);
        Assert.Equal("1 of 2", Said(Compose("\"specialExperiments\": false"), screenClass));
    }

    [Fact]
    public void TheSettingReadsTheRecipesAndTheItemNames()
    {
        const string othersOff = "\"moreTermNames\": false, \"battleResultsScreen\": false, \"shopPurify\": false, "
            + "\"shopResults\": false, \"cookingQuantity\": false, ";

        Compose(othersOff + "\"specialExperiments\": false");
        var without = opened;
        opened = 0;
        Compose(othersOff + "\"specialExperiments\": true");

        Assert.True(opened >= without + 2, $"{without} reads off, {opened} on");
    }
}
