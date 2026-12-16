using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The follower rank-up splash (#199): the batch of fetches it opens with, as the 2026-12-08 log shows it
/// (docs/findings/follower-rank-up-splash-fetches-logged.md), says the bond, the follower and rank, then each ability
/// and its description, and the repeat binding says it again. Made-up text and serials; the labels are the game's.
/// </summary>
[Trait("Category", "Unit")]
public sealed class FollowerRankUpNoticeTests
{
    private const int NameFirst = 100;
    private const int AbilityFirst = 2000;
    private const int TextFirst = 3000;
    private const int More = NameFirst;
    private const int Gallica = NameFirst + 1;

    private static readonly (string Label, string Text)[] Names =
        [("CharaName_FO12_Mor", "Mira"), ("CharaName_PC11_Gallica", "Fairy")];

    private static readonly (string Label, string Text)[] Abilities =
    [
        ("Abilityname_15_01_01", "<FOLLOWER_ICON>Seer Path"),
        ("Abilityname_15_01_02", "<FOLLOWER_ICON>Keen Pupil"),
        ("Abilityname_15_03_01", "<FOLLOWER_ICON>Third Gift"),
        ("Abilityname_01_01_01", "<FOLLOWER_ICON>Fairy Path"),
    ];

    private static readonly (string Label, string Text)[] Texts =
    [
        ("Abilitytext_15_01_01", "Study a new path."),
        ("Abilitytext_15_01_02", "Change paths at school"),
        ("Abilitytext_15_03_01", "A third gift."),
        ("Abilitytext_01_01_01", "Study the fairy path."),
    ];

    private readonly RecordingAnnouncer announcer = new();
    private readonly FocusedRowMemory row = new();
    private readonly MessageEvents messages = new();
    private readonly FakeClock time = new();
    private bool on = true;
    private long now = 90_000;

    public FollowerRankUpNoticeTests()
    {
        var serials = new MessageSerials([
            new SerialRange(MessageSerials.CharacterNames, NameFirst, Names.Length),
            new SerialRange(MessageSerials.AbilityNames, AbilityFirst, Abilities.Length),
            new SerialRange(MessageSerials.AbilityDescriptions, TextFirst, Texts.Length),
        ]);
        // Through the menus' speech tap, as MenusModule wires it, so the repeat binding can say it again.
        var notice = new FollowerRankUpNotice(
            serials, row.Tap(announcer), new TextCleaner(TextCleanerRules.None), () => now, time, () => on);
        messages.ObserveFiles(serials);
        messages.ObserveSerials(notice);
        messages.Compiled(new MessageFileCompiled("EN/" + MessageSerials.CharacterNames, 1, File(Names)));
        messages.Compiled(new MessageFileCompiled("EN/" + MessageSerials.AbilityNames, 19, File(Abilities)));
        messages.Compiled(new MessageFileCompiled("EN/" + MessageSerials.AbilityDescriptions, 20, File(Texts)));
    }

    private static string File((string Label, string Text)[] entries) =>
        string.Join("\n\n", entries.Select(entry => $"//--------\n@{entry.Label}\n{{\n{entry.Text}\n<WAIT>\n}}"));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    private void Settle() => time.Advance(TimeSpan.FromMilliseconds(FollowerRankUpNotice.SettleMilliseconds));

    private void Fetched(int flags, params int[] fetched)
    {
        foreach (var serial in fetched)
        {
            messages.Resolved(new SerialResolved(serial, flags));
        }
    }

    // The splash's batch in the 2026-12-08 log's order, all in one millisecond: the follower's name, then each ability's
    // name and description.
    private void Splash(int name, params int[] abilities)
    {
        Fetched(FollowerRankUpNotice.NameFlags, name);
        foreach (var ability in abilities)
        {
            Fetched(FollowerRankUpNotice.AbilityNameFlags, AbilityFirst + ability);
            Fetched(FollowerRankUpNotice.AbilityTextFlags, TextFirst + ability);
        }
        Settle();
    }

    [Fact]
    public void TheSplashSaysTheBondTheFollowerAndRankThenEachAbilityWithItsDescription()
    {
        Splash(More, 0, 1);

        Assert.Equal(
            "New bond. Mira, rank 1. New ability. Seer Path. Study a new path. Keen Pupil. Change paths at school.",
            announcer.Said[^1].Text);
        Assert.True(announcer.Said[^1].Interrupt);
    }

    [Fact]
    public void TheBatchIsSaidOnceWholeNotStartedAndCutByTheLongerLine()
    {
        // #2019: the name's line and the whole line came 1 to 5 ms apart, and the first started before it was cut.
        Splash(More, 0, 1);

        Assert.Equal(
            ["New bond. Mira, rank 1. New ability. Seer Path. Study a new path. Keen Pupil. Change paths at school."],
            Said());
    }

    [Fact]
    public void NothingIsSaidUntilTheBatchHasSettled()
    {
        Fetched(FollowerRankUpNotice.NameFlags, More);
        Fetched(FollowerRankUpNotice.AbilityNameFlags, AbilityFirst);
        time.Advance(TimeSpan.FromMilliseconds(FollowerRankUpNotice.SettleMilliseconds - 1));
        Assert.Empty(Said());

        Fetched(FollowerRankUpNotice.AbilityTextFlags, TextFirst);
        time.Advance(TimeSpan.FromMilliseconds(FollowerRankUpNotice.SettleMilliseconds - 1));
        Assert.Empty(Said());

        Settle();
        Assert.Equal(["New bond. Mira, rank 1. New ability. Seer Path. Study a new path."], Said());
    }

    // The rank comes from the ability's label; a rank above 1 is a rank-up, not a new bond.
    [Fact]
    public void ALaterRankSaysRankUpAndTheRankFromTheAbilitysLabel()
    {
        Splash(More, 2);

        Assert.Equal("Rank up. Mira, rank 3. New ability. Third Gift. A third gift.", announcer.Said[^1].Text);
    }

    [Fact]
    public void ANameFetchedForAnotherFollowerIsNotSaid()
    {
        Splash(Gallica, 0);

        Assert.Equal("New bond. Rank 1. New ability. Seer Path. Study a new path.", announcer.Said[^1].Text);
    }

    [Fact]
    public void ANameFetchedLongBeforeIsNotSaid()
    {
        Fetched(FollowerRankUpNotice.NameFlags, More);
        now += FollowerRankUpNotice.BatchMilliseconds + 1;
        Fetched(FollowerRankUpNotice.AbilityNameFlags, AbilityFirst);
        Settle();

        Assert.Equal("New bond. Rank 1. New ability. Seer Path.", announcer.Said[^1].Text);
    }

    [Fact]
    public void ALaterSplashStartsAfreshAndAnotherFollowersAbilityDoesToo()
    {
        Splash(More, 0);
        now += 60_000;
        Splash(Gallica, 3);

        Assert.Equal("New bond. Fairy, rank 1. New ability. Fairy Path. Study the fairy path.", announcer.Said[^1].Text);
    }

    [Fact]
    public void ADescriptionWithNoAbilityBeforeItSaysNothing()
    {
        Fetched(FollowerRankUpNotice.AbilityTextFlags, TextFirst);

        Assert.Empty(Said());
    }

    [Theory]
    [InlineData(8)]
    [InlineData(10)]
    public void AbilitiesFetchedWithOtherFlagsSayNothing(int flags)
    {
        Fetched(FollowerRankUpNotice.NameFlags, More);
        Fetched(flags, AbilityFirst);
        Fetched(FollowerRankUpNotice.AbilityTextFlags, TextFirst);

        Assert.Empty(Said());
    }

    [Fact]
    public void ADescriptionFetchedWithOtherFlagsAddsNothing()
    {
        Fetched(FollowerRankUpNotice.NameFlags, More);
        Fetched(FollowerRankUpNotice.AbilityNameFlags, AbilityFirst);
        Fetched(FollowerRankUpNotice.AbilityNameFlags, TextFirst);
        Settle();

        Assert.Equal(["New bond. Mira, rank 1. New ability. Seer Path."], Said());
    }

    [Fact]
    public void OffItSaysNothing()
    {
        on = false;

        Splash(More, 0, 1);

        Assert.Empty(Said());
    }

    [Fact]
    public void TurnedOffBeforeItSettlesItSaysNothing()
    {
        Fetched(FollowerRankUpNotice.NameFlags, More);
        Fetched(FollowerRankUpNotice.AbilityNameFlags, AbilityFirst);
        on = false;

        Settle();

        Assert.Empty(Said());
    }

    [Fact]
    public void TheRepeatBindingSaysTheWholeSplashAgain()
    {
        Splash(More, 0, 1);

        Assert.Equal(
            "New bond. Mira, rank 1. New ability. Seer Path. Study a new path. Keen Pupil. Change paths at school.",
            row.Said);
    }
}
