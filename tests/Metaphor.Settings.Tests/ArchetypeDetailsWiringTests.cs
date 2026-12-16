using Metaphor.Composition;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>An archetype's one-tab details and the Akademeia's archetype change (#1973), composed as the mod composes
/// them: each testing setting turns its screen on, and off it stays as it was. Made-up text; the serials are build
/// 548ddc95's.</summary>
[Trait("Category", "Unit")]
public sealed class ArchetypeDetailsWiringTests
{
    private const int System = 1142;
    private const int Skill = 6749;
    internal const int Archetype = 1085;
    private const int F3 = 0x72;

    private readonly RecordingAnnouncer announcer = new();

    private ComposedMod Compose(string setting, IUnitArchetypes? archetypes = null)
    {
        // The menu-keys tip is heard already: saying it writes the settings file, which these tests have none of.
        var composed = ModCompositionTests.Compose(
            announcer, settingsFile: "{ \"tipsHeard\": [\"menu-keys\"], \"speech\": { " + setting + " } }", archetypes: archetypes);
        Compiled(composed, MessageSerials.ClassNames, 60, (Archetype - 1082, "ClassName_02_01", "Conjurer"));
        Compiled(composed, MessageSerials.SkillNames, 1086, (0, "SkillName_0", "Spark"));
        Compiled(composed, "message/system/System_Message.msg", 790, (1908 - System, "System_Class_Detail", "Study"),
            (1468 - System, "MainMenu_Equip_15", "Gear swapped!"),
            (1344 - System, "System_Academy_24", "Studied"));
        Compiled(composed, MessageSerials.SkillDescriptions, 1052, (0, "SkillText_0", "A small spark."));
        composed.Screens.MenusRead(open: true);
        return composed;
    }

    // A file with the pinned range's count, or the serials keep none of it, with the labels at their places.
    internal static void Compiled(
        ComposedMod composed, string file, int count, params (int At, string Label, string Text)[] known)
    {
        var entries = Enumerable.Range(0, count).Select(at =>
            known.FirstOrDefault(entry => entry.At == at) is { Label: { } label } found
                ? $"//--------\n@{label}\n{{\n{found.Text}\n}}"
                : $"//--------\n@Made_{at}\n{{\nMade {at}.\n}}");
        composed.Events.Compiled(new MessageFileCompiled("EN/" + file, 1, string.Join("\n\n", entries)));
    }

    private static void Cursor(ComposedMod composed, long rva, string? screenClass, int count) =>
        composed.Cursors.Handled(new CursorInput(0xa0, rva, 0x1, Result: 1, Top: 0, Row: 0, Flags: 0x66, screenClass,
            count));

    private bool SaysDetails(string setting)
    {
        var composed = Compose(setting);
        composed.Events.Resolved(new SerialResolved(1908, 8));
        composed.Events.Resolved(new SerialResolved(Skill, 9));
        composed.Events.Resolved(new SerialResolved(Archetype, 9));
        Cursor(composed, 0x22045e8, screenClass: null, count: 5);
        return announcer.Said.Any(said =>
            said.Text.StartsWith("Archetype details, Conjurer", StringComparison.Ordinal)
                && said.Text.EndsWith("Spark, 1 of 5", StringComparison.Ordinal));
    }

    private bool SaysChange(string setting)
    {
        var composed = Compose(setting);
        composed.Events.Resolved(new SerialResolved(Archetype, 9));
        composed.Events.Resolved(new SerialResolved(1468, 8));
        Cursor(composed, 0x100, ArchetypeChangeFocus.Screen.ScreenClass, count: 2);
        return announcer.Said.Any(said => said.Text == "Gear swapped! Conjurer");
    }

    [Theory]
    [InlineData("\"archetypeDetails\": true", true)]
    [InlineData("\"archetypeDetails\": false", false)]
    public void TheOneTabDetailsSpeakWhileTheirSettingIsOn(string setting, bool said) =>
        Assert.Equal(said, SaysDetails(setting));

    [Theory]
    [InlineData("\"archetypeChange\": true", true)]
    [InlineData("\"archetypeChange\": false", false)]
    public void TheArchetypeChangeSpeaksWhileItsSettingIsOn(string setting, bool said) =>
        Assert.Equal(said, SaysChange(setting));

    // Back on the tree, which has no cursor, the details view is still the last screen told, its cursor quiet: the
    // details key is the tree's again, not the view's last skill's and not the game's.
    [Fact]
    public void TheDetailsKeyIsTheTreesAgainOnceTheDetailsClose()
    {
        var composed = Compose("\"archetypeDetails\": true");
        Cursor(composed, 0x100, ArchetypeTreeFocus.CharacterPick.ScreenClass, count: 1);
        composed.Events.Resolved(new SerialResolved(1908, 8));
        composed.Events.Resolved(new SerialResolved(Skill + 1086, 7));
        composed.Events.Resolved(new SerialResolved(Skill, 9));
        composed.Events.Resolved(new SerialResolved(Archetype, 9));
        Cursor(composed, 0x22045e8, screenClass: null, count: 5);
        Thread.Sleep((int)CursorEvents.QuietMilliseconds + 50);
        composed.Events.Resolved(new SerialResolved(Archetype, ArchetypeTreeFocus.NodeFlags));
        composed.Events.Resolved(new SerialResolved(1344, 6));

        foreach (var controls in composed.Context.Controls)
        {
            controls.Keys([F3]);
            controls.Keys([]);
        }

        Assert.Equal("Studied", announcer.Said[^1].Text);
    }

    // #1995 by ear, 2026-12-15: the tree opened from a talk, with no pick and no cursor before it, so the details key
    // had no screen to answer for and its presses went to the game, until a details view had been opened.
    [Fact]
    public void TheDetailsKeySpeaksOnTheArchetypeATreeOpensOnWithNoScreenBeforeIt()
    {
        var composed = Compose("\"archetypeTree\": true");
        composed.Ports.ArchetypeTreeList!.Frame(new TreeView());
        composed.Events.Resolved(new SerialResolved(Archetype, ArchetypeTreeFocus.NodeFlags));
        composed.Events.Resolved(new SerialResolved(1344, 6));

        var handed = 0x0004;
        foreach (var controls in composed.Context.Controls)
        {
            handed = controls.Pad(0, handed, made: true);
        }

        Assert.Equal("Studied", announcer.Said[^1].Text);
        Assert.Equal(0, handed);
    }

    // #1995: the rank is the shown character's own, from their unit.
    [Fact]
    public void TheTreeSaysTheRankTheShownCharacterHasEarned()
    {
        var composed = Compose("\"archetypeTree\": true", new SecondUnitHasTheArchetype());
        composed.Ports.ArchetypeTreeList!.Frame(new TreeView());
        composed.Events.Resolved(new SerialResolved(Archetype, ArchetypeTreeFocus.NodeFlags));

        Assert.Equal("Conjurer, rank 12", announcer.Said[^1].Text);
    }

    internal sealed class SecondUnitHasTheArchetype : IUnitArchetypes
    {
        public int LastUnit => 2;

        public byte[]? Read(int unit)
        {
            var bytes = new byte[ArchetypeRank.Length];
            if (unit == 2)
            {
                var slot = LearnClassCall.SlotsOffset - ArchetypeRank.Offset;
                bytes[slot] = 1;
                bytes[slot + LearnClassCall.SlotClassOffset] = Archetype - 1081;
                bytes[slot + ArchetypeRank.RankOffset] = 12;
            }
            return bytes;
        }
    }

    // #1996 by ear, 2026-12-15: LB switched character as it went down, before the D-pad made the jump's chord. On the
    // tree it is kept from the game, and let go alone it switches then; in another menu it reaches the game at once.
    [Fact]
    public void TheTreesJumpChordNeverHandsTheGameItsShoulder()
    {
        const int lb = ShoulderTaps.LeftShoulder;
        const int down = 0x0040;
        var composed = Compose("\"archetypeTree\": true, \"archetypeTreeList\": true");
        var context = composed.Context;
        var taps = new ShoulderTaps(
            context.ShoulderHolds, () => 0, () => ShoulderTapLimits.Default,
            ShoulderTaps.MenuOpen(composed.Screens, composed.Cursors), context.MenuShoulderHolds);
        int[] Handed(params int[] reads) => [.. reads.Select(read => taps.Pad(0, read, read, made: true))];

        Assert.Equal([lb, 0], Handed(lb, 0));
        composed.Ports.ArchetypeTreeList!.Frame(new TreeView());

        Assert.Equal([0, 0, 0, 0], Handed(lb, lb | down, lb, 0));
        Assert.Equal([0, lb], Handed(lb, 0));
    }

    internal sealed class TreeView : IArchetypeTreeView
    {
        public bool TakesInput => true;

        public string InputNote => "takes input";

        public int? Focused => 4;

        public int? Character => 2;

        public IReadOnlyList<ArchetypeTreeNode> Nodes => [new(4, 0)];

        public bool MoveTo(int id) => true;

        public (float X, float Y)? Position(int id) => null;

        public int? StudyCost(int id) => null;

        public IReadOnlyList<int>? Unnamed => null;

        public ArchetypeUnlock? Unlock => null;
    }
}
