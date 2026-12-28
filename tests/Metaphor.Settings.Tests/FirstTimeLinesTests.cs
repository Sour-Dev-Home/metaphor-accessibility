using System.Text.RegularExpressions;
using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Dialogue;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;
using Metaphor.SettingsReference;

namespace Metaphor.Settings.Tests;

/// <summary>Every "first time only" line (#1718): said the first time, not again, remembered across a reload, and said
/// again after the tips are reset. All of them are <see cref="TipStore"/> tips, remembered in the settings file as
/// <c>"tipsHeard"</c>, so one pattern covers the inventory below; a source scan fails when a new <c>Say</c> call site
/// isn't added to it. The idea is from Unseen Desire (see CREDITS.md).</summary>
[Trait("Category", "Unit")]
public sealed partial class FirstTimeLinesTests
{
    private static readonly SettingCatalogue Catalogue = AllFeatures.Catalogue();

    // The callers of TipStore.Say in src: the inventory below has a line for each (the scan counts them).
    private const int SayCallSites = 13;

    /// <summary>The inventory: each first-time-only line's id and its text.</summary>
    public static IEnumerable<object[]> Lines()
    {
        yield return [ActionLines.TipId, ActionLines.TipText];
        yield return [FirstBattleTip.TipId, "Battle wheel tip."];
        yield return [DescriptionFlags.TipId, DescriptionFlags.TipText(0) ?? "Description flag tip."];
        yield return [MovieHoldKeys.TipId, MovieHoldKeys.TipText];
        yield return [MenuKeysOnOpen.TipId, "Menu keys tip."];
        yield return [WelcomeMessage.TipId, "Welcome tip."];
        yield return ["screen-keys:Menu:pad", "Game keys in menus. Choose: A. Back: B."];
        yield return ["screen-keys:Menu:keys", "Game keys in menus. Choose: Space. Back: C."];
        yield return [SettingsMenu.TipId, SettingsMenu.TipText];
        yield return [KeyHelpListWiring.KeyboardTipId, "Key list tip for the keyboard."];
        yield return [KeyHelpListWiring.PadTipId, "Key list tip for the pad."];
        yield return [TravelMapList.TipId, "Travel map opening line."];
        yield return [WorldMapTip.Id, WorldMapTip.Text];
        foreach (var kind in Enum.GetValues<SonarKind>())
        {
            yield return [SonarTips.Id(kind), SonarTips.Text(kind, ModSettings.Parse(null, Catalogue, _ => { }))];
        }
        foreach (var choice in Catalogue.Choices.Where(choice => choice.DefaultChangedNote is not null))
        {
            yield return [$"default-changed-{choice.Path}", choice.DefaultChangedNote!];
        }
    }

    private string? file = "{ }";

    private ModSettings Current => ModSettings.Parse(file, Catalogue, _ => { });

    private bool Set(IReadOnlyList<string> path, string value)
    {
        if (SettingsText.Set(file, path, value) is not { } after)
        {
            return false;
        }
        file = after;
        return true;
    }

    // A new launch: a new store over the same settings file.
    private TipStore Launch() => new(() => Current, Set);

    [Theory]
    [MemberData(nameof(Lines))]
    public void ALineIsSaidOnceRememberedAcrossAReloadAndSaidAgainAfterAReset(string id, string text)
    {
        var said = new RecordingAnnouncer();
        var tips = Launch();

        Assert.True(tips.Say(id, text, said));
        Assert.False(tips.Say(id, text, said));
        Assert.True(Current.HasHeardTip(id));

        // Reloaded: a new store reading the saved file.
        Assert.False(Launch().Say(id, text, said));
        Assert.Single(said.Said);

        // Reset, as "Replay tips" does.
        Assert.True(tips.Replay());
        Assert.False(Current.HasHeardTip(id));
        Assert.True(tips.Say(id, text, said));
        Assert.Equal(2, said.Said.Count);
    }

    [Fact]
    public void ANoteOnAChangedDefaultIsDueUntilHeardThenAfterAResetAgain()
    {
        // Any choice, with a note of the test's own: no shipped one has a changed default to tell of now (#2487).
        var choice = Catalogue.Choices[0] with { DefaultChangedNote = "{default} is now recommended. Yours stays {saved}." };
        var other = Enumerable.Range(0, choice.SaidAs.Count).First(level => level != choice.Default);
        file = SettingsText.Set(
            "{ }", [.. choice.Path.Split('.')], $"\"{choice.Names[other]}\"") ?? throw new InvalidOperationException();
        var tips = Launch();

        var (id, note) = Current.DefaultChange(choice)!.Value;
        Assert.True(tips.Say(id, note, new RecordingAnnouncer()));
        Assert.Null(Current.DefaultChange(choice));

        tips.Replay();
        Assert.NotNull(Current.DefaultChange(choice));
    }

    [Fact]
    public void EveryTipSayCallSiteIsInTheInventory()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
        {
            folder = folder.Parent;
        }
        var src = Path.Combine(folder?.FullName ?? throw new InvalidOperationException("no repository root"), "src");

        var sites = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Sum(path => TipSay().Count(File.ReadAllText(path)));

        Assert.True(sites == SayCallSites,
            $"{sites} TipStore.Say call sites in src, {SayCallSites} in the inventory: add the new line to Lines() and update SayCallSites.");
    }

    [GeneratedRegex(@"\b[tT]ips\.Say\(")]
    private static partial Regex TipSay();
}

