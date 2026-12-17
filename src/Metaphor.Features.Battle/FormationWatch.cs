using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Formation in battle (#259): watches the four party members' Formation bit (unit <c>+0x0</c> bit 22,
/// <see cref="PartyMember.BackRowBit"/>) and says "Junah, back row" when one flips within
/// <see cref="PressMilliseconds"/> of a press of the game's Formation up or down (<see cref="GameKeys"/>), interrupting.
/// A flip with no such press, as the game clears the bits when a battle ends, is only logged (#2145,
/// docs/findings/battle-formation-press-and-stance-banner-logged.md, build 548ddc95…). Only read; takes each input read
/// as a clock, as <see cref="TurnLine"/> does: it asks <see cref="IBattleScene"/> at most once every
/// <see cref="AskSceneEveryMilliseconds"/>, and while that says battle reads the party at most once every
/// <see cref="ReadEveryMilliseconds"/>. A battle's first read sets what later reads compare with and says nothing; a
/// slot's new member later in the battle is a swap with the reserve (#258), said as "Strohl, in for Hulkenberg".
/// Whether the party slots change during a battle at all is <c>[NEEDS VERIFICATION]</c>: the battle copies them back
/// at its end (docs/findings/battle-party-swap-and-formation-static.md), so the line may wait for a live read. Every read reaches the game unchanged. Safe to call from any of the game's
/// threads.</summary>
[FeatureSetting<BattleFeature>(BattleFeature.BattleFormation)]
public sealed class FormationWatch : IInputControls
{
    /// <summary>The least time between two questions to the scene.</summary>
    public const long AskSceneEveryMilliseconds = 1000;

    /// <summary>The least time between two reads of the party in a battle.</summary>
    public const long ReadEveryMilliseconds = 200;

    /// <summary>How long after a Formation press a flip read is the player's: the 2026-12-17 log's flips came 50 to 491 ms
    /// after one, a battle's end clearing the bits 3160 ms after the last.</summary>
    public const long PressMilliseconds = 1000;

    /// <summary>How long a row line said counts for <see cref="RowSaidRecently"/>: past the 402 ms the game's stance
    /// banner came after a flip in the 2026-12-17 log.</summary>
    public const long RecentMilliseconds = 1000;

    private readonly IBattleParty party;
    private readonly IBattleScene scene;
    private readonly IAnnouncer announcer;
    private readonly TimeProvider time;
    private readonly Func<int, int, string, string> memberSays;
    private readonly Lock gate = new();
    // Each slot's member and Formation bit as last read.
    private readonly Dictionary<int, (int Unit, bool Bit)> rows = [];
    private long sceneAsked = long.MinValue / 2;
    private long partyRead = long.MinValue / 2;
    private bool inBattle;
    private long pressedAt = long.MinValue / 2;
    private long rowSaidAt = long.MinValue / 2;

    /// <summary>Lines said through <paramref name="announcer"/>, timed by <paramref name="time"/>;
    /// <paramref name="memberSays"/> makes the line about a member from its slot, its character and what is said after
    /// its name, as <see cref="HitLines.MemberSays"/> does.</summary>
    public FormationWatch(
        IBattleParty party, IBattleScene scene, IAnnouncer announcer, TimeProvider time,
        Func<int, int, string, string> memberSays)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(memberSays);
        this.party = party;
        this.scene = scene;
        this.announcer = announcer;
        this.time = time;
        this.memberSays = memberSays;
    }

    /// <summary>Dev mode's log of each Formation bit and party slot change read, for the by-ear check of which
    /// value is the back row and whether a swap shows in the party slots (#258). None, when not set.</summary>
    public Action<string>? Log { get; init; }

    /// <summary>The name a character goes by, for the member a swap took out (#258); none known when unset.</summary>
    public Func<int, string?> NameOf { get; init; } = _ => null;

    /// <summary>Whether a unit's row change is said by another line, such as the Party screen's toggle line (#1669,
    /// <see cref="RowToggleLine"/>), so "row changed" isn't said over it; never when unset.</summary>
    public Func<int, bool> RowSaidElsewhere { get; init; } = _ => false;

    /// <summary>The game's bindings, for its Formation up and down (actions 89 and 90); the defaults when unset.</summary>
    public BoundKeys GameKeys { get; init; } = BoundKeys.Defaults;

    /// <summary>Whether a row line was said in the last <see cref="RecentMilliseconds"/>: the game's stance banner that
    /// follows it names no one (#2145), and the row line has said who moved where.</summary>
    public bool RowSaidRecently()
    {
        var now = time.GetUtcNow().ToUnixTimeMilliseconds();
        lock (gate)
        {
            return now - rowSaidAt < RecentMilliseconds;
        }
    }

    public int Pad(int pad, int buttons, bool made)
    {
        if ((buttons & (GameKeys.Pad(GameActions.FormationUp) | GameKeys.Pad(GameActions.FormationDown))) != 0)
        {
            Pressed();
        }
        Tick();
        return buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Count > 0)
        {
            var up = GameKeys.Key(GameActions.FormationUp);
            var down = GameKeys.Key(GameActions.FormationDown);
            if (keys.Any(key => key == up || key == down))
            {
                Pressed();
            }
        }
        Tick();
        return keys;
    }

    // Each read that holds a Formation button or key: a flip within PressMilliseconds of the last is the player's.
    private void Pressed()
    {
        var now = time.GetUtcNow().ToUnixTimeMilliseconds();
        lock (gate)
        {
            pressedAt = now;
        }
    }

    private void Tick()
    {
        var now = time.GetUtcNow().ToUnixTimeMilliseconds();
        List<string> said = [];
        List<string> logged = [];
        lock (gate)
        {
            if (now - sceneAsked >= AskSceneEveryMilliseconds)
            {
                sceneAsked = now;
                var wasInBattle = inBattle;
                inBattle = scene.InBattle();
                if (inBattle && !wasInBattle)
                {
                    rows.Clear();
                }
            }
            if (!inBattle || now - partyRead < ReadEveryMilliseconds)
            {
                return;
            }
            partyRead = now;
            foreach (var member in party.Members())
            {
                if (member.RowBit is not { } bit)
                {
                    continue;
                }
                if (!rows.TryGetValue(member.Slot, out var was))
                {
                    logged.Add(string.Create(CultureInfo.InvariantCulture,
                        $"slot={member.Slot} unit={member.Unit} bit={bit}"));
                }
                else if (was.Unit != member.Unit)
                {
                    logged.Add(string.Create(CultureInfo.InvariantCulture,
                        $"slot={member.Slot} unit {was.Unit} -> {member.Unit} bit={bit}"));
                    said.Add(memberSays(
                        member.Slot, member.Unit, NameOf(was.Unit) is { } left ? $"in for {left}" : "swapped in"));
                }
                else if (was.Bit != bit)
                {
                    var pressed = now - pressedAt <= PressMilliseconds;
                    logged.Add(string.Create(CultureInfo.InvariantCulture,
                        $"slot={member.Slot} unit={member.Unit} bit {was.Bit} -> {bit}{(pressed ? "" : " unpressed")}"));
                    if (pressed && !RowSaidElsewhere(member.Unit))
                    {
                        said.Add(memberSays(member.Slot, member.Unit, PartyMember.RowSays(bit)!));
                        rowSaidAt = now;
                    }
                }
                rows[member.Slot] = (member.Unit, bit);
            }
        }
        foreach (var line in logged)
        {
            Log?.Invoke(line);
        }
        if (said.Count > 0)
        {
            announcer.Announce(new Announcement(string.Join(". ", said), Interrupt: true));
        }
    }
}
