using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Composition;
using Metaphor.Core.Messages;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>The follower rank-up splash (#199), composed as the mod composes it: the menus module hears the serial
/// fetches, the splash is on by default, and the repeat binding says it again. Fails if its wiring is removed. The
/// serials and positions are build 548ddc95's (docs/findings/follower-rank-up-splash-fetches-logged.md); the text is
/// made up.</summary>
[Trait("Category", "Unit")]
public sealed class FollowerRankUpWiringTests
{
    private const int X = 0x8000;
    private const int MoreName = 57;
    private const int SeekerName = 9050;
    private const int SeekerText = 9229;

    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();

    // The menu-keys tip is heard already: saying it writes the settings file, which these tests have none of.
    private (ComposedMod Composed, InputFrame Frame) Compose(string speech)
    {
        var composed = ModCompositionTests.Compose(
            announcer, timers: time, settingsFile: "{ \"tipsHeard\": [\"menu-keys\"], \"speech\": { " + speech + " } }");
        Compiled(composed, MessageSerials.CharacterNames, 122, MoreName, "CharaName_FO12_Mor", "Mira");
        Compiled(composed, MessageSerials.AbilityNames, 180, SeekerName - 8887, "Abilityname_15_01_01",
            "<FOLLOWER_ICON>Seer Path");
        Compiled(composed, MessageSerials.AbilityDescriptions, 175, SeekerText - 9067, "Abilitytext_15_01_01",
            "Study a new path.");
        return (composed, new InputFrame(new Game(), composed.Screens, [.. composed.Context.Controls], null, null, null));
    }

    // A file with the pinned range's count, or the serials keep none of it, with the one label at its place.
    private static void Compiled(ComposedMod composed, string file, int count, int position, string label, string text)
    {
        var entries = Enumerable.Range(0, count).Select(at => at == position
            ? $"//--------\n@{label}\n{{\n{text}\n}}"
            : $"//--------\n@Made_{at}\n{{\nMade {at}.\n}}");
        composed.Events.Compiled(new MessageFileCompiled("EN/" + file, 1, string.Join("\n\n", entries)));
    }

    private static void Splash(ComposedMod composed)
    {
        composed.Events.Resolved(new SerialResolved(MoreName, FollowerRankUpNotice.NameFlags));
        composed.Events.Resolved(new SerialResolved(SeekerName, FollowerRankUpNotice.AbilityNameFlags));
        composed.Events.Resolved(new SerialResolved(SeekerText, FollowerRankUpNotice.AbilityTextFlags));
    }

    [Fact]
    public void TheSplashIsSaidByDefaultAndXSaysItAgain()
    {
        var (composed, frame) = Compose("\"repeatRow\": true");

        Splash(composed);
        time.Advance(FollowerRankUpNotice.SettleMilliseconds);

        const string Line = "New bond. Mira, rank 1. New ability. Seer Path. Study a new path.";
        Assert.Equal(Line, announcer.Said[^1].Text);
        var before = announcer.Said.Count;

        frame.Pad(0, X, made: true);
        frame.Pad(0, 0, made: true);

        Assert.Equal(before + 1, announcer.Said.Count);
        Assert.Equal(Line, announcer.Said[^1].Text);
    }

    [Fact]
    public void OffTheSplashSaysNothing()
    {
        var (composed, _) = Compose("\"followerRankUp\": false");
        var before = announcer.Said.Count;

        Splash(composed);
        time.Advance(FollowerRankUpNotice.SettleMilliseconds);

        Assert.Equal(before, announcer.Said.Count);
    }

    private sealed class Game : IGameInputState
    {
        public long? DialogueWindow() => null;

        public bool MenusOpen() => false;
    }
}
