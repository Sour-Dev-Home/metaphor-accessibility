using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>What the party member keys say (#1719): the levels of <see cref="BattleChoices.PartyDetail"/>.</summary>
public enum PartyDetailLevel
{
    /// <summary>HP, MP, row and ailments.</summary>
    Everything,

    /// <summary>"550 max HP".</summary>
    Hp,

    /// <summary>"40 MP".</summary>
    Mp,

    /// <summary>The condition bits by the game's own words; buffs and debuffs are not read yet.</summary>
    Ailments,
}

/// <summary>The party member keys' bindings (#1719): a key and an LB chord button per party slot, and a next and
/// previous key and button for the detail. The slot keys are 1 to 4 (#1739, the maintainer's decision of 2026-12-06,
/// after - = [ ] didn't work for him in by-ear run 5): the game binds 1 Retry, 2 Status and 3 Auto-Battle in a battle
/// (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md), so those share by hold or tap
/// (<see cref="SharedKey"/>); 4 is no battle key in that table (the 2026-11-22 reading,
/// docs/raw-sources/battle-key-bindings-2026-11-22.md, heard Item as 4; the log has R), so it acts at once. ' <c>0xDE</c>
/// and ; <c>0xBA</c> for the detail are in no game default (the 2026-12-01c table) and in no mod key live in a battle.
/// On the pad, the enemy keys' LB
/// (<see cref="BattleBindings.EnemyHoldButtons"/>) with X <c>0x8000</c>, A <c>0x4000</c>, B <c>0x2000</c> and Menu
/// <c>0x0008</c> for the slots, and View <c>0x0001</c> for the next detail
/// (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, game build 548ddc95…). Under LB, Y is the enemy details
/// key's to the maintainer (#1725), the D-pad the enemy keys' and the command wheel's, and RB the dialogue reader's
/// (<see cref="ReaderBinding"/>); L3 and R3 alone are the status and wheel's. LB is held back from the game while it's
/// down, as for the enemy chords (#811), so no chord takes a game button's first press.</summary>
public sealed record PartyKeyBindings(
    int Slot1Key, int Slot2Key, int Slot3Key, int Slot4Key,
    int Slot1Button, int Slot2Button, int Slot3Button, int Slot4Button,
    int DetailNextKey, int DetailPreviousKey, int DetailNextButton, int DetailPreviousButton)
{
    /// <summary>The settings file's names, each with its default.</summary>
    public static IReadOnlyList<BoundKey> SlotKeys { get; } =
    [
        new("battle", "partySlot1Key", 0x31), new("battle", "partySlot2Key", 0x32),
        new("battle", "partySlot3Key", 0x33), new("battle", "partySlot4Key", 0x34),
    ];

    /// <inheritdoc cref="SlotKeys"/>
    public static IReadOnlyList<BoundKey> SlotButtons { get; } =
    [
        new("battle", "partySlot1Button", 0x8000), new("battle", "partySlot2Button", 0x4000),
        new("battle", "partySlot3Button", 0x2000), new("battle", "partySlot4Button", 0x0008),
    ];

    /// <inheritdoc cref="SlotKeys"/>
    public static BoundKey NextKey { get; } = new("battle", "partyDetailNextKey", 0xDE);

    /// <inheritdoc cref="SlotKeys"/>
    public static BoundKey PreviousKey { get; } = new("battle", "partyDetailPreviousKey", 0xBA);

    /// <inheritdoc cref="SlotKeys"/>
    public static BoundKey NextButton { get; } = new("battle", "partyDetailNextButton", 0x0001);

    /// <summary>No pad default: the next detail wraps round, so View alone reaches every level.</summary>
    public static BoundKey PreviousButton { get; } = new("battle", "partyDetailPreviousButton", 0);

    /// <summary>The defaults.</summary>
    public static PartyKeyBindings Default { get; } = From(ModSettings.Defaults);

    /// <summary>The bindings <paramref name="settings"/> name, each missing one its default.</summary>
    public static PartyKeyBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(
            SlotKeys[0].From(settings), SlotKeys[1].From(settings), SlotKeys[2].From(settings),
            SlotKeys[3].From(settings), SlotButtons[0].From(settings), SlotButtons[1].From(settings),
            SlotButtons[2].From(settings), SlotButtons[3].From(settings), NextKey.From(settings),
            PreviousKey.From(settings), NextButton.From(settings), PreviousButton.From(settings));
    }

    /// <summary>Slot <paramref name="slot"/>'s key, 0 to 3.</summary>
    public int KeyOf(int slot) => slot switch { 0 => Slot1Key, 1 => Slot2Key, 2 => Slot3Key, _ => Slot4Key };

    /// <summary>Slot <paramref name="slot"/>'s chord button, 0 to 3.</summary>
    public int ButtonOf(int slot) =>
        slot switch { 0 => Slot1Button, 1 => Slot2Button, 2 => Slot3Button, _ => Slot4Button };
}

