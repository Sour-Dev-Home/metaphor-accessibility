using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Royal Virtues screen (#1917): said whole as the field's scene opens it, once per opening, and kept for
/// the repeat binding. Made-up names, points and thresholds; the labels are the game's.</summary>
[Trait("Category", "Unit")]
public sealed class RoyalVirtuesScreenTests
{
    private static readonly int[] Thresholds = [10, 30, 60, 100];

    private readonly RecordingAnnouncer announcer = new();
    private readonly FocusedRowMemory row = new();
    private readonly FakeVirtues virtues = new();
    private readonly Names names = new();
    private readonly RoyalVirtuesScreen screen;

    public RoyalVirtuesScreenTests()
    {
        // Through the menus' speech tap, as CampScreensWiring wires it, so the repeat binding can say it again.
        screen = new RoyalVirtuesScreen(virtues, names, row.Tap(announcer), new TextCleaner(TextCleanerRules.None));
        virtues.Points = [5, 10, 45, 99, 120];
    }

    private const string WholeLine =
        "Royal Virtues. Grit 1. Lore 2. Calm 3. Tongue 4. Dream 5 max.";

    [Fact]
    public void OpeningTheScreenSaysEachVirtuesRankAndMaxAtTheTop()
    {
        virtues.Open = true;
        screen.Pad(0, 0, made: true);

        var said = Assert.Single(announcer.Said);
        Assert.Equal(WholeLine, said.Text);
        Assert.True(said.Interrupt);
    }

    [Fact]
    public void TheLineIsSaidOncePerOpeningNotOnEveryRead()
    {
        virtues.Open = true;
        screen.Pad(0, 0, made: true);
        screen.Keys([]);
        screen.Pad(0, 0, made: true);
        virtues.Open = false;
        screen.Keys([]);
        virtues.Open = true;
        screen.Keys([]);

        Assert.Equal(2, announcer.Said.Count);
    }

    [Fact]
    public void NothingIsSaidWhileTheScreenIsClosed()
    {
        screen.Pad(0, 0, made: true);
        screen.Keys([]);

        Assert.Empty(announcer.Said);
        Assert.Null(row.Said);
    }

    [Fact]
    public void TheRepeatBindingSaysTheWholeLineAgainWhileTheScreenIsUp()
    {
        virtues.Open = true;
        screen.Pad(0, 0, made: true);

        Assert.Equal(WholeLine, row.Said);
    }

    [Fact]
    public void AVirtueWithoutThresholdsSaysItsPointsAndOneWithoutPointsIsLeftOut()
    {
        virtues.Points = [5, null, 45, 99, 120];
        virtues.MissingThresholds = 2;
        virtues.Open = true;
        screen.Pad(0, 0, made: true);

        Assert.Equal(
            "Royal Virtues. Grit 1. Calm, 45 points. Tongue 4. Dream 5 max.",
            announcer.Said[^1].Text);
    }

    [Fact]
    public void AVirtueWhoseNameIsNotCompiledSaysItsNumber()
    {
        names.Missing = "PcParam_02";
        virtues.Open = true;
        screen.Pad(0, 0, made: true);

        Assert.Contains("virtue 2 2.", announcer.Said[^1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ATagInANameIsNotSpoken()
    {
        names.Tagged = true;
        virtues.Open = true;
        screen.Pad(0, 0, made: true);

        Assert.Equal(WholeLine, announcer.Said[^1].Text);
    }

    private sealed class FakeVirtues : IRoyalVirtues
    {
        public bool Open { get; set; }

        public int?[] Points { get; set; } = [];

        public int? MissingThresholds { get; set; }

        public bool ScreenOpen() => Open;

        int? IRoyalVirtues.Points(int virtue) => virtue < Points.Length ? Points[virtue] : null;

        public int? Threshold(int virtue, int stage) => virtue == MissingThresholds ? null : Thresholds[stage];
    }

    private sealed class Names : IMessageLookup
    {
        private static readonly string[] Shown = ["Grit", "Lore", "Calm", "Tongue", "Dream"];

        public string? Missing { get; set; }

        public bool Tagged { get; set; }

        public GameMessage? Find(string label)
        {
            for (var n = 0; n < Shown.Length; n++)
            {
                if (label == $"PcParam_0{n + 1}" && label != Missing)
                {
                    return new GameMessage(label, null, Shown[n] + (Tagged ? " <WAIT>\n" : "\n"));
                }
            }
            return null;
        }

        public GameMessage? FindByLabelHash(string labelHash) => null;
    }
}
