namespace Metaphor.Features.Field;

/// <summary>What the sonar sounds (#928, #1584, #1583): which kind's voice a thing takes, and the nearest things it picks
/// to voice. Split from <c>Sonar.cs</c> when pickups and enemies got voices of their own.</summary>
public sealed partial class Sonar
{
    /// <summary>The sonar's kind for a thing the nearby list calls <paramref name="kind"/>, or null for one it never
    /// sounds. Pickups (<see cref="NearbyKind.Item"/>) and unopened chests (<see cref="NearbyKind.Chest"/>, #2148; an opened one says
    /// <see cref="NearbyKind.Obstacle"/>, and with <c>field.openedChests</c> off the mod can't tell, so every chest sounds as a pickup) have their own voice (#1584) and enemies theirs (#1583); whether
    /// those play, and how, is <see cref="VoiceOf"/>'s.</summary>
    public static SonarKind? KindOf(NearbyKind kind) => kind switch
    {
        NearbyKind.Person => SonarKind.People,
        NearbyKind.Item or NearbyKind.Chest => SonarKind.Pickups,
        NearbyKind.Enemy => SonarKind.Enemies,
        NearbyKind.Examine or NearbyKind.Obstacle => SonarKind.Objects,
        NearbyKind.Door or NearbyKind.Exit => SonarKind.Exits,
        _ => null,
    };

    /// <summary>The voice <paramref name="unit"/>, <paramref name="distance"/> away on the ground, plays under
    /// <paramref name="limits"/>, or null for none. With the pickup voice off a pickup sounds as an object, as before
    /// #1584. An enemy sounds only with the enemy voice on, alive (its HP above 0, or unread) and within the enemy range
    /// (#1583): awareness only, so a crowded dungeon isn't constant noise. A person the game never lets the player talk
    /// to (<see cref="PassersBy"/>) doesn't sound (#1541).</summary>
    public static SonarKind? VoiceOf(FieldUnit unit, double distance, SonarLimits limits)
    {
        ArgumentNullException.ThrowIfNull(unit);
        return KindOf(unit.Says) switch
        {
            SonarKind.People when PassersBy.Is(unit) => null,
            SonarKind.Pickups when !limits.PickupVoice => SonarKind.Objects,
            SonarKind.Enemies when !limits.EnemyVoice || unit.Hp is <= 0 || distance > limits.EnemyRange => null,
            var kind => kind,
        };
    }

    /// <summary>The share of the sonar's volume <paramref name="kind"/> plays at, in percent: the pickup and enemy
    /// voices' own volume settings (#1584, #1583), 100 for the rest.</summary>
    public static int VolumePercent(SonarKind kind, SonarLimits limits) => kind switch
    {
        SonarKind.Pickups => limits.PickupVolume,
        SonarKind.Enemies => limits.EnemyVolume,
        _ => 100,
    };

    /// <summary>The level trim, in percent of a voice's volume, that evens the pickup and enemy files out with the
    /// person and exit voices (#2148); 100 for the rest and for set 2, whose files are already loud.
    /// Measured on the shipped files (<c>data/sounds</c>, RMS of the whole stereo file, 2026-12-17): set 3 people
    /// -21.6 dBFS, exits -25.0, pickups -23.5, enemies -27.3; set 1 people -22.3, exits -26.6, pickups -24.3,
    /// enemies -27.3; set 2 pickups -17.0 and enemies -18.8 against exits -21.0. A held tone's amplitude goes with the
    /// square of its volume (<c>CueMixer.Gain</c>), so a trim of t percent is 40 * log10(t / 100) dB: 141 is +6.0 dB
    /// (pickups to about -17.5 dBFS, over the people, as the +2.4 dB of 115 was not yet clear under the music; 2026-12-17
    /// by-ear report, #2148) and 150 is +7.0 dB (enemies to about -20.3, a little over the people, as the music masked
    /// the hiss by ear, 2026-12-17). The mod's choice from those numbers. A voice never passes volume 100 (the cap in
    /// <c>Sonar.Tick</c>), so one voice stays under <c>CueMixer.LimiterKnee</c> and several overlapping ones go
    /// through <c>CueMixer.Limit</c>'s soft curve, never clipping.
    /// </summary>
    public static int LevelTrim(SonarKind kind, int soundSet) => soundSet == 2 ? 100 : kind switch
    {
        SonarKind.Pickups => 141,
        SonarKind.Enemies => 150,
        _ => 100,
    };

