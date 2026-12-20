using System.Globalization;
using Metaphor.Core.Cues;
using Metaphor.Features.Field;

namespace Metaphor.FieldWalk;

/// <summary>A player of a virtual walk (#1871).</summary>
public interface IWalkPlayer
{
    /// <summary>Its name in summaries: <c>follow-the-mod</c> or <c>route</c>.</summary>
    string Name { get; }

    /// <summary>Plays the walk until it is finished or the player gives up.</summary>
    void Play(WalkSession session);
}

/// <summary>The player who can't see the map (#1871): it knows nothing of the ground or the target and acts only on what
/// the mod says and plays, as a blind player would. It presses the objective key, walks toward each guidance beep (left
/// or right by its pan, ahead or behind by its pitch), so it turns where the beep turns at a route point; on a bump it
/// sidesteps across the beep's way, one side then the other; on "Reached" it steps on, confirming as it goes, and with nothing
/// there it tries the nearest door, then walks on a little (<see cref="MaxWalkOns"/>); as near as the ground goes, it
/// tries a door at each bump, then has the mod guide to the nearest one (<see cref="MaxEdgeBumps"/>); at "Crossing here" it turns to the
/// beep and confirms (#2054). When the beep has
/// been silent for <see cref="LostMilliseconds"/>, or the mod says guidance ended, it presses the key again. It gives
/// up when the mod says twice there is no guidance, or after <see cref="MaxObjectivePresses"/> presses (unless given more); the walk's
/// budget stops it otherwise.</summary>
public sealed class FollowTheModPlayer : IWalkPlayer
{
    /// <summary>How long it holds the keys between listens.</summary>
    public const int TickMilliseconds = 100;

    /// <summary>How long a silent beacon means it is lost: over two of the beep's slowest intervals
    /// (<see cref="Beacon.FarIntervalMilliseconds"/>).</summary>
    public const int LostMilliseconds = 3000;

    /// <summary>How long a sidestep after a bump lasts.</summary>
    public const int SidestepMilliseconds = 500;

    /// <summary>How long it walks on after "Reached", to step onto the spot.</summary>
    public const int StepOnMilliseconds = 600;

    /// <summary>How many pieces that walk on comes in, with a confirm after each, as a player feeling for a prompt would:
    /// the mod says "Reached" up to <see cref="Beacon.ArrivalDistance"/> short of a waypoint, and row 3's prompt volume
    /// (<c>f_0011_007</c>'s <c>collision_004</c>, 150 units across) lay between a confirm before the step and one after
    /// it (#1871).</summary>
    public const int StepOnConfirms = 4;

    /// <summary>How long it waits after "still loading" before asking again.</summary>
    public const int RetryMilliseconds = 1000;

    /// <summary>How many times it presses the objective key before it gives up.</summary>
    public const int MaxObjectivePresses = 8;

    /// <summary>How many "no guidance" answers it takes before it gives up.</summary>
    public const int MaxNoGuidance = 2;

    // The mod's answers that mean it has nothing to guide to here.
    private static readonly string[] NoGuidance =
        [ObjectiveGuide.NoPointsText, ObjectiveGuide.NoMarkerText, ObjectiveGuide.NoObjectiveText, ObjectiveGuide.NotReadyText,
            ObjectiveFreeTime.Text];

    /// <summary>How many times in a walk it walks on the way it was going when the mod says it is at the objective, nothing
    /// happens and no door is near: a marker can stand short of the volume it is for.</summary>
    public const int MaxWalkOns = 4;

    /// <summary>How the transcript's line for such a walk on ends: nothing the mod said led the player there.</summary>
    public const string WalksOn = "and no door nearby: walks on";

    /// <summary>How long after the mod says a door is in reach a bump is taken for that door.</summary>
    public const int DoorMilliseconds = 3000;

    /// <summary>How many times it sidesteps at a door the mod says leads somewhere before it takes it: to both sides, as
    /// the way on may go past it.</summary>
    public const int MaxSidesteps = 4;

