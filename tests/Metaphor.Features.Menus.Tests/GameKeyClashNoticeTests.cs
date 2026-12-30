using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>#1207, #2530: a clash the player made between a mod key and a game key is said once ever, in quiet free roam;
/// two defaults that meet are never said.</summary>
[Trait("Category", "Unit")]
public sealed class GameKeyClashNoticeTests
{
    private const int KeyF = 0x46;
    private const int KeyJ = 0x4A;
    private const int KeyK = 0x4B;
    private const int KeyN = 0x4E;

    private static readonly IReadOnlyList<KeyEntry> Entries =
    [
        new(KeyPlaces.Battle, MenusFeature.Menus, new("Pick a target", new BoundKey("battle", "pickKey", KeyJ))),
        new(KeyPlaces.Field, MenusFeature.Menus, new("Say the list", new BoundKey("field", "listKey", KeyN))),
        new(KeyPlaces.Battle, MenusFeature.Menus,
            new("Say the member", new BoundKey("battle", "memberKey", KeyK)) { HoldOrTap = true }),
    ];

    private readonly RecordingAnnouncer said = new();
    private readonly SettingsReloader settings =
        new(new SilentAnnouncer(), SettingCatalogue.Of<MenusFeature>(), _ => { });
    private readonly TextStore store = new();
    private Dictionary<int, ActionBinding>? game = [];
    private bool roaming = true;
    private bool speaking;
    private long now;

    private string[] Said => [.. said.Said.Select(line => line.Text)];

    private GameKeyClashNotice Launch() => new(
        () => Entries, () => settings.Current, new(() => game, _ => null), _ => null,
        new TipStore(() => settings.Current, new SettingsEditor(store, settings).Set), said, () => roaming, () => speaking,
        () => now);

    private void Wait(GameKeyClashNotice notice, long milliseconds)
    {
        for (var end = now + milliseconds; now < end; now += 50)
        {
            notice.Poll();
        }
        notice.Poll();
    }

    private void Save(string json)
    {
        store.Write(json);
        settings.Load(json);
    }

    // N is the game's own field default as well as the listed key's.
    [Fact]
    public void TwoDefaultsOnOneKeyAreNeverSaid()
    {
        Wait(Launch(), 10_000);

        Assert.Empty(said.Said);
    }

    [Fact]
    public void ADefaultSavedByHandIsStillADefault()
    {
        Save("""{ "keys": { "field": { "listKey": "N" } } }""");

        Wait(Launch(), 10_000);

        Assert.Empty(said.Said);
    }

    [Fact]
    public void AKeyThePlayerPutOnAGameKeyIsSaidOnceEvenAcrossLaunches()
    {
        Save("""{ "keys": { "battle": { "pickKey": "F" } } }""");
        var notice = Launch();

        Wait(notice, 10_000);
        roaming = false;
        Wait(notice, 1_000);
        roaming = true;
        Wait(notice, 100_000);
        Wait(Launch(), 10_000);

        Assert.Equal(["Pick a target is saved as F. That is also the game's Melee in a battle."], Said);
        Assert.False(said.Said[0].Interrupt);
        // Held behind a voice (#2490), it is dropped if the player is in a menu or scene by then.
        Assert.True(said.Said[0].Tip!.Fits());
        roaming = false;
        Assert.False(said.Said[0].Tip!.Fits());
    }

    [Fact]
    public void AGameKeyThePlayerMovedOntoADefaultIsSaid()
    {
        game = new() { [GameActions.Melee.Id] = new ActionBinding(0, 0, KeyJ) };

        Wait(Launch(), 10_000);

        Assert.Equal(["Pick a target is saved as J. That is also the game's Melee in a battle."], Said);
    }

    [Fact]
    public void ItWaitsForFreeRoamToSettleAndForSpeechToEnd()
    {
        Save("""{ "keys": { "battle": { "pickKey": "F" } } }""");
        var notice = Launch();

        roaming = false;
        Wait(notice, 60_000);
        Assert.Empty(said.Said);

        roaming = true;
        Wait(notice, GameKeyClashNotice.QuietFor - 500);
        Assert.Empty(said.Said);

        speaking = true;
        Wait(notice, 10_000);
        Assert.Empty(said.Said);

        speaking = false;
        Wait(notice, 500);
        Assert.Single(said.Said);
    }

    [Fact]
    public void NothingIsSaidUntilTheGamesBindingsAreRead()
    {
        Save("""{ "keys": { "battle": { "pickKey": "F" } } }""");
        game = null;
        var notice = Launch();

        Wait(notice, 10_000);
        Assert.Empty(said.Said);

        game = [];
        Wait(notice, 500);
        Assert.Single(said.Said);
    }

    // #2490: a line dropped unsaid never came back.
    [Fact]
    public void OneDroppedUnsaidIsSaidInALaterQuietMoment()
    {
        Save("""{ "keys": { "battle": { "pickKey": "F" }, "field": { "listKey": "M" } } }""");
        var notice = Launch();
        Wait(notice, 10_000);
        Assert.Equal(2, said.Said.Count);

        said.Said[1].OnDropped!();
        roaming = false;
        Wait(notice, 1_000);
        roaming = true;
        Wait(notice, 10_000);

        Assert.Equal(3, said.Said.Count);
        Assert.Equal(said.Said[1].Text, said.Said[2].Text);
    }

    [Fact]
    public void AKeySharedByHoldOrTapIsSaidOnlyForAKeyTheGameHolds()
    {
        Save("""{ "keys": { "battle": { "memberKey": "F" } } }""");
        Wait(Launch(), 10_000);
        Assert.Empty(said.Said);

        Save("""{ "keys": { "battle": { "memberKey": "W" } } }""");
        Wait(Launch(), 10_000);
        Assert.Equal(["Say the member is saved as W. That is also the game's Move the cursor in a battle."], Said);
    }

    private sealed class TextStore : ISettingsStore
    {
        private string? text;

        public string? Read() => text;

        public void Write(string text) => this.text = text;
    }
}
