using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Recording;
using Metaphor.Core.Settings;
using Metaphor.Replay;

namespace Metaphor.Settings.Tests;

/// <summary>A read added after a recording was made (#2309): #2303 gave Auto Battle's start the party's tactic
/// (<c>BattleParty.Tactic</c>), so an F8 file made before it, crossing a start, has none of that read. Its unread
/// value is taken, as #2100 does for a member added to a recorded type, so the line is said without the tactic.</summary>
[Trait("Category", "Unit")]
public sealed class NewerReadTests
{
    private const string Tactic = "BattleParty.Tactic";

    // The build that made the older recording; the replay's own is this build's.
    private const string Older = "09535df5fb515f89d2e0bcae7fce1d1772b46abb";

    // The whole tool: the older file's start is said as it was, the read named, and the check not proven.
    [Fact]
    public void AnAutoBattleStartRecordedBeforeTheTacticWasReadIsStillSaid()
    {
        var options = new ReplayOptions();
        var recording = AutoBattleStarts(options, Older);
        Assert.Contains(recording, entry => entry.Name == Tactic);
        var older = recording.Where(entry => entry.Name != Tactic).ToList();

        var result = Replayer.Run(older, options);

        Assert.Equal(["Auto battle on"], result.Recorded);
        Assert.Equal(result.Recorded, result.Said);
        Assert.DoesNotContain(result.Unmatched!, read => read.Read.StartsWith(Tactic, StringComparison.Ordinal));
        Assert.Contains($"the read {Tactic}, never made in the recording", result.Filled!.Select(filled => filled.Member));
        Assert.Empty(result.Faults!);
        Assert.False(DeterminismReport.Of(result).Passed);
    }

    [Fact]
    public void ARecordingWithTheReadReplaysItAndFillsNothingIn()
    {
        var options = new ReplayOptions();

        var result = Replayer.Run(AutoBattleStarts(options, Older), options);

        Assert.Equal(result.Recorded, result.Said);
        Assert.DoesNotContain(result.Filled ?? [], filled => filled.Member.Contains(Tactic, StringComparison.Ordinal));
    }

    // Strict on its own build (#1983): a read the live run never made is drift there, so it is a gap, never unread.
    [Fact]
    public void ARecordingOfThisBuildLackingTheReadIsStillAGap()
    {
        var options = new ReplayOptions { Build = Older };
        var older = AutoBattleStarts(options, Older).Where(entry => entry.Name != Tactic).ToList();

        var result = Replayer.Run(older, options);

        Assert.Contains(result.Unmatched!, read => read.Read == Tactic);
        Assert.DoesNotContain(result.Filled ?? [], filled => filled.Member.Contains(Tactic, StringComparison.Ordinal));
        Assert.False(DeterminismReport.Of(result).Passed);
    }

    // As one with no mod header, as a test's recordings are.
    [Fact]
    public void ARecordingThatNamesNoBuildIsHeldToEveryRead()
    {
        var options = new ReplayOptions();
        var older = AutoBattleStarts(options, made: null).Where(entry => entry.Name != Tactic).ToList();

        var result = Replayer.Run(older, options);

        Assert.Contains(result.Unmatched!, read => read.Read == Tactic);
    }

    // Drift on the same build: a read the recording holds, asked where it has no value, is still a gap.
    [Fact]
    public void AReadTheRecordingHoldsElsewhereStillThrows()
    {
        var boundary = new ReplayBoundary { Recorded = new HashSet<string>(StringComparer.Ordinal) { Tactic } };

        Assert.Throws<UnrecordedReadException>(() => boundary.Read<int?>(Tactic, null, () => 1));
        Assert.Equal([Tactic], boundary.TakeMissing());
        Assert.Empty(boundary.TakeFilled());
    }

    // Zero is a value, not an unread one: a newer read with no null is never made up.
    [Fact]
    public void ANewerReadWithNoUnreadValueStillThrows()
    {
        var boundary = new ReplayBoundary { Recorded = new HashSet<string>(StringComparer.Ordinal) };

        Assert.Throws<UnrecordedReadException>(() => boundary.Read<int>("Battle.Newer", null, () => 1));
        Assert.Equal(["Battle.Newer"], boundary.TakeMissing());
    }

    [Fact]
    public void ANewerNullableReadIsTakenAsUnreadAndNamed()
    {
        var boundary = new ReplayBoundary { Recorded = new HashSet<string>(StringComparer.Ordinal) };

        Assert.Null(boundary.Read<int?>(Tactic, null, () => 1));
        Assert.Empty(boundary.TakeMissing());
        Assert.Equal([$"the read {Tactic}, never made in the recording"], boundary.TakeFilled());
    }

    // Auto Battle starting in a battle, as dev mode records it with the line on.
    private static List<RecordEntry> AutoBattleStarts(ReplayOptions options, string? made)
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        if (made is not null)
        {
            recorder.Note(RecordKind.Header, "mod", made);
        }
        var stoppable = new StoppableAnnouncer(new RecordedAnnouncer(new SilentAnnouncer(), recorder), () => { });
        var modules = options.Modules();
        var settings = new SettingsReloader(stoppable, SettingCatalogue.From(modules), _ => { })
        {
            Applied = (how, text) => recorder.Note(RecordKind.Settings, how, text),
        };
        settings.Load("""{"speech":{"battleAutoBattle":true}}""");
        var composed = ModComposition.Compose(
            modules, FakeReads.Make(party: new Tactician()) with { Clock = () => 1000 }, stoppable,
            new SilentCuePlayer(), settings, report: null, log: null, modFolder: options.ModFolder, recorder: recorder);
        composed.Ports.BattleRounds!.Round(0x5000, new BattleRound(0, 2, false));
        composed.Ports.BattleRounds!.Round(0x5000, new BattleRound(0, 2, true));
        return [.. recorder.Snapshot()];
    }

    private sealed class Tactician : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members() => [];

        public int? Tactic() => 1;
    }
}
