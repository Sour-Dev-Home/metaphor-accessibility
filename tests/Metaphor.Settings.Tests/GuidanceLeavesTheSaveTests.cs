using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;

namespace Metaphor.Settings.Tests;

/// <summary>#2073, composed as the mod composes it: guidance that carries on by itself ends for good when the player
/// loads another save or leaves for the title screen, and carries on when the load screen is only looked at. The order
/// of events is the 2026-12-15 recordings'; the map and the chest are made up.</summary>
[Trait("Category", "Unit")]
public sealed class GuidanceLeavesTheSaveTests
{
    private const int KeyK = 0x4B;
    private const int KeyY = 0x59;
    private const string LoadQuestion = "System_Load_03";
    private const string Again = "Guiding to Chest again";

    private readonly RecordingAnnouncer announcer = new();
    private readonly Ground field = new();
    private readonly ComposedMod composed;
    private long now = 1_000_000;

    public GuidanceLeavesTheSaveTests()
    {
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { }, testingOn: true);
        composed = ModComposition.Compose(
            modules, FakeReads.Make(field: field) with { Clock = () => now },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        Wait(2000);
        Keys(KeyK);
        Keys();
        Keys(KeyY);
        Wait(1000);
        Assert.Contains("Guiding to Chest", Lines());
    }

    private void Keys(params int[] held)
    {
        now += 50;
        foreach (var controls in composed.Context.Controls)
        {
            controls.Keys(held);
        }
    }

    private void Wait(long milliseconds)
    {
        for (var end = now + milliseconds; now < end;)
        {
            Keys();
        }
    }

    private string[] Lines() => [.. announcer.Said.Select(said => said.Text)
        .Where(text => text.StartsWith("Guid", StringComparison.Ordinal))];

    private void Opens(string screenClass, int count)
    {
        composed.Context.Screens.MenusRead(open: true);
        composed.Context.Screens.Observe(new CursorInput(0x5000 + count, null, 1, 1, 0, 0, 0, screenClass, count));
        Wait(200);
    }

    private void AsksToLoad()
    {
        field.Roaming = false;
        Wait(1000);
        Opens(SlotScreens.LoadClass, 17);
        composed.Context.Events.SelectOpened(new SelectRequested(1, LoadQuestion, "System_Choice_YESNO"));
        Opens(CursorScreens.YesNoDialogClass, 2);
        Wait(1000);
    }

    private void BackInTheField(int map)
    {
        field.Map = map;
        Wait(500);
        field.Roaming = true;
        Wait(10_000);
    }

    // The map the save is on can be the same one, and the moment it reads null can be missed on another.
    [Theory]
    [InlineData(7, true)]
    [InlineData(8, true)]
    [InlineData(8, false)]
    public void ASaveLoadedEndsGuidanceForGood(int map, bool unread)
    {
        AsksToLoad();
        if (unread)
        {
            field.Map = null;
            Wait(150);
        }
        BackInTheField(map);

        Assert.Equal(["Guiding to Chest", "Guidance off"], Lines());
        Assert.False(announcer.Said.Last(said => said.Text == "Guidance off").Interrupt);
    }

    [Fact]
    public void ALoadDeclinedCarriesOn()
    {
        AsksToLoad();
        BackInTheField(7);

        Assert.Equal(["Guiding to Chest", Again], Lines());
    }

    // Declined, then something else from the menu leaves the field unread, such as a fast trip and back.
    [Fact]
    public void ALoadDeclinedBeforeAnotherScreenIsForgotten()
    {
        AsksToLoad();
        Opens(SlotScreens.LoadClass, 17);
        field.Map = null;
        Wait(500);
        BackInTheField(7);

        Assert.Equal(["Guiding to Chest", Again], Lines());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheTitleScreenEndsGuidanceForGoodAndSaysSoOnce(bool confirmed)
    {
        field.Roaming = false;
        Wait(1000);
        if (confirmed)
        {
            composed.Context.Layouts.Played(new LayoutAnimation(TitleReturn.Layout, 4590));
        }
        Opens(CursorScreens.TitleClass, 5);
        BackInTheField(7);

        Assert.Equal(["Guiding to Chest", "Guidance off"], Lines());
    }

    private sealed class Ground : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public int? Map { get; set; } = 7;

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => new(0, 0, 0, 0, [new FieldUnit(FieldKind.Chest, 0, 0, 1500, Id: "chest-1")], MapId: Map);

        public int? MapId() => Map;

        public FieldPose? ReadPose() => new FieldPose(0, 0, 0, 0);
    }
}