    /// <summary>How many more bumps it confirms at after it tried a door the mod said is in reach (#2098): the mod says so
    /// a little before the game's own reach.</summary>
    public const int MaxDoorTries = 3;

    /// <summary>How many bumps it takes as near to the objective as the ground goes before it has the mod guide to the
    /// nearest door (#2098): it may have walked past the one that leads on.</summary>
    public const int MaxEdgeBumps = 4;

    /// <summary>How many times it turns to the beep and confirms at a crossing the mod tells of (#2054).</summary>
    public const int MaxCrossingTries = 5;

    /// <summary>How long the beep must have been silent for the player to take it that they are over: longer than its
    /// slowest interval (<see cref="Beacon.FarIntervalMilliseconds"/>).</summary>
    public const int OverMilliseconds = 1500;

    private readonly int objectiveKey;
    private readonly int maxPresses;

    /// <summary>A player that presses <paramref name="objectiveKey"/> for guidance, the default O unless given, and gives
    /// up after <paramref name="maxPresses"/>: more than the default on a walk over several maps, where each map needs its
    /// own.</summary>
    public FollowTheModPlayer(int? objectiveKey = null, int maxPresses = MaxObjectivePresses)
    {
        this.objectiveKey = objectiveKey ?? FieldBindings.Default.ObjectiveKey;
        this.maxPresses = maxPresses;
    }

    public string Name => "follow-the-mod";

    public void Play(WalkSession session) => Follow(session);

    /// <summary>Plays on <paramref name="seat"/>, which is all a player who can't see may use: no map, no goal. Public
    /// for a test's scripted seat.</summary>
    public void Follow(IWalkSeat seat)
    {
        ArgumentNullException.ThrowIfNull(seat);
        var state = new State(seat, objectiveKey, maxPresses);
        state.Ask("presses O for the objective");
        while (!seat.Finished)
        {
            var (lines, cues) = seat.Hear();
            if (state.Answer(lines))
            {
                continue;
            }
            state.Listen(cues);
            if (seat.Finished)
            {
                break;
            }
            if (seat.Elapsed - state.LastHeard > LostMilliseconds)
            {
                state.Ask("lost: no beep for 3 s, presses O");
                continue;
            }
            seat.Hold(TickMilliseconds, state.Keys());
        }
    }

    // One walk's memory: the way the last beep pointed, when it was heard, and the sidestep under way.
    private sealed class State(IWalkSeat seat, int objectiveKey, int maxPresses)
    {
        private double? bearing;
        private double? onward;
        private long doorAt = -1;
        private string door = "";
        private int doorBumps;
        private int walkedOn;
        private int presses;
        private int noGuidance;
        private int bumps;
        private bool atEdge;
        private string edgeLine = "";
        private int edgeBumps;
        private int doorTries;
        private int crossingTries;
        private long sidestepUntil = -1;
        private int[] sidestep = [];

        public long LastHeard { get; private set; }

        // Presses the objective key, unless it has pressed it too often.
        public void Ask(string why)
        {
            if (++presses > maxPresses)
            {
                seat.GiveUp(string.Create(CultureInfo.InvariantCulture,
                    $"pressed O {maxPresses} times without arriving"));
                return;
            }
            seat.Act(why);
            bearing = null;
            atEdge = false;
            doorTries = 0;
            seat.Press(objectiveKey);
            LastHeard = seat.Elapsed;
        }

