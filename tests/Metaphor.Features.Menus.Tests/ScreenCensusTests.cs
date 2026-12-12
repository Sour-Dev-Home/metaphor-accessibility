using System.Buffers.Binary;
using System.Text;
using Metaphor.ScreenCensus;

namespace Metaphor.Features.Menus.Tests;

// Issue #1917: the screen census page is checked in as data; these fail when a feature speaks a class the page lacks,
// a row has no status, or a row's status no longer matches the mod; and they pin the tool's type-information reader on
// a planted image.
[Trait("Category", "Unit")]
public sealed class ScreenCensusTests
{
    private static readonly string Root = RepositoryRoot();
    private static readonly string Page = File.ReadAllText(Path.Combine(Root, CensusPage.RelativePath));

    [Fact]
    public void TheCheckedInPageMatchesTheMod() =>
        Assert.Empty(CensusCheck.Problems(Page, ModScreens.Load(Path.Combine(Root, "src"))));

    [Fact]
    public void EveryClassAFeatureSpeaksIsOnThePage()
    {
        var listed = CensusPage.Parse(Page).Rows.Select(r => r.Row?.Class).ToHashSet(StringComparer.Ordinal);
        Assert.All(
            KnownScreens.All.Select(s => s.ScreenClass).Where(c => c.Contains('@', StringComparison.Ordinal)),
            c => Assert.Contains(c, listed));
    }

    // Before CoversScreen these read unhandled: the details views reach the cursor events as details:skills, and the
    // command wheel is said by its key.
    [Theory]
    [InlineData("ResultClassDetail@ope@ui@app", "NewSkillFocus covers it (details:skills)")]
    [InlineData("BTL_ClassChange@ope@ui@app", "NewSkillFocus covers it (details:skills)")]
    [InlineData("BTL_CommandSelectChoice@ope@ui@app", "CommandWheel covers it (the command wheel key)")]
    public void AClassAFeatureCoversReadsVoicedWithTheFeature(string screenClass, string evidence) =>
        Assert.Equal((ScreenStatus.Voiced, evidence), ModScreens.Load(Path.Combine(Root, "src")).Of(screenClass));

    [Fact]
    public void ACoveredClassIsReadFromItsAttribute()
    {
        var covered = ModScreens.Covered([typeof(Covering)]);

        Assert.Equal("Covering covers it (by key)", covered["Planted@ope@ui@app"]);
        Assert.Single(covered);
    }

