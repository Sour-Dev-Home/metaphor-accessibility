using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle.Tests;

/// <summary>#1719: in a battle 1 to 4 (or LB with X, A, B and Menu) say party members 1 to 4 by slot, and ' and ; (or
/// LB with View, next only) step what they say, kept in the settings file. #1739: 1 to 3 are the game's battle keys
/// too, so they say the member when held and reach the game when tapped; 4 acts at once. Made-up party and numbers
/// only.</summary>
[Trait("Category", "Unit")]
public sealed class PartySlotKeysTests
{
    private const int One = 0x31;
    private const int Two = 0x32;
    private const int Three = 0x33;
    private const int Four = 0x34;
    private const int Apostrophe = 0xDE;
    private const int Semicolon = 0xBA;
    private const int Lb = 0x0400;
    private const int Y = 0x1000;
    private const int X = 0x8000;
    private const int Menu = 0x0008;
    private const int View = 0x0001;

    private readonly RecordingAnnouncer announcer = new();
    private readonly Party party = new();
    private readonly Scene scene = new() { On = true };
    private readonly TextStore store = new();
    private readonly SettingsReloader settings;
    private readonly SettingsEditor editor;

    public PartySlotKeysTests()
    {
        settings = new SettingsReloader(new SilentAnnouncer(), SettingCatalogue.From([new BattleModule()]), _ => { });
        editor = new SettingsEditor(store, settings);
        party.Now =
        [
            new PartyMember(0, 1, 550, 550, 40, Conditions: 0),
            new PartyMember(1, 3, 89, 120, 30, Conditions: 0x1 | 0x4),
            new PartyMember(2, 7, 0, 200, 12, Conditions: PartySlotKeys.KnockedOutBit),
        ];
    }

    private PartySlotKeys Keys(string json = "{}", bool buffs = false)
    {
        store.Text = json;
        settings.Load(json);
        var hits = new HitLines(new SilentAnnouncer(), new ManualTime(), unit => unit switch
        {
            1 => "Will",
            3 => "Strohl",
            _ => null,
        });
        return new PartySlotKeys(
            party, hits, scene, announcer, () => PartyKeyBindings.From(settings.Current),
            () => BattleBindings.Default, () => settings.Current, editor.SetAll)
        {
            AilmentName = mask => mask == 0x1 ? "Poison" : null,
            SayBuffs = () => buffs,
            Milliseconds = () => now,
        };
    }

    // #1734: Will's defence down for a turn, Strohl's attack up for 2; stages then turns, as at unit +0x40.
    private void Buffed() => party.Now =
    [
        party.Now[0] with { Buffs = UnitBuffs.From([0, 0xff, 0, 0, 0, 1, 0, 0]) },
        party.Now[1] with { Buffs = UnitBuffs.From([1, 0, 0, 0, 2, 0, 0, 0]) },
        party.Now[2],
    ];

    [Fact]
    public void WithBuffsOnTheAilmentsSayThemFirst()
    {
        Buffed();
        var keys = Keys("""{"speech":{"battlePartyDetail":"ailments"}}""", buffs: true);

        Press(keys, One);
        Press(keys, Two);

        Assert.Equal(["Will Defence down, 1 turn", "Strohl Attack up, 2 turns, Poison, condition 2"], Said());
    }

    [Fact]
    public void WithBuffsOnEverythingSaysThemBeforeTheAilments()
    {
        Buffed();

        Press(Keys(buffs: true), Two);

        Assert.Equal(["Strohl 89 of 120 HP, 30 MP, Attack up, 2 turns, Poison, condition 2"], Said());
    }

    [Fact]
    public void WithBuffsOffTheyAreNotSaid()
    {
        Buffed();
        var keys = Keys("""{"speech":{"battlePartyDetail":"ailments"}}""");

        Press(keys, One);
        Press(keys, Two);

        Assert.Equal(["Will no ailments", "Strohl Poison, condition 2"], Said());
    }

    private long now = 1000;

    private string[] Said() => [.. announcer.Said.Select(said => said.Text)];

    // Held past the hold time, then let go: the mod's press whether the key is shared or not.
    private void Press(PartySlotKeys keys, int key)
    {
        keys.Keys([key]);
        now += SharedKey.HoldLimit.Default;
        keys.Keys([key]);
        keys.Keys([]);
    }

