using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>Dev mode only: logs each try at the timed run on map 146 (#2042), for what static reading couldn't settle
/// (docs/findings/timed-run-map-146-static.md): the speed, what each obstacle costs, which way a push goes, and whether
/// a run with no input finishes. Every <see cref="SampleMilliseconds"/>, and at once when an obstacle breaks, it writes
/// the time since the start, the spot, the camera heading, the player's lock and action words, the left stick, the keys
/// held and the obstacles whose flag came on since the line before; then how the try ended. The scripts never clear those
/// flags, so on a retry only the spots and the action word show a hit. Changes and speaks nothing.</summary>
[FeatureSetting<FieldFeature>(FieldFeature.TimedRun)]
public sealed class TimedRunLog : IInputControls, IStickControls
{
    /// <summary>The time between two lines: 120 units at the fastest dash logged.</summary>
    public const long SampleMilliseconds = 100;

    /// <summary>The first obstacle's flag, 10797: its script sets <c>10797 + n</c> when obstacle <c>n</c> breaks.
    /// </summary>
    public const int FirstObstacleFlag = 0x2A2D;

    /// <summary>The obstacles, <c>obj_000</c> to <c>obj_024</c>.</summary>
    public const int Obstacles = 25;

    /// <summary>Flag 10793: the player fell, set until the retry loads.</summary>
    public const int FellFlag = 0x2A29;

    /// <summary>Flag 10757: the run was finished.</summary>
    public const int FinishedFlag = 0x2A05;

    private readonly Func<bool?> running;
    private readonly IFieldReads field;
    private readonly Func<int, bool?> storyFlag;
    private readonly Action<string> log;
    private readonly Func<long> milliseconds;
    private readonly Lock locked = new();
    private readonly HashSet<int> broken = [];
    private PadSticks sticks = PadSticks.Rest;
    private int stickPad;
    private long? startedAt;
    private long sampledAt;
    private bool fell;

    /// <param name="running">Whether the run is on (<see cref="TimedRun.Running"/>), false while the setting is off.</param>
    /// <param name="field">The field's reads.</param>
    /// <param name="storyFlag">Reads a story flag.</param>
    /// <param name="log">Writes a line to the dev-mode log.</param>
    /// <param name="milliseconds">The clock.</param>
    public TimedRunLog(
        Func<bool?> running, IFieldReads field, Func<int, bool?> storyFlag, Action<string> log, Func<long> milliseconds)
    {
        ArgumentNullException.ThrowIfNull(running);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(storyFlag);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(milliseconds);
        this.running = running;
        this.field = field;
        this.storyFlag = storyFlag;
        this.log = log;
        this.milliseconds = milliseconds;
    }

    /// <summary>Hands the pad's buttons on untouched.</summary>
    public int Pad(int pad, int buttons, bool made) => buttons;

    /// <summary>Keeps the last pad pushed and its sticks, handed on untouched.</summary>
    public PadSticks Sticks(int pad, int buttons, PadSticks sticks)
    {
        lock (locked)
        {
            if (sticks.Moved || pad == stickPad)
            {
                this.sticks = sticks;
                stickPad = pad;
            }
        }
        return sticks;
    }

    /// <summary>Logs the run when a line is due, then hands the keys on untouched.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A dev-mode log must never reach the game.")]
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        lock (locked)
        {
            try
            {
                Read(keys);
            }
            catch (Exception)
            {
                // Nothing more this read.
            }
        }
        return keys;
    }

    private void Read(IReadOnlyList<int> keys)
    {
        if (running() is not { } on)
        {
            return;
        }
        var now = milliseconds();
        if (!on)
        {
            if (startedAt is { } began)
            {
                startedAt = null;
                var end = fell ? "fell"
                    : field.MapId() != TimedRun.Map ? "left the map"
                    : storyFlag(FinishedFlag) is true ? "finished" : "stopped";
                log(string.Create(CultureInfo.InvariantCulture, $"timed run: {end} t={now - began}"));
            }
            return;
        }
        if (startedAt is not { } started)
        {
            started = now;
            startedAt = now;
            fell = false;
            broken.Clear();
            // The flags outlive a fall, whether or not the obstacles stand again, so only a save's first try names each.
            log($"timed run: started broken={List(NewlyBroken())}");
        }
        else
        {
            var fresh = NewlyBroken();
            if (fresh.Count == 0 && now - sampledAt < SampleMilliseconds)
            {
                return;
            }
            fell |= storyFlag(FellFlag) is true;
            log(Sample(now - started, fresh, keys));
        }
        sampledAt = now;
    }

    private List<int> NewlyBroken() =>
        [.. Enumerable.Range(0, Obstacles).Where(n => !broken.Contains(n) && storyFlag(FirstObstacleFlag + n) is true
            && broken.Add(n))];

    private string Sample(long since, List<int> fresh, IReadOnlyList<int> keys)
    {
        var pose = field.ReadPose() is { } at
            ? string.Create(CultureInfo.InvariantCulture,
                $"at={at.X:0.#},{at.Y:0.#},{at.Z:0.#} heading={at.Heading:0.##} camera={at.CameraHeading:0.##}")
            : "at=?";
        // Plus zero, so a stick at rest is 0, never -0.
        var (x, y) = (sticks.Left.X + 0.0, sticks.Left.Y + 0.0);
        return string.Create(CultureInfo.InvariantCulture,
            $"timed run: t={since} {pose} {field.PlayerLocks() ?? "locks=?"} stick={x:0.##},{y:0.##} " +
            $"keys={string.Join(',', keys.Select(key => key.ToString("x2", CultureInfo.InvariantCulture)))} " +
            $"broke={List(fresh)} fell={(fell ? 1 : 0)}");
    }

    private static string List(List<int> obstacles) => obstacles.Count == 0 ? "none" : string.Join(',', obstacles);
}