    [Fact]
    public void AClassAFeatureSpeaksWithNoRowIsAProblem()
    {
        var mod = Mod(voiced: ["New@ope@ui@app", "Old@ope@ui@app"]);
        var page = Render(new CensusRow("Old@ope@ui@app", ScreenStatus.Voiced, "X.Old", "choice, vtable 0x10", null));

        var problem = Assert.Single(CensusCheck.Problems(page, mod));

        Assert.StartsWith("New@ope@ui@app is spoken by the mod but has no row", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void ARowWithNoStatusIsAProblem()
    {
        var page = Render(new CensusRow("Old@ope@ui@app", ScreenStatus.Unhandled, "none", "choice, vtable 0x10", null))
            .Replace("| unhandled |", "|  |", StringComparison.Ordinal);

        var problem = Assert.Single(CensusCheck.Problems(page, Mod()));

        Assert.StartsWith("a row has no status", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void ARowWhoseStatusTheModNoLongerGivesIsAProblem()
    {
        var mod = Mod(named: ["Read@ope@ui@app"]);
        var page = Render(new CensusRow("Read@ope@ui@app", ScreenStatus.Unhandled, "none", "choice, vtable 0x10", null));

        var problem = Assert.Single(CensusCheck.Problems(page, mod));

        Assert.StartsWith("Read@ope@ui@app is unhandled on the page but partly in the mod", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePageReadsBackWhatItRendered()
    {
        var rows = new[]
        {
            new CensusRow("?$T@$0HG@@ope@ui@app", ScreenStatus.Voiced, "SettingsFocus.Screens (System)", "choice, vtable 0x20", 3),
            new CensusRow("B@ope@ui@app", ScreenStatus.Partly, "named in Core/Menus/X.cs", "choice, vtable 0x30", 0),
            new CensusRow("C@ope@ui@app", ScreenStatus.Unhandled, "none", "choice, vtable 0x40", 1),
        };

        var (read, sessions) = CensusPage.Parse(CensusPage.Render(rows, "548ddc95", 4, ["slots:load"]));

        Assert.Equal(rows, read.Select(r => r.Row));
        Assert.Equal(4, sessions);
    }

    [Fact]
    public void TheReaderFindsEachClassItsVtableAndItsBases()
    {
        var classes = TypeInfo.Classes(PlantedImage(), "@ope@ui@app");

        Assert.Equal(["Leaf@ope@ui@app", "Mid@ope@ui@app", "Plain@ope@ui@app", ScreenClasses.ChoiceBase], classes.Select(c => c.Name));
        var leaf = classes[0];
        Assert.Equal(0x1620, leaf.VtableRva);
        Assert.Equal(["Mid@ope@ui@app", ScreenClasses.ChoiceBase], leaf.Bases);
        Assert.Null(classes[2].VtableRva);
    }

    [Fact]
    public void AScreenClassIsAChoiceNoClassDerivesFromOrOneTheModSpeaks()
    {
        var screens = ScreenClasses.Of(TypeInfo.Classes(PlantedImage(), "@ope@ui@app"), ["Plain@ope@ui@app", "Gone@ope@ui@app"]);

        Assert.Equal([("Leaf@ope@ui@app", true), ("Plain@ope@ui@app", false)], screens.Select(s => (s.Type.Name, s.Choice)));
    }

    [Fact]
    public void SessionsCountOnceEachForTheClassesTheirLogsName()
    {
        var root = Directory.CreateTempSubdirectory("census-").FullName;
        try
        {
            Write(root, "a/session-log/report.txt", "cursor screen=TitleChoice@ope@ui@app\nscreen=TitleChoice@ope@ui@app");
            Write(root, "a/trail.txt", "screen=?$ConfigMenuChoicePcT@$0HG@@ope@ui@app moved");
            Write(root, "b/report.log", "screen=TitleChoice@ope@ui@app");
            Write(root, "c/clip.mp4", "screen=TitleChoice@ope@ui@app");

            var (sessions, seen) = SessionSightings.Count(root);

            Assert.Equal(2, sessions);
            Assert.Equal(2, seen["TitleChoice@ope@ui@app"]);
            Assert.Equal(1, seen["?$ConfigMenuChoicePcT@$0HG@@ope@ui@app"]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Metaphor.Core.Menus.CoversScreen("Planted@ope@ui@app", "by key")]
    private sealed class Covering;

    private static void Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text, Encoding.UTF8);
    }

    private static string Render(params CensusRow[] rows) => CensusPage.Render(rows, "548ddc95", null, []);

    private static ModScreens Mod(string[]? voiced = null, string[]? named = null) => new(
        (voiced ?? []).ToDictionary(c => c, c => "X." + c, StringComparer.Ordinal),
        (named ?? []).ToDictionary(c => c, IReadOnlyList<string> (_) => ["Core/X.cs"], StringComparer.Ordinal));

    // A PE32+ image with one data section (RVA 0x1000, file offset 0x200) holding MSVC x64 type information for
    // SingleChoiceBase, Mid (deriving from it) and Leaf (deriving from Mid), each with a vtable, and Plain, a
    // descriptor with no locator. The layouts are the ones TypeInfo.cs cites.
    private static byte[] PlantedImage()
    {
        const long imageBase = 0x140000000;
        var image = new byte[0x1200];
        void Put32(int rva, int value) => BinaryPrimitives.WriteInt32LittleEndian(image.AsSpan(rva - 0x1000 + 0x200), value);
        image[0] = (byte)'M';
        image[1] = (byte)'Z';
        BinaryPrimitives.WriteInt32LittleEndian(image.AsSpan(0x3C), 0x40);
        BinaryPrimitives.WriteInt32LittleEndian(image.AsSpan(0x40), 0x4550);
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x46), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x54), 0xF0);
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x58), 0x20B);
        BinaryPrimitives.WriteInt64LittleEndian(image.AsSpan(0x70), imageBase);
        var section = 0x58 + 0xF0;
        Encoding.ASCII.GetBytes(".rdata").CopyTo(image, section);
        BinaryPrimitives.WriteInt32LittleEndian(image.AsSpan(section + 8), 0x1000);
        BinaryPrimitives.WriteInt32LittleEndian(image.AsSpan(section + 12), 0x1000);
        BinaryPrimitives.WriteInt32LittleEndian(image.AsSpan(section + 16), 0x1000);
        BinaryPrimitives.WriteInt32LittleEndian(image.AsSpan(section + 20), 0x200);
        BinaryPrimitives.WriteInt32LittleEndian(image.AsSpan(section + 36), 0x40000040);

        void Descriptor(int rva, string name) =>
            Encoding.ASCII.GetBytes($".?AV{name}@@\0").CopyTo(image, rva - 0x1000 + 0x200 + 0x10);
        // A class at slot n: descriptor 0x1100 + 0x80n, locator +0x40, hierarchy +0x58, base array +0x68, vtable
        // 0x1600 + 0x10n (its locator's address 8 bytes before), each base descriptor's first field the base's
        // descriptor, written at 0x1400 + 0x10 per base.
        var nextBase = 0x1400;
        void Class(int slot, string name, params int[] baseSlots)
        {
            var descriptor = 0x1100 + 0x80 * slot;
            Descriptor(descriptor, name);
            var locator = descriptor + 0x40;
            Put32(locator, 1);
            Put32(locator + 0x0C, descriptor);
            Put32(locator + 0x10, locator + 0x18);
            Put32(locator + 0x14, locator);
            var hierarchy = locator + 0x18;
            Put32(hierarchy + 8, 1 + baseSlots.Length);
            Put32(hierarchy + 0x0C, hierarchy + 0x10);
            foreach (var (i, owner) in new[] { slot }.Concat(baseSlots).Index())
            {
                Put32(nextBase, 0x1100 + 0x80 * owner);
                Put32(hierarchy + 0x10 + 4 * i, nextBase);
                nextBase += 0x10;
            }
            BinaryPrimitives.WriteInt64LittleEndian(image.AsSpan(0x1600 + 0x10 * slot - 8 - 0x1000 + 0x200), imageBase + locator);
        }
        Class(0, ScreenClasses.ChoiceBase);
        Class(1, "Mid@ope@ui@app", 0);
        Class(2, "Leaf@ope@ui@app", 1, 0);
        Descriptor(0x1300, "Plain@ope@ui@app");
        return image;
    }

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
            {
                return folder.FullName;
            }
        }
        throw new DirectoryNotFoundException("no Metaphor.slnx above the test folder");
    }
}