    [Fact]
    public void EachKeyReadsItsSlotsMemberAndIsHidden()
    {
        var keys = Keys();

        Assert.Empty(keys.Keys([One]));
        now += SharedKey.HoldLimit.Default;
        Assert.Empty(keys.Keys([One]));
        keys.Keys([]);
        Assert.Empty(keys.Sent([]));
        Press(keys, Two);

        Assert.Equal(["Will 550 max HP, 40 MP", "Strohl 89 of 120 HP, 30 MP, Poison, condition 2"], Said());
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }

    [Fact]
    public void AKnockedOutMemberAndAnEmptySlotAreSaidAsSuch()
    {
        var keys = Keys();

        Press(keys, Three);
        Press(keys, Four);

        Assert.Equal(["Third ally, knocked out", "Slot 4 empty"], Said());
    }

    [Fact]
    public void ZeroHpIsKnockedOutWithoutTheBit()
    {
        party.Now = [new PartyMember(0, 1, 0, 550, 40)];
        var keys = Keys();

        Press(keys, One);

        Assert.Equal(["Will knocked out"], Said());
    }

    [Fact]
    public void TheDetailStepsThroughEachLevelAndBack()
    {
        var keys = Keys();

        Press(keys, Apostrophe);
        Press(keys, Two);
        Press(keys, Apostrophe);
        Press(keys, Two);
        Press(keys, Apostrophe);
        Press(keys, Two);
        Press(keys, One);
        Press(keys, Apostrophe);
        Press(keys, Semicolon);

        Assert.Equal(
            [
                "HP only", "Strohl 89 of 120 HP", "MP only", "Strohl 30 MP", "Ailments only", "Strohl Poison, condition 2",
                "Will no ailments", "Everything", "Ailments only",
            ],
            Said());
    }

    [Fact]
    public void TheDetailIsKeptInTheSettingsFile()
    {
        Press(Keys(), Apostrophe);

        Assert.Contains("\"battlePartyDetail\": \"hp\"", store.Text, StringComparison.Ordinal);
        // A new session, from the file as written.
        Press(Keys(store.Text!), One);
        Assert.Equal(["HP only", "Will 550 max HP"], Said());
    }

    [Fact]
    public void AFailedWriteSaysSoAndKeepsTheDetail()
    {
        var keys = Keys();
        store.Fails = true;

        Press(keys, Apostrophe);
        Press(keys, One);

        Assert.Equal([PartySlotKeys.NotChangedText, "Will 550 max HP, 40 MP"], Said());
    }

    [Fact]
    public void TheChordsUnderLbSayTheSlotsAndStepTheDetail()
    {
        var keys = Keys();

        Assert.Equal(Lb, keys.HeldShoulders());
        Assert.Equal(Lb, keys.Pad(0, Lb | X, true));
        keys.Pad(0, Lb, true);
        keys.Pad(0, Lb | View, true);
        keys.Pad(0, Lb, true);
        keys.Pad(0, Lb | Menu, true);

        Assert.Equal(["Will 550 max HP, 40 MP", "HP only", "Slot 4 empty"], Said());
    }

    // LB stays held back for the detail chords alone, so LB with Menu never opens Tactics first.
    [Fact]
    public void LbIsHeldBackWhileOnlyTheDetailChordsAreBound()
    {
        var keys = Keys("""
            { "keys": { "battle": { "partySlot1Button": "none", "partySlot2Button": "none",
              "partySlot3Button": "none", "partySlot4Button": "none" } } }
            """);

        Assert.Equal(Lb, keys.HeldShoulders());
    }

    [Fact]
    public void OutsideABattleTheKeysReachTheGame()
    {
        scene.On = false;
        var keys = Keys();

        Assert.Equal([One], keys.Keys([One]));
        Assert.Equal(0, keys.HeldShoulders());
        Assert.Empty(announcer.Said);
    }