        // Acts on what the mod said; true when that took the turn.
        public bool Answer(IReadOnlyList<string> lines)
        {
            foreach (var line in lines)
            {
                if (line.StartsWith("Reached ", StringComparison.Ordinal))
                {
                    StepOn(line);
                    return true;
                }
                if (line.StartsWith(Beacon.NearestText, StringComparison.Ordinal))
                {
                    // As near as the ground goes (#1871 row 9: the inn's door): tries a door here and, until it asks
                    // again, the next door the mod says is in reach; it follows the beep on between.
                    (atEdge, edgeLine, edgeBumps) = (true, line, 0);
                    TryDoor(line);
                    return true;
                }
                if (line is Beacon.CrossingText or Beacon.JumpUpText or Beacon.JumpDownText)
                {
                    // The next beep plays from the other side (Listen).
                    crossingTries = MaxCrossingTries;
                    bearing = null;
                    LastHeard = seat.Elapsed;
                    seat.Act($"heard \"{line}\": turns to the next beep and confirms");
                    return true;
                }
                // A named door's callout may be its own name ("Front door, in reach", GameNamesGate).
                if (line.Contains("door", StringComparison.OrdinalIgnoreCase) &&
                    line.EndsWith(", in reach", StringComparison.Ordinal))
                {
                    if (atEdge)
                    {
                        TryDoor(line);
                        return true;
                    }
                    (doorAt, doorBumps) = (seat.Elapsed, line == door ? doorBumps : 0);
                    door = line;
                }
                if (line.StartsWith(ObjectiveGuide.ArrivedText, StringComparison.Ordinal))
                {
                    GuideToDoor(line);
                    return true;
                }
                if (NoGuidance.Any(text => line.StartsWith(text, StringComparison.Ordinal)))
                {
                    if (++noGuidance >= MaxNoGuidance)
                    {
                        seat.GiveUp($"the mod gave no guidance: \"{line}\"");
                        return true;
                    }
                    seat.Hold(RetryMilliseconds);
                    Ask("no guidance yet, presses O again");
                    return true;
                }
                if (line.StartsWith(ObjectiveGuide.LoadingText, StringComparison.Ordinal))
                {
                    seat.Hold(RetryMilliseconds);
                    Ask("still loading, presses O again");
                    return true;
                }
                if (line.StartsWith("Use the ", StringComparison.Ordinal) && line.EndsWith(" menu", StringComparison.Ordinal))
                {
                    // The menu is open on the screen: takes its way out (ObjectiveMenuRows).
                    seat.Act($"heard \"{line}\": takes the menu's way out");
                    seat.Press(WalkKeys.Confirm);
                    LastHeard = seat.Elapsed;
                    return true;
                }
                if (line.StartsWith(Beacon.OffText, StringComparison.Ordinal))
                {
                    Ask("guidance ended, presses O");
                    return true;
                }
            }
            return false;
        }

        // Whether a door's callout names where it leads ("Door to East Road, in reach").
        private static bool LeadsAway(string line) => line.Contains(" to ", StringComparison.Ordinal);

        // Takes the latest beep's way, and sidesteps on a bump.
        public void Listen(IReadOnlyList<CueCall> cues)
        {
            foreach (var call in cues)
            {
                if (call is { Channel: ToneChannel.Guidance, Tone: { } tone })
                {
                    var silent = seat.Elapsed - LastHeard;
                    bearing = WalkKeys.Heard(tone);
                    LastHeard = seat.Elapsed;
                    if (crossingTries > 0)
                    {
                        Cross(silent);
                    }
                }
                else if (call is { Channel: ToneChannel.Bump, Tone: not null } && doorAt >= 0 &&
                    seat.Elapsed - doorAt <= DoorMilliseconds && ++doorBumps > (LeadsAway(door) ? MaxSidesteps : 0))
                {
                    // Into the door it just heard of: opens it and goes on the same way.
                    (doorAt, doorBumps, doorTries) = (-1, 0, MaxDoorTries);
                    seat.Act("bumped by a door: confirms to open it");
                    seat.Press(WalkKeys.Confirm);
                }
                else if (call is { Channel: ToneChannel.Bump, Tone: not null } && atEdge && edgeBumps++ >= MaxEdgeBumps)
                {
                    atEdge = false;
                    GuideToDoor(edgeLine, guided: true);
                    return;
                }
                else if (call is { Channel: ToneChannel.Bump, Tone: not null })
                {
                    // One side twice, then the other: along a wall, then back the other way.
                    var left = (bumps++ / 2) % 2 == 0;
                    sidestep = WalkKeys.For((bearing ?? 0) + (left ? Math.PI / 2 : -Math.PI / 2));
                    sidestepUntil = seat.Elapsed + SidestepMilliseconds;
                    // Still at that door, as far as it can tell.
                    doorAt = doorBumps > 0 && seat.Elapsed - doorAt <= DoorMilliseconds ? seat.Elapsed : doorAt;
                    seat.Act(left ? "bumped: sidesteps left" : "bumped: sidesteps right");
                    if (atEdge || doorTries-- > 0)
                    {
                        // At the edge a bump is likely the door itself, and a door just tried may not have been near
                        // enough yet: tries it again from here.
                        seat.Press(WalkKeys.Confirm);
                    }
                }
            }
        }

