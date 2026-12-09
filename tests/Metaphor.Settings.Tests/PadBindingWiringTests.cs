using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;

namespace Metaphor.Settings.Tests;

/// <summary>The pad chords of #1787, composed as the mod composes them: objective guidance from the pad first (LB held
/// with Menu in free roam says what the objective key says, and Menu is kept from the game), then each other chord
/// that stood in for a keyboard-only key says what its key says. Each fails if the chord's wiring in its module or its
/// default is removed.</summary>
[Trait("Category", "Unit")]
public sealed class PadBindingWiringTests
{
    private const int Lb = 0x0400;
    private const int Rb = 0x0800;
    private const int Triggers = 0x0100 | 0x0200;
    private const int Menu = 0x0008;
    private const int KeyO = 0x4F;

    private readonly RecordingAnnouncer announcer = new();

    private InputFrame Compose(string field, bool battle = false)
    {
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("{ \"tipsHeard\": [\"menu-keys\"], \"field\": { " + field + " } }");
        var composed = ModComposition.Compose(
            modules, FakeReads.Make(scene: new Scene(battle), field: new Roaming()),
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        return new InputFrame(new Game(), composed.Screens, [.. composed.Context.Controls], null, null, null);
    }

    private string? SaidOn(Action press)
    {
        var before = announcer.Said.Count;
        press();
        return announcer.Said.Count > before ? announcer.Said[^1].Text : null;
    }

    [Fact]
    public void LbWithMenuSaysWhatTheObjectiveKeySaysAndKeepsMenuFromTheGame()
    {
        var frame = Compose("\"objectiveGuidance\": true");
        var fromKey = SaidOn(() =>
        {
            frame.Keys([KeyO]);
            frame.Keys([]);
        });
        frame.Pad(0, Lb, made: true);

        var handed = 0;
        var fromPad = SaidOn(() => handed = frame.Pad(0, Lb | Menu, made: true).Buttons);

        Assert.NotNull(fromKey);
        Assert.Equal(fromKey, fromPad);
        Assert.Equal(0, handed & Menu);
    }

    [Fact]
    public void WithObjectiveGuidanceOffMenuReachesTheGameAndNothingIsSaid()
    {
        var frame = Compose("\"objectiveGuidance\": false");
        frame.Pad(0, Lb, made: true);

        var handed = 0;
        var said = SaidOn(() => handed = frame.Pad(0, Lb | Menu, made: true).Buttons);

        Assert.Null(said);
        Assert.Equal(Menu, handed & Menu);
    }

    [Fact]
    public void MenuAloneReachesTheGameAndSaysNothing()
    {
        var frame = Compose("\"objectiveGuidance\": true");

        var handed = 0;
        var said = SaidOn(() => handed = frame.Pad(0, Menu, made: true).Buttons);

        Assert.Null(said);
        Assert.Equal(Menu, handed);
    }

    // Each chord against its key, on the defaults: the key, the held buttons, the chord's last button, and whether a
    // battle is on. N, P, U, ] and [ in the field; I and M in a battle; F11 anywhere.
    [Theory]
    [InlineData(0x4E, Lb, 0x0002, false)]
    [InlineData(0x50, Lb, 0x0001, false)]
    [InlineData(0x55, Rb, 0x0004, false)]
    [InlineData(0xDD, Rb, 0x0040, false)]
    [InlineData(0xDB, Rb, 0x0010, false)]
    [InlineData(0x49, Lb, 0x1000, true)]
    [InlineData(0x4D, Triggers, 0x0020, true)]
    [InlineData(0x7A, Triggers, 0x2000, false)]
    [InlineData(0x38, Triggers, 0x4000, false)]
    public void EachChordSaysWhatItsKeySays(int key, int hold, int button, bool battle)
    {
        var keyed = Compose("", battle);
        // A first read says any first-time tip (the first battle's), so it isn't taken for the key's line.
        keyed.Keys([]);
        var fromKey = SaidOn(() =>
        {
            keyed.Keys([key]);
            keyed.Keys([]);
        });
        var padded = Compose("", battle);
        padded.Keys([]);
        padded.Pad(0, hold, made: true);

        var handed = 0;
        var fromPad = SaidOn(() => handed = padded.Pad(0, hold | button, made: true).Buttons);

        Assert.NotNull(fromKey);
        Assert.Equal(fromKey, fromPad);
        Assert.Equal(0, handed & button);
    }

    private sealed class Roaming : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => null;

        public int? MapId() => null;

        public FieldPose? ReadPose() => null;
    }

    private sealed class Scene(bool on) : IBattleScene
    {
        public bool InBattle() => on;
    }

    private sealed class Game : IGameInputState
    {
        public long? DialogueWindow() => null;

        public bool MenusOpen() => false;
    }
}
