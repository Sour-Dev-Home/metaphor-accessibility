using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>A screen's keys tip held behind a voice (#2490), composed as the mod composes it: the hold asks the menu
/// screens and the cursor calls whether the tip's screen is still up. The dialog is one shown outside the menus, which
/// nothing leaves, so once it closes only its cursor going quiet tells.</summary>
[Trait("Category", "Unit")]
public sealed class HeldTipWiringTests
{
    private static readonly CursorInput Dialog =
        new(1, 0x22045e8, 1, 1, 0, 0, 0x46, "YesNoChoiceSample@ope@ui@app", 2);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AScreensHeldTipIsSaidAfterTheVoiceOnlyIfTheScreenIsStillUp(bool up)
    {
        var modules = FeatureModules.Create();
        var announcer = new RecordingAnnouncer();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("""{"speech":{"policy":true,"voiceHold":true}}""");
        long now = 1_000_000;
        var timers = new ManualTime();
        var sample = new VoiceSample(false, 0f);
        var composed = ModComposition.Compose(
            modules, FakeReads.Make() with
            {
                Clock = () => now,
                Timers = timers,
                Voice = () => sample,
                GameDevice = () => 2, // The keyboard, which the tip names.
                ActionBindings = () => new Dictionary<int, ActionBinding> { [GameActions.Confirm.Id] = new(0x4000, 0, 0x20) },
            },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        void Frame(bool dialog)
        {
            now += 50;
            foreach (var controls in composed.Context.Controls)
            {
                controls.Keys([]);
            }
            if (dialog)
            {
                composed.Context.Cursors.Handled(Dialog);
            }
            timers.Advance(50);
        }
        bool TipSaid() => announcer.Said.Any(line => line.Text.StartsWith("Game keys", StringComparison.Ordinal));
        Frame(dialog: false);
        sample = new VoiceSample(true, 2f); // Two seconds of voice.
        Frame(dialog: false);

        composed.Context.Screens.MenusRead(true);
        for (var at = 0; at < 1000; at += 50)
        {
            Frame(dialog: true);
        }
        Assert.False(TipSaid());
        for (var at = 0; at < 3000; at += 50)
        {
            Frame(dialog: up);
        }

        Assert.Equal(up, TipSaid());
    }

    // The new-skill list is named after the cursor hook, so its cursor's calls aren't known by that
    // name.
    [Fact]
    public void ATipOfAScreenNamedAfterTheHookFitsUntilAnotherScreenOpens()
    {
        var announcer = new RecordingAnnouncer();
        var composed = Compose(announcer, () => 1_000_000);
        composed.Context.Screens.MenusRead(true);

        composed.Context.Screens.Observe(Dialog with { ScreenClass = NewSkillFocus.Screen.ScreenClass });
        var tip = TipOf(announcer, "Game keys");

        Assert.True(tip.Fits());
        composed.Context.Screens.MenusRead(false);
        Assert.False(tip.Fits());
    }

    [Fact]
    public void TheSettingsMenusTipFitsOnlyWhileItIsOpen()
    {
        var announcer = new RecordingAnnouncer();
        var composed = Compose(announcer, () => 1_000_000);
        Press(composed, 0x71); // F2
        var tip = TipOf(announcer, SettingsMenu.TipText);

        Assert.True(tip.Fits());
        Press(composed, 0x71);
        Assert.False(tip.Fits());
    }

    [Fact]
    public void TheKeyListsTipFitsOnlyWhileItIsOpen()
    {
        var announcer = new RecordingAnnouncer();
        var composed = Compose(announcer, () => 1_000_000);
        Press(composed, 0x70); // F1
        var tip = TipOf(announcer, "In the key list");

        Assert.True(tip.Fits());
        Press(composed, 0x1B); // Escape
        Assert.False(tip.Fits());
    }

    [Fact]
    public void TheTravelMapsTipsFitOnlyWhileTheMapDraws()
    {
        var announcer = new RecordingAnnouncer();
        long now = 1_000_000;
        var composed = Compose(announcer, () => now);
        composed.Events.Compiled(new MessageFileCompiled("EN/message/Made_Places.msg", 4, "@Made_Place_000\n{\nHarbour\n}"));
        composed.Context.Find<TravelMapList>()!.Frame(new MapView());
        composed.Context.Find<TravelMapDestination>()!.Shown(new MessageReference(4, 0), null);
        TipLine[] tips = [TipOf(announcer, "Travel map."), TipOf(announcer, WorldMapTip.Text)];

        Assert.All(tips, tip => Assert.True(tip.Fits()));
        now += TravelMapList.UpMilliseconds;
        Assert.All(tips, tip => Assert.False(tip.Fits()));
    }

    private static TipLine TipOf(RecordingAnnouncer announcer, string start) =>
        Assert.Single(announcer.Said, line => line.Text.StartsWith(start, StringComparison.Ordinal)).Tip!;

    // Every feature on, testing ones too, with no voice up: each tip is said at once.
    private static ComposedMod Compose(RecordingAnnouncer announcer, Func<long> now)
    {
        var modules = FeatureModules.Create();
        var store = new Store();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { }, testingOn: true);
        settings.Load(store.Read());
        return ModComposition.Compose(
            modules, FakeReads.Make(field: new Field()) with
            {
                Clock = now,
                GameDevice = () => 2,
                ActionBindings = () => new Dictionary<int, ActionBinding> { [GameActions.Confirm.Id] = new(0x4000, 0, 0x20) },
            },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"), store: store);
    }

    private static void Press(ComposedMod composed, int key)
    {
        foreach (var keys in new int[][] { [key], [] })
        {
            IReadOnlyList<int> handed = keys;
            foreach (var controls in composed.Context.Controls)
            {
                handed = controls.Keys(handed);
            }
        }
    }

    private sealed class Store : ISettingsStore
    {
        private string text = """{ "speech": { "firstLaunchSetup": false } }""";

        public string? Read() => text;

        public void Write(string text) => this.text = text;
    }

    private sealed class Field : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => null;

        public int? MapId() => 100;

        public FieldPose? ReadPose() => null;
    }

    private sealed class MapView : ITravelMapView
    {
        public (int Kind, int Id)? Pin => (0, 0);

        public bool TakesInput => true;

        public string InputNote => "";

        public IReadOnlyList<TravelMapPlace> Places(int kind) => [];

        public void Jump(TravelMapPlace place)
        {
        }
    }
}