    /// <summary>How far above or below the player, in game units, a thing still sounds (#1710): past it the thing is on
    /// another floor and left out, save the exit that leads on. Twice <see cref="Nearby.HeightThreshold"/>, so a thing
    /// between the two still sounds with #928's height pitch. The mod's choice: <c>f_0178_042</c>'s navmesh floors sit
    /// 1200 apart (<c>tools/Metaphor.FieldGeometry base.cpk f_0178_042 --out</c>, game build 548ddc95…, 2026-12-05);
    /// other fields' floors are [NEEDS VERIFICATION] by ear.</summary>
    public const double FloorBand = 2 * Nearby.HeightThreshold;

    /// <summary>Picks up to <paramref name="voices"/> (at most <see cref="MaxVoices"/>) nearest sonar-eligible things
    /// within <paramref name="maxRadius"/> of <paramref name="view"/> and <see cref="FloorBand"/> of its height, with at
    /// most <paramref name="perKind"/> of any one <see cref="SonarKind"/> (#928, #1110, #1710).
    /// <paramref name="first"/>, the exit that leads on (#1215), comes before everything nearer while it is within
    /// range, from any floor. <paramref name="voicing"/>'s voice settings say which voice each
    /// thing takes (<see cref="VoiceOf"/>), <see cref="SonarLimits.Default"/>'s when null. With
    /// <see cref="SonarLimits.Sampled"/> the last slot is kept for the nearest exit in range when no nearer exit took
    /// one (#636: 1 exit of 9 slots at PR #1665's marks); with none in range it goes to the next nearest thing.
    /// An enemy <paramref name="pulsing"/> says is pulsing right now gets the pulse only, no hiss (#1762, #1769); with
    /// no <paramref name="pulsing"/>, or while the pulse is silent, every enemy in range hisses.
    /// A person <paramref name="heardOut"/> says was talked to doesn't sound (#1969); the next nearest takes the place.
    /// </summary>
    public static IReadOnlyList<FieldUnit> Select(
        FieldView view, double maxRadius, int perKind, int voices, FieldUnit? first = null, SonarLimits? voicing = null,
        Func<FieldUnit, bool>? pulsing = null, Func<FieldUnit, bool>? heardOut = null)
    {
        ArgumentNullException.ThrowIfNull(view);
        voices = Math.Clamp(voices, 0, MaxVoices);
        var picked = new List<FieldUnit>(voices);
        if (voices == 0)
        {
            return picked;
        }
        var limits = voicing ?? SonarLimits.Default;
        var counts = new int[Enum.GetValues<SonarKind>().Length];
        var lead = first is null ? [] : Nearby.AllWithin(view with { Units = [first] }, radius: maxRadius);
        var things = lead.Concat(Nearby.AllWithin(view, radius: maxRadius)
            .Where(thing => Math.Abs(thing.Unit.Y - view.Y) <= FloorBand)).ToList();
        var keepForExit = limits.Sampled && perKind > 0
            && things.Exists(t => VoiceOf(t.Unit, t.Distance, limits) == SonarKind.Exits);
        foreach (var thing in things)
        {
            if (VoiceOf(thing.Unit, thing.Distance, limits) is not { } kind || counts[(int)kind] >= perKind
                || (kind == SonarKind.Enemies && pulsing?.Invoke(thing.Unit) == true)
                || (kind == SonarKind.People && heardOut?.Invoke(thing.Unit) == true))
            {
                continue;
            }
            if (keepForExit && kind != SonarKind.Exits && counts[(int)SonarKind.Exits] == 0
                && picked.Count == voices - 1)
            {
                continue;
            }
            counts[(int)kind]++;
            picked.Add(thing.Unit);
            if (picked.Count == voices)
            {
                break;
            }
        }
        return picked;
    }
}