        // At a crossing: turns to the beep and confirms, unless it was silent so long that the player is over.
        private void Cross(long silent)
        {
            crossingTries = silent >= OverMilliseconds ? 0 : crossingTries - 1;
            if (silent < OverMilliseconds)
            {
                seat.Hold(TickMilliseconds, Keys());
                seat.Press(WalkKeys.Confirm);
            }
        }

        // The keys for the next tick: the sidestep, the beep's way, or none.
        public int[] Keys() =>
            seat.Elapsed < sidestepUntil ? sidestep : bearing is { } way ? WalkKeys.For(way) : [];

        private void TryDoor(string line)
        {
            seat.Act($"heard \"{line}\": confirms to try a door");
            seat.Press(WalkKeys.Confirm);
        }

        // At the objective with nothing ahead (#1871 rows 11-13: dungeon row 12's marker, short of door_0001): turns
        // the nearby list to doors and has the mod guide to the nearest; on "Reached" it confirms there as ever.
        // While guided, the guide key first turns the guidance off.
        private void GuideToDoor(string line, bool guided = false)
        {
            var keys = FieldBindings.Default;
            var doors = Nearby.CategoryWord(NearbyCategory.DoorsAndExits) + ",";
            for (var turn = 0; turn < Enum.GetValues<NearbyCategory>().Length && !seat.Finished; turn++)
            {
                seat.Press(keys.CategoryNextKey);
                var (said, _) = seat.Hear();
                if (said.FirstOrDefault(text => text.StartsWith(doors, StringComparison.Ordinal)) is not { } heard)
                {
                    continue;
                }
                if (heard.EndsWith("none nearby", StringComparison.Ordinal))
                {
                    break;
                }
                seat.Act($"heard \"{line}\", then \"{heard}\": has the mod guide to the nearest door");
                seat.Press(keys.NextKey);
                seat.Press(keys.GuideKey);
                if (guided && seat.Hear().Lines.Any(text => text.StartsWith(Beacon.OffText, StringComparison.Ordinal)))
                {
                    seat.Press(keys.GuideKey);
                }
                bearing = null;
                LastHeard = seat.Elapsed;
                return;
            }
            if (onward is { } way && walkedOn < MaxWalkOns)
            {
                walkedOn++;
                seat.Act($"heard \"{line}\" {WalksOn}");
                seat.Hold(StepOnMilliseconds, WalkKeys.For(way));
            }
            Ask("presses O again");
        }

        // "Reached": confirms, steps on toward where the beep was, confirming after each piece of the step, then asks
        // for the next step.
        private void StepOn(string line)
        {
            seat.Act($"heard \"{line}\": confirms and steps on");
            var ahead = bearing ?? 0;
            onward = ahead;
            bearing = null;
            seat.Press(WalkKeys.Confirm);
            for (var piece = 0; piece < StepOnConfirms && !seat.Finished; piece++)
            {
                seat.Hold(StepOnMilliseconds / StepOnConfirms, WalkKeys.For(ahead));
                seat.Press(WalkKeys.Confirm);
            }
            if (!seat.Finished)
            {
                Ask("presses O for the next step");
            }
        }
    }
}
