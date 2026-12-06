using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle.Tests;

/// <summary>An action line plays the placed hit sound just before it's said (#636, the maintainer's decision of
/// 2026-12-05): the side's hit cue panned by the target's place, one per target for a line with several, spaced
/// <see cref="ActionLineCues.SpacingMilliseconds"/> apart and capped at <see cref="ActionLineCues.MostCues"/>. HP and
/// targets are made up.</summary>
[Trait("Category", "Unit")]
public sealed class ActionLineHitSoundTests
{
    private const int Number = 1;
    private const long Package = 0x50;

    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly List<(Cue Cue, double Pan, string? Sample, int SaidBefore)> played = [];

    private HitLines Lines(Action<BattleSide, int, int>? slotCue = null, bool list = true) =>
        new(announcer, time, _ => null)
        {
            ActionsOn = () => true,
            ListOn = () => list,
            SlotCue = slotCue ?? new PlacedHitCue(new Recording(this)).Play,
        };

    private static BattleHit Enemy(long target, int change, int left) =>
        new(target, change, left, Number, BattleSide.Enemy, HpMax: 1000);

    private static BattleHit Ally(int slot, int change, int left) =>
        new(0x1000 + slot, change, left, Number, BattleSide.Ally, slot, 500, slot + 1);

    private static void Action(HitLines lines, params BattleHit[] hits)
    {
        lines.ActionStarted();
        lines.Actions.Named("Slash");
        foreach (var hit in hits)
        {
            lines.Observe(hit);
        }
        lines.Actions.Ended();
    }

    [Fact]
    public void AnActionLinePlaysTheTargetsPlacedHitSoundJustBeforeItIsSaid()
    {
        var lines = Lines();
        lines.Enemies(Package, [0xa0, 0xb0, 0xc0]);

        Action(lines, Enemy(0xb0, -45, 500));

        Assert.Equal((Cue.EnemyHit, HitLines.Pan(1, 3), null, 1), Assert.Single(played)); // After the name, before the line.
        Assert.Equal(2, announcer.Said.Count);
    }

    [Fact]
    public void APartyMembersHitPlaysTheAllyCuePlacedByTheirSlot()
    {
        var lines = Lines();

        Action(lines, Ally(2, -30, 400));

        Assert.Equal((Cue.AllyHit, HitLines.Pan(2, HitLines.PartySlots), null, 1), Assert.Single(played));
    }

    [Fact]
    public void ALineWithSeveralTargetsPlaysOneSoundPerTargetSpacedFromLeftToRight()
    {
        var lines = Lines();
        lines.Enemies(Package, [0xa0, 0xb0]);

        Action(lines, Enemy(0xb0, -60, 500), Enemy(0xa0, -50, 500));

        Assert.Equal([HitLines.Pan(0, 2)], played.Select(cue => cue.Pan));
        time.Advance(ActionLineCues.SpacingMilliseconds - 1);
        Assert.Single(played);
        time.Advance(1);
        Assert.Equal([HitLines.Pan(0, 2), HitLines.Pan(1, 2)], played.Select(cue => cue.Pan));
    }

    [Fact]
    public void AnAllEnemyAttackIsCappedAtTheFirstMiddleAndLastTarget()
    {
        var lines = Lines();
        lines.Enemies(Package, [0xa0, 0xb0, 0xc0, 0xd0, 0xe0]);

        Action(lines, Enemy(0xa0, -10, 500), Enemy(0xb0, -10, 500), Enemy(0xc0, -10, 500), Enemy(0xd0, -10, 500),
            Enemy(0xe0, -10, 500));
        time.Advance(10 * ActionLineCues.SpacingMilliseconds);

        Assert.Equal(ActionLineCues.MostCues, played.Count);
        Assert.Equal([HitLines.Pan(0, 5), HitLines.Pan(2, 5), HitLines.Pan(4, 5)], played.Select(cue => cue.Pan));
    }

    [Fact]
    public void WithoutTheEnemyListEachEnemyIsPlacedAmongAllTheActionHit()
    {
        // The list is off by default, so the enemies are known only as they're hit: placed as the line is said.
        var lines = Lines(list: false);

        Action(lines, Enemy(0xa0, -10, 500), Enemy(0xb0, -10, 500), Enemy(0xc0, -10, 500));
        time.Advance(10 * ActionLineCues.SpacingMilliseconds);

        Assert.Equal([HitLines.Pan(0, 3), HitLines.Pan(1, 3), HitLines.Pan(2, 3)], played.Select(cue => cue.Pan));
    }