/// <summary>The party member keys (#1719, the maintainer's decision of 2026-12-06; the idea from Unseen Desire 0.2.0,
/// docs/raw-sources/unseen-desire-0.2.0-2026-12-06.md, CREDITS.md): in a battle each slot's key says that slot's member
/// by <see cref="BattleChoices.PartyDetail"/>, and the detail keys step it on or back, writing it to the settings file
/// so it is kept. A slot is the party slot, the Party screen's row (<see cref="PartyScreenFocus"/>, whose index being the
/// slot is <c>[NEEDS VERIFICATION]</c> there). HP is said as the HP key says it (<see cref="HpWording"/>, "550 max"); a
/// member with no HP or the knock-out bit <c>0x80000</c> (<see cref="NewConditions.SaidElsewhere"/>) is "knocked out",
/// a slot with no unit "empty". Ailments are the unit's condition bits (<see cref="PartyMember.Conditions"/>) by the
/// game's words; the start stun among them. With <see cref="SayBuffs"/> (#1734, testing) the unit's buffs and debuffs
/// come first, with their turns (<see cref="UnitBuffs"/>). A slot key that is
/// also a game key in a battle is held to say the member, and a tap of it reaches the game (<see cref="SharedKey"/>,
/// #1739).</summary>
[FeatureSetting<BattleFeature>(BattleFeature.BattleHits, BattleFeature.BattlePartyKeys)]
public sealed class PartySlotKeys : IInputControls, IKeySender
{
    /// <summary>Said when the settings file can't be written; the detail stays as it was.</summary>
    public const string NotChangedText = "Party detail not changed";

    /// <summary>The knock-out bit of the condition word.</summary>
    public const int KnockedOutBit = 0x80000;

    private const int Slots = 4;

    private static readonly string[] DetailPath = [BattleChoices.PartyDetail.Group, BattleChoices.PartyDetail.Name];

    private readonly IBattleParty party;
    private readonly HitLines hits;
    private readonly IAnnouncer announcer;
    private readonly Func<ModSettings> settings;
    private readonly Func<IReadOnlyList<SettingChange>, bool> write;
    private readonly Lock writing = new();
    private readonly IInputControls controls;
    private readonly SharedKey[] sharedKeys = new SharedKey[Slots];
    private readonly Func<int> held;

