using System.Buffers.Binary;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>What an archetype's details say of its rank and affinities (#1973), each left out when unknown. Made-up
/// units, ranks and tables.</summary>
[Trait("Category", "Unit")]
public sealed class ArchetypeDetailsFactsTests
{
    private const int ClassFirst = 10;

    private static string? Of(int serial, string? member, bool tables = true, bool units = true) =>
        new ArchetypeDetailsFacts(
            new MessageSerials([new SerialRange(MessageSerials.ClassNames, ClassFirst, 5)]),
            new Tables(tables),
            units ? new Units() : null,
            unit => unit switch { 1 => "Will", 2 => "Ann", _ => null }).Of(serial, member);

    private static string? Profile(int serial, string? file = null)
    {
        var library = new MessageLibrary();
        library.Compiled(file ?? string.Join("\n\n", Entry("ClassProfile_01", "Seeker plays so."),
            Entry("ClassProfile_02", "Magic Seeker plays so."), Entry("ClassProfile_03", "ClassProfile_03"),
            Entry("ClassProfile_04", "@ClassProfile_04")));
        return new ArchetypeDetailsFacts(
            new MessageSerials([new SerialRange(MessageSerials.ClassNames, ClassFirst, 5)]), new Tables(true), null,
            _ => null, library, new TextCleaner(TextCleanerRules.None)).Profile(serial);
    }

    private static string Entry(string label, string text) => $"//--------\n@{label}\n{{\n{text}\n<WAIT>\n}}";

    // #2027: message n of the profile file is the archetype at ClassName position n from 1.
    [Fact]
    public void TheParagraphIsTheProfileMessageAtTheArchetypesPosition()
    {
        Assert.Equal("Seeker plays so.", Profile(ClassFirst));
        Assert.Equal("Magic Seeker plays so.", Profile(ClassFirst + 1));
    }

    [Fact]
    public void AnUnusedPositionOrAnUnknownArchetypeAddsNothing()
    {
        Assert.Null(Profile(ClassFirst + 2));
        Assert.Null(Profile(ClassFirst + 3));
        Assert.Null(Profile(ClassFirst + 4));
        Assert.Null(Profile(ClassFirst + 9));
        Assert.Null(Profile(0));
    }

    [Fact]
    public void WithoutALibraryTheParagraphIsNothing() =>
        Assert.Null(new ArchetypeDetailsFacts(
            new MessageSerials([new SerialRange(MessageSerials.ClassNames, ClassFirst, 5)]), new Tables(true), null,
            _ => null).Profile(ClassFirst));

    [Fact]
    public void AMembersArchetypeSaysTheirRankThenItsAffinities() =>
        Assert.Equal("Rank 4, weak to Fire", Of(ClassFirst + 1, "Ann"));

    [Fact]
    public void TheProtagonistsIsUnitOnes() => Assert.Equal("Rank 1, weak to Fire", Of(ClassFirst + 1, null));

    [Fact]
    public void AnArchetypeNotHeldSaysItsAffinitiesAlone() =>
        Assert.Equal("Weak to Fire", Of(ClassFirst + 2, "Ann"));

    [Fact]
    public void WithNoTablesYetTheRankIsSaidAlone() =>
        Assert.Equal("Rank 4", Of(ClassFirst + 1, "Ann", tables: false));

    [Fact]
    public void NothingKnownSaysNothing()
    {
        Assert.Null(Of(ClassFirst + 1, "Ann", tables: false, units: false));
        Assert.Null(Of(ClassFirst + 5, "Ann"));
        Assert.Equal("Weak to Fire", Of(ClassFirst + 1, "Nobody"));
    }

    // Unit n holds class 2 at rank 1 (unit 1) or 4 (unit 2).
    private sealed class Units : IUnitArchetypes
    {
        public int LastUnit => 3;

        public byte[]? Read(int unit)
        {
            var bytes = new byte[ArchetypeRank.Length];
            var slot = bytes.AsSpan(LearnClassCall.SlotsOffset - ArchetypeRank.Offset);
            slot[0] = 1;
            BinaryPrimitives.WriteInt32LittleEndian(slot[LearnClassCall.SlotClassOffset..], 2);
            slot[ArchetypeRank.RankOffset] = (byte)(unit == 1 ? 1 : 4);
            return bytes;
        }
    }

    private sealed class Tables(bool read) : IArchetypeTables
    {
        public IReadOnlyList<AffinityEntry>? Affinities(int classId)
        {
            if (!read)
            {
                return null;
            }
            var row = new AffinityEntry[19];
            row[(int)AffinityElement.Fire] = new AffinityEntry(150, AffinityFlags.Weak);
            return row;
        }

        public int? NeededRank(int classId, int prerequisite) => null;

        public IReadOnlyList<ArchetypePrerequisite> Prerequisites(int classId) => [];

        public int? StudyCost(int classId) => null;
    }
}