    [Fact]
    public void AHealIsNoHitSoNoSoundPlays()
    {
        var lines = Lines();

        Action(lines, Ally(0, 40, 300));
        Action(lines, Ally(0, 50, 350), Ally(1, 50, 350));
        time.Advance(10 * ActionLineCues.SpacingMilliseconds);

        Assert.Empty(played);
        Assert.Equal(4, announcer.Said.Count); // Two actions, each its name and its line.
    }

    [Fact]
    public void TheNextLineDropsTheLastLinesSoundsStillWaiting()
    {
        var lines = Lines();
        lines.Enemies(Package, [0xa0, 0xb0, 0xc0]);

        Action(lines, Enemy(0xa0, -10, 500), Enemy(0xb0, -10, 500), Enemy(0xc0, -10, 500));
        Action(lines, Enemy(0xc0, -20, 480));
        time.Advance(10 * ActionLineCues.SpacingMilliseconds);

        Assert.Equal([HitLines.Pan(0, 3), HitLines.Pan(2, 3)], played.Select(cue => cue.Pan));
    }

    [Fact]
    public void TheBattleWinningHitPlaysItsSoundAtOnce()
    {
        // #1668, #1673: the line comes at the killing blow, and its sound with it.
        var lines = Lines();
        lines.Enemies(Package, [0xa0]);
        lines.ActionStarted();
        lines.Actions.Named("Slash");

        lines.Observe(Enemy(0xa0, -600, 0));

        Assert.Equal((Cue.EnemyHit, 0, null, 1), Assert.Single(played));
        Assert.Equal(2, announcer.Said.Count);
    }

    [Fact]
    public void WithTheHitsOffNoSoundPlays()
    {
        var settings = new SettingsReloader(new SilentAnnouncer(), SettingCatalogue.From([BattleFeature.BattleHits], []),
            _ => { });
        settings.Load("""{ "speech": { "battleHits": false } }""");
        var outputs = new FeatureOutputs(settings, new SilentAnnouncer(), new SilentAnnouncer(), new Recording(this));
        var lines = Lines(new PlacedHitCue(outputs.For(BattleFeature.BattleHits).Cues).Play);

        Action(lines, Ally(0, -30, 400), Ally(1, -30, 400));
        time.Advance(10 * ActionLineCues.SpacingMilliseconds);

        Assert.Empty(played);
    }

    [Fact]
    public void InSoundSetThreeWithSampledSoundsTheRecordedHitPlays()
    {
        var settings = ModSettings.Parse(
            """{ "limits": { "field": { "soundSet": 3 } } }""", SettingCatalogue.Of<SampledSoundSetting>(), _ => { })
            .WithTesting(true);
        var bank = SoundBank.Load(Sounds(), problem => throw new InvalidOperationException(problem),
            SampledSounds.BattleFiles);
        var lines = Lines(new PlacedHitCue(
            new Recording(this), cue => SampledSounds.For(cue, bank, SampledSounds.On(settings))).Play);
        lines.Enemies(Package, [0xa0]);

        Action(lines, Enemy(0xa0, -45, 500));

        Assert.Equal("sampled-enemy-hit.wav", Assert.Single(played).Sample);
    }

    // The shipped sounds, from the repository's data folder.
    private static string Sounds()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var sounds = Path.Combine(folder.FullName, "data", "sounds");
            if (Directory.Exists(sounds))
            {
                return sounds;
            }
        }
        throw new DirectoryNotFoundException("data/sounds");
    }

    private sealed class Recording(ActionLineHitSoundTests test) : ICuePlayer
    {
        public void Play(Cue cue) => Play(cue, 0);

        public void Play(Cue cue, double pan) => Play(cue, pan, headShadow: false, sample: null);

        public void Play(Cue cue, double pan, bool headShadow, CueSample? sample) =>
            test.played.Add((cue, pan, sample?.Name, test.announcer.Said.Count));

        public void Hold(ToneChannel channel, HeldTone tone)
        {
        }

        public void Silence(ToneChannel channel)
        {
        }
    }
}