    // LB with Y is the enemy details key's to the maintainer (#1725, by-ear run 4 of 2026-12-06), and LB with the D-pad
    // the enemy keys' and the command wheel's, and LB with RB the dialogue reader's, so no party chord takes them.
    [Fact]
    public void NoChordTakesYTheDpadOrRbUnderLb()
    {
        const int dpad = 0x0010 | 0x0020 | 0x0040 | 0x0080;
        const int rb = 0x0800;
        var ours = PartyKeyBindings.SlotButtons.Append(PartyKeyBindings.NextButton)
            .Append(PartyKeyBindings.PreviousButton).Select(button => button.Default).Where(button => button != 0)
            .ToList();

        Assert.Equal(5, ours.Count);
        Assert.All(ours, button => Assert.Equal(0, button & (Y | dpad | rb)));
        Assert.Equal(ours.Count, ours.Distinct().Count());
    }

    [Fact]
    public void TheSlotsAreOneToFourAndTheDetailKeysNoGameOrModBattleKey()
    {
        // The game's battle keys read aloud on 2026-11-22 (Q, H, F, E, Tab, N, T, 1 to 5;
        // docs/raw-sources/battle-key-bindings-2026-11-22.md), R (Item) and the other digits it binds
        // (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md), the dialogue context keys P, O and U, and the
        // mod's battle keys. The slots share theirs by hold or tap (#1739).
        int[] game =
        [
            0x51, 0x48, 0x46, 0x45, 0x09, 0x4E, 0x54, 0x52, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x37, 0x39, 0x4F, 0x50,
            0x55,
        ];
        var mod = BattleKeys.All.Where(entry => entry.Feature is not BattleFeature.BattlePartyKeys)
            .SelectMany(entry => entry.Key.Bindings).Where(key => !key.Buttons).Select(key => key.Default).ToList();
        var slots = PartyKeyBindings.SlotKeys.Select(key => key.Default).ToList();
        int[] detail = [PartyKeyBindings.NextKey.Default, PartyKeyBindings.PreviousKey.Default];

        Assert.Equal([One, Two, Three, Four], slots);
        Assert.Equal([Apostrophe, Semicolon], detail);
        Assert.Empty(detail.Intersect(game.Concat(mod)));
        Assert.Empty(slots.Intersect(mod));
    }

    // #1739: 1 is the game's Retry in a battle, so a tap of it reaches the game after the release and says nothing.
    [Fact]
    public void ATapOfASharedSlotKeyReachesTheGame()
    {
        var keys = Keys();

        Assert.Empty(keys.Keys([One]));
        now += 50;
        Assert.Empty(keys.Keys([]));

        Assert.Equal([One], keys.Sent([]));
        Assert.Empty(Said());
    }

    // #1739: 4 is no battle key of the game's, so it says the member at once, with no hold.
    [Fact]
    public void AFreeSlotKeyActsAtOnce()
    {
        var keys = Keys();

        Assert.Empty(keys.Keys([Four]));

        Assert.Equal(["Slot 4 empty"], Said());
    }

    // #1739: the sharing follows the key bound now: slot 1 rebound to - (no game key in a battle) acts at once, and
    // rebound to W (the cursor, which the game holds) is never the mod's.
    [Fact]
    public void TheSharingFollowsTheCurrentBinding()
    {
        var keys = Keys("""{"keys": {"battle": {"partySlot1Key": "0xBD"}}}""");
        keys.Keys([0xBD]);
        Assert.Equal(["Will 550 max HP, 40 MP"], Said());
        keys.Keys([]);

        Assert.Equal(KeyShare.Free, keys.Share(0xBD));
        Assert.Equal(KeyShare.HoldOrTap, keys.Share(One));
        Assert.Equal(KeyShare.NeverShared, keys.Share(0x57));
    }

    private sealed class Party : IBattleParty
    {
        public IReadOnlyList<PartyMember> Now { get; set; } = [];

        public IReadOnlyList<PartyMember> Members() => Now;
    }

    private sealed class Scene : IBattleScene
    {
        public bool On { get; set; }

        public bool InBattle() => On;
    }

    private sealed class TextStore : ISettingsStore
    {
        public string? Text { get; set; }

        public bool Fails { get; set; }

        public string? Read() => Text;

        public void Write(string text)
        {
            if (Fails)
            {
                throw new IOException("write failed");
            }
            Text = text;
        }
    }
}