    /// <summary>The keys on <paramref name="bindings"/>, the chords under <paramref name="battle"/>'s hold buttons, the
    /// detail read from and written through <paramref name="settings"/> and <paramref name="write"/>
    /// (<see cref="SettingsEditor.SetAll"/>).</summary>
    public PartySlotKeys(
        IBattleParty party, HitLines hits, IBattleScene scene, IAnnouncer announcer, Func<PartyKeyBindings> bindings,
        Func<BattleBindings> battle, Func<ModSettings> settings, Func<IReadOnlyList<SettingChange>, bool> write)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(hits);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(write);
        this.party = party;
        this.hits = hits;
        this.announcer = announcer;
        this.settings = settings;
        this.write = write;
        IInputControls Pair(IInputControls key, Func<int> button, Action pressed) => new ChainedControls(
            key,
            new ScopedKey(
                () => button() is var b && b != 0 && battle().EnemyHoldButtons is var hold && hold != 0 ? hold | b : 0,
                () => 0, scene.InBattle, pressed, hide: button));
        IInputControls Scoped(Func<int> key, Action pressed) => new ScopedKey(() => 0, key, scene.InBattle, pressed);
        var all = Pair(Scoped(() => bindings().DetailNextKey, () => Step(1)), () => bindings().DetailNextButton,
            () => Step(1));
        all = new ChainedControls(all, Pair(
            Scoped(() => bindings().DetailPreviousKey, () => Step(-1)), () => bindings().DetailPreviousButton,
            () => Step(-1)));
        for (var slot = 0; slot < Slots; slot++)
        {
            var at = slot;
            // #1739: the slot keys share 1 to 3 with the game by hold or tap, decided from the key bound now.
            var shared = new SharedKey(() => bindings().KeyOf(at), scene.InBattle, Share, () => Say(at))
            {
                HoldTime = () => HoldTime(),
                Milliseconds = () => Milliseconds(),
            };
            sharedKeys[slot] = shared;
            all = new ChainedControls(all, Pair(shared, () => bindings().ButtonOf(at), () => Say(at)));
        }
        controls = all;
        held = () => scene.InBattle() && bindings() is var b &&
            (Enumerable.Range(0, Slots).Any(slot => b.ButtonOf(slot) != 0) || b.DetailNextButton != 0 ||
                b.DetailPreviousButton != 0)
            ? battle().EnemyHoldButtons
            : 0;
    }

    /// <summary>The ailment a single condition bit names ("Poison"), or null to say its number.</summary>
    public Func<int, string?> AilmentName { get; init; } = _ => null;

    /// <summary>Whether the ailments also say the buffs and debuffs (#1734, <c>speech.battlePartyBuffs</c>).</summary>
    public Func<bool> SayBuffs { get; init; } = () => false;

    /// <summary>The game's bindings now, whose battle keys the slot keys share (#1739).</summary>
    public BoundKeys GameKeys { get; init; } = BoundKeys.Defaults;

    /// <summary>The shared keys' hold time now, in milliseconds (<see cref="SharedKey.HoldLimit"/>).</summary>
    public Func<int> HoldTime { get; init; } = () => SharedKey.HoldLimit.Default;

    /// <summary>The clock, in milliseconds.</summary>
    public Func<long> Milliseconds { get; init; } = () => Environment.TickCount64;

    public int Pad(int pad, int buttons, bool made) => controls.Pad(pad, buttons, made);

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys) => controls.Keys(keys);

    /// <summary>The slot keys' taps for the game (<see cref="SharedKey.Sent"/>).</summary>
    public IReadOnlyList<int> Sent(IReadOnlyList<int> held) => [.. sharedKeys.SelectMany(key => key.Sent(held))];

    /// <summary>How <paramref name="code"/> shares with the game's keys in a battle now (#1739).</summary>
    public KeyShare Share(int code) => GameKeyUses.Share(GameKeyUses.Clashing(code, KeyPlaces.Battle, GameKeys));

    /// <summary>The chords' hold for the shoulder taps (#811): in a battle, LB while a slot's chord is bound, so it is
    /// kept from the game (which opens Tactics on it) until it's let go; 0 outside one.</summary>
    public int HeldShoulders() => held();

    /// <summary>What slot <paramref name="slot"/>'s key says now, 0 to 3.</summary>
    public string Says(int slot)
    {
        var members = party.Members();
        if (members.Count == 0)
        {
            return "No party status";
        }
        if (members.FirstOrDefault(member => member.Slot == slot) is not { } member)
        {
            return string.Create(CultureInfo.InvariantCulture, $"Slot {slot + 1} empty");
        }
        if (member.Hp <= 0 || (member.Conditions is { } bits && (bits & KnockedOutBit) != 0))
        {
            return hits.MemberSays(slot, member.Unit, "knocked out");
        }
        var detail = (PartyDetailLevel)BattleChoices.PartyDetail.From(settings());
        string?[] parts = detail switch
        {
            PartyDetailLevel.Hp => [$"{HpWording.Of(member.Hp, member.HpMax)} HP"],
            PartyDetailLevel.Mp => [member.Mp is { } mp ? string.Create(CultureInfo.InvariantCulture, $"{mp} MP") : "MP not read"],
            PartyDetailLevel.Ailments => [Ailments(member) ?? "no ailments"],
            _ => [.. member.Says(), Ailments(member)],
        };
        return hits.MemberSays(slot, member.Unit, string.Join(", ", parts.OfType<string>()));
    }

    // The buffs and debuffs when said (#1734), then the set condition bits but the knock-out's, by name or number, low
    // bit first; null for none or unread.
    private string? Ailments(PartyMember member)
    {
        IEnumerable<string> said = SayBuffs() && member.Buffs is { } buffs ? buffs.Says() : [];
        if (member.Conditions is { } bits && (bits & ~KnockedOutBit) != 0)
        {
            said = said.Concat(Enumerable.Range(0, 32)
                .Where(bit => (bits & ~KnockedOutBit & (1 << bit)) != 0)
                .Select(bit =>
                    AilmentName(1 << bit) ?? string.Create(CultureInfo.InvariantCulture, $"condition {bit}")));
        }
        var line = string.Join(", ", said);
        return line.Length == 0 ? null : line;
    }

    private void Say(int slot) => announcer.Announce(new Announcement(Says(slot), Interrupt: true));

    // One step at a time, so a key and a chord on two threads don't both read the same level.
    private void Step(int by)
    {
        string said;
        lock (writing)
        {
            var choice = BattleChoices.PartyDetail;
            var count = choice.Names.Count;
            var next = (choice.From(settings()) + by + count) % count;
            said = write([new SettingChange(DetailPath, $"\"{choice.Names[next]}\"")])
                ? Capitalised(choice.SaidAs[next])
                : NotChangedText;
        }
        announcer.Announce(new Announcement(said, Interrupt: true));
    }

    private static string Capitalised(string words) =>
        words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];
}
