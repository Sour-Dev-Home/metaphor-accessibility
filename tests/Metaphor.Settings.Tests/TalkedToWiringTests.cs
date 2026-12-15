using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;

namespace Metaphor.Settings.Tests;

/// <summary>The sonar going quiet for someone talked to (#1969), composed as the mod composes it: the lines the hooks
/// report and the menu screens reach <see cref="TalkedTo"/>, the sonar asks it, and the nearby list still says the person. Fails if that
/// wiring is removed.</summary>
[Trait("Category", "Unit")]
public sealed class TalkedToWiringTests
{
    private const int KeyN = 0x4E;

    private readonly OnePerson field = new();
    private readonly SonarCues cues = new();
    private readonly RecordingAnnouncer announcer = new();
    private readonly ComposedMod composed;
    private long now = 10_000;

    public TalkedToWiringTests()
    {
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("""{"field":{"sonar":true}}""");
        composed = ModComposition.Compose(
            modules, FakeReads.Make(field: field) with { Clock = () => now },
            new StoppableAnnouncer(announcer, () => { }), cues, settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
    }

    [Fact]
    public void AfterATalkThePersonStopsSoundingAndStaysInTheNearbyList()
    {
        Run(1500);
        Assert.Equal(1, cues.Sounding);

        composed.Context.Events.Requested(new LineRequested(0, "MES_npc_0001_001_KING_47_000"));
        field.Roaming = false;
        Run(1000);
        field.Roaming = true;
        Run(3000);

        Assert.Equal(0, cues.Sounding);
        var said = announcer.Said.Count;
        Run(50, KeyN);
        Assert.Contains(announcer.Said.Skip(said), line => line.Text.Contains("Person", StringComparison.Ordinal));
    }

    [Fact]
    public void AfterATalkThatOpensTheShopThePersonStillSounds()
    {
        Run(1500);
        composed.Context.Events.Requested(new LineRequested(0, "MES_dng_npc_D02_02_Merchant_01"));
        field.Roaming = false;
        Run(1000);
        composed.Context.Screens.MenusRead(true);
        // The shop's top menu as the 2026-12-15 session logged its cursor.
        composed.Context.Screens.Observe(new CursorInput(1, 0x22045e8, 1, 1, 0, 0, 0x46, CursorScreens.ShopMenuClass, 3));
        composed.Context.Screens.MenusRead(false);
        field.Roaming = true;
        Run(3000);

        Assert.Equal(1, cues.Sounding);
    }

    private void Run(long milliseconds, params int[] keys)
    {
        for (var end = now + milliseconds; now < end;)
        {
            now += 50;
            foreach (var controls in composed.Context.Controls)
            {
                controls.Keys(keys);
            }
        }
    }

    private sealed class SonarCues : ICuePlayer
    {
        private readonly HashSet<ToneChannel> held = [];

        public int Sounding => held.Count(channel => Sonar.Channels.Contains(channel));

        public void Play(Cue cue)
        {
        }

        public void Play(Cue cue, double pan)
        {
        }

        public void Hold(ToneChannel channel, HeldTone tone) => held.Add(channel);

        public void Silence(ToneChannel channel) => held.Remove(channel);
    }

    // Someone to talk to, with the game's prompt on them.
    private sealed class OnePerson : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => new(
            0, 0, 0, 0, [new FieldUnit(FieldKind.Person, 0, 0, 500, Id: "npc-0-88", TalkPrompt: true)], MapId: 1);

        public int? MapId() => 1;

        public FieldPose? ReadPose() => new FieldPose(0, 0, 0, 0);
    }
}
