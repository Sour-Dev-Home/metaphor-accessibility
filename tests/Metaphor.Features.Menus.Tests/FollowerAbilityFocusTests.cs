using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>A follower's ability list (#1917): row k is the follower's k-th ability name in rank and number order, with
/// its rank and "locked" below it; and the Akademeia's menu, headed. Hook events in, announcements out; made-up file
/// text and serials only.</summary>
[Trait("Category", "Unit")]
public sealed class FollowerAbilityFocusTests
{
    private const int Settle = 0x1;
    private const int AbilityFirst = 500;
    private const int Follower = 7;

    // Not in rank order in the file, and another follower's between, as a file need not keep them sorted.
    private static readonly (string Label, string Text)[] Abilities =
    [
        ("Abilityname_07_03_01", "<FOLLOWER_ICON>Kind Words"),
        ("Abilityname_07_01_01", "<FOLLOWER_ICON>First Light"),
        ("Abilityname_12_01_01", "<FOLLOWER_ICON>Other Gift"),
        ("Abilityname_07_01_02", "<FOLLOWER_ICON>Quick Step"),
    ];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors;
    private readonly FakeRanks ranks = new();
    private long now = 50_000;

    public FollowerAbilityFocusTests()
    {
        cursors = new CursorEvents(() => now);
        var serials = new MessageSerials([new SerialRange(MessageSerials.AbilityNames, AbilityFirst, Abilities.Length)]);
        var screens = new MenuScreens(KnownScreens.All, _ => true);
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        screens.Observe(new FollowerAbilityFocus(serials, announcer, new TextCleaner(TextCleanerRules.None))
        {
            Ranks = ranks,
        });
        screens.Observe(new AkademeiaMenuFocus(announcer));
        screens.Observe(new UnknownScreenFocus(announcer));
        messages.ObserveFiles(serials);
        messages.Compiled(new MessageFileCompiled("EN/message/system/Ability_Message_1.msg", 20,
            string.Join("\n\n", Abilities.Select(ability => $"//--------\n@{ability.Label}\n{{\n{ability.Text}\n<WAIT>\n}}"))));
    }

    private void Cursor(string screenClass, int index, int count, int? follower = null) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Settle, Result: 1, Top: index, Row: 0, Flags: 0x46,
            screenClass, count, Shown: follower));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void EachRowIsTheFollowersAbilityInRankOrderWithItsRankAndLock()
    {
        ranks.Rank = 1;
        Cursor(FollowerAbilityFocus.Screen.ScreenClass, 0, 3, Follower);
        now += 10;
        Cursor(FollowerAbilityFocus.Screen.ScreenClass, 1, 3, Follower);
        now += 10;
        Cursor(FollowerAbilityFocus.Screen.ScreenClass, 2, 3, Follower);

        Assert.Equal(
            ["Abilities, First Light, rank 1, 1 of 3", "Quick Step, rank 1, 2 of 3", "Kind Words, rank 3, locked, 3 of 3"],
            Said());
    }

    [Fact]
    public void ARowPastTheFollowersAbilitiesOrWithNoFollowerIsSaidByPosition()
    {
        Cursor(FollowerAbilityFocus.Screen.ScreenClass, 0, 4);
        now += 10;
        Cursor(FollowerAbilityFocus.Screen.ScreenClass, 3, 4, Follower);

        Assert.Equal(["Abilities, 1 of 4", "4 of 4"], Said());
    }

    [Fact]
    public void WithNoRanksNoRowIsLocked()
    {
        ranks.Rank = null;
        Cursor(FollowerAbilityFocus.Screen.ScreenClass, 2, 3, Follower);

        Assert.Equal(["Abilities, Kind Words, rank 3, 3 of 3"], Said());
    }

    [Fact]
    public void TheAkademeiaMenuIsHeadedThenSaysEachPosition()
    {
        Cursor(AkademeiaMenuFocus.Screen.ScreenClass, 0, 4);
        now += 10;
        Cursor(AkademeiaMenuFocus.Screen.ScreenClass, 1, 4);

        Assert.Equal(["Akademeia, 1 of 4", "2 of 4"], Said());
    }

    private sealed class FakeRanks : IFollowerRanks
    {
        public int? Rank { get; set; }

        public int? RankOf(int follower) => follower == Follower ? Rank : null;
    }
}
