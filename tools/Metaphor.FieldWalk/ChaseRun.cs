namespace Metaphor.FieldWalk;

/// <summary>An obstacle on the timed run's bridge: <c>obj_NNN</c> of the map's object layout.</summary>
/// <param name="Number">Its number, the <c>NNN</c> of its name.</param>
/// <param name="X">Its centre along the run.</param>
/// <param name="Z">Its centre across the bridge.</param>
public sealed record ChaseObstacle(int Number, float X, float Z);

/// <summary>A floor piece of the timed run: its timer <c>e_N</c> drops it, and <c>e_N_b</c> then checks for a fall.</summary>
/// <param name="Number">Its number, the <c>N</c> of <c>h_N</c>, <c>p_N</c> and <c>e_N</c>.</param>
/// <param name="EndX">Where it ends along the run, the far edge of volume <c>p_N</c>.</param>
/// <param name="DropsAt">Seconds from the start when <c>e_N</c> drops it.</param>
/// <param name="ChecksAt">Seconds from the start when <c>e_N_b</c> checks for a fall.</param>
public sealed record ChasePiece(int Number, float EndX, double DropsAt, double ChecksAt);

/// <summary>The timed run on map 146 (<c>f_0151_008</c>, #2042) as data: where the player starts, the floor pieces and
/// their timers, and the obstacles. Read from the map's layout and scripts on game build 548ddc95… (Steam build
/// 18330018), as <c>docs/findings/timed-run-map-146-static.md</c> sets out.</summary>
/// <param name="StartX">Where the player stands, along the run, when the timers start.</param>
/// <param name="FinishX">The near edge of the finish volume <c>e_19</c>: centre -22759, 1,500 long.</param>
/// <param name="Pieces">The floor pieces whose timers can fail the run.</param>
/// <param name="Obstacles">The obstacles.</param>
/// <param name="ContactHalfWidth">How far across the bridge from an obstacle's centre the player still touches it.</param>
/// <param name="ContactAhead">How far before an obstacle's centre, along the run, the touch happens.</param>
public sealed record ChaseCourse(
    float StartX, float FinishX, IReadOnlyList<ChasePiece> Pieces, IReadOnlyList<ChaseObstacle> Obstacles,
    float ContactHalfWidth, float ContactAhead)
{
    /// <summary>The line the player runs on with no input: <c>z</c> of the start (<c>DNG_G_SetFormation</c> in
    /// <c>post_fadein_init</c>), which the forced run keeps.</summary>
    public const float NoInputLine = 409;

    /// <summary>The forced dash's speed in units a second, measured over the run logged on 2026-12-17: 4,039 units in
    /// 4.16 s before the first touch.</summary>
    public const double MeasuredSpeed = 972;

    /// <summary>What one touch cost in seconds in that run, on Easy (rate 0.9 after a touch): 0.13 to 0.22, 1.15 over
    /// six.</summary>
    public const double MeasuredHitCost = 0.19;

    /// <summary>Map 146's course. Start: <c>fini_0151_008.cnut</c>'s <c>post_fadein_init</c>. Pieces: <c>p_N</c> of
    /// <c>layout/collision/f_0151_008.hit</c>, 800 units long, centres at <c>-(4800 + 800 (N - 1))</c>, and the timers
    /// that function registers. Obstacles: <c>obj_000</c> to <c>obj_024</c> of <c>layout/obj/f_0151_008.obj</c>, rounded
    /// to the unit. Contact: the touches logged in the session of 2026-12-17 came 61 to 72 units before the centre, at up
    /// to 49 across; the nearest miss was 111 across.</summary>
    public static ChaseCourse Map146 { get; } = new(
        StartX: -5346,
        FinishX: -22759 + 750,
        Pieces:
        [
            new(2, -6000, 1.1, 1.6), new(3, -6800, 2.1, 2.6), new(4, -7600, 3.0, 3.4), new(5, -8400, 4.0, 4.4),
            new(6, -9200, 5.0, 5.4), new(7, -10000, 5.5, 5.9), new(8, -10800, 6.5, 6.9), new(9, -11600, 7.5, 7.9),
            new(10, -12400, 8.5, 8.9), new(11, -13200, 9.5, 9.9), new(12, -14000, 10.25, 10.65),
            new(13, -14800, 11.0, 11.4), new(14, -15600, 11.75, 12.05), new(15, -16400, 12.5, 12.8),
            new(16, -17200, 13.75, 14.05), new(17, -18000, 14.5, 14.8), new(18, -18800, 15.5, 15.8),
            new(19, -19600, 16.25, 16.55),
        ],
        Obstacles:
        [
            new(0, -7211, 593), new(1, -7998, 207), new(2, -8768, 197), new(3, -9572, 420), new(4, -10445, 578),
            new(5, -11296, 606), new(6, -12801, 202), new(7, -12801, 601), new(8, -13813, 425), new(9, -14980, 298),
            new(10, -15003, 602), new(11, -18400, 602), new(12, -17041, 201), new(13, -17037, 450), new(14, -8012, 591),
            new(15, -8801, 602), new(16, -9618, 601), new(17, -10639, 224), new(18, -11367, 458), new(19, -12020, 599),
            new(20, -12071, 409), new(21, -16004, 383), new(22, -16004, 603), new(23, -17059, 547), new(24, -14986, 200),
        ],
        ContactHalfWidth: 95,
        ContactAhead: 70);
}

/// <summary>How a floor piece went in a virtual run.</summary>
/// <param name="Piece">The piece.</param>
/// <param name="LeftAt">Seconds from the start when the player passed its far edge.</param>
/// <param name="Hits">The obstacles touched before then.</param>
public sealed record ChasePieceMargin(ChasePiece Piece, double LeftAt, int Hits)
{
    /// <summary>Seconds the player had left when the piece dropped; below zero, they were still on it.</summary>
    public double Spare => Piece.DropsAt - LeftAt;

    /// <summary>Seconds the player had left when the fall was checked.</summary>
    public double SpareToCheck => Piece.ChecksAt - LeftAt;
}

/// <summary>A virtual run: the obstacles touched in order, each piece's margin and when the finish was reached.</summary>
/// <param name="Hits">The obstacles' numbers, in the order touched.</param>
/// <param name="Margins">Each floor piece's margin, in course order.</param>
/// <param name="FinishedAt">Seconds from the start when the player reached the finish.</param>
public sealed record ChaseResult(IReadOnlyList<int> Hits, IReadOnlyList<ChasePieceMargin> Margins, double FinishedAt)
{
    /// <summary>The piece with the least time to spare.</summary>
    public ChasePieceMargin Tightest => Margins.MinBy(margin => margin.Spare)!;

    /// <summary>Whether the player left every piece before it dropped. A piece that drops with the player at its far
    /// end may still be survived if they get off before the check, which this doesn't count.</summary>
    public bool Survives => Tightest.Spare >= 0;
}

/// <summary>A virtual run of the timed run on map 146 (#2042): the player runs along the bridge at one speed on one line
/// across it, and each obstacle touched costs a fixed time. A local tool's model, never shipped in the mod.</summary>
public static class ChaseRun
{
    /// <summary>Runs <paramref name="course"/> on the line <paramref name="z"/> at <paramref name="speed"/> units a
    /// second, each touch costing <paramref name="hitCost"/> seconds from the moment of contact.</summary>
    public static ChaseResult Run(ChaseCourse course, float z, double speed, double hitCost)
    {
        ArgumentNullException.ThrowIfNull(course);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(speed);
        ArgumentOutOfRangeException.ThrowIfNegative(hitCost);
        var touched = course.Obstacles
            .Where(obstacle => Math.Abs(obstacle.Z - z) < course.ContactHalfWidth)
            .Select(obstacle => (obstacle.Number, At: obstacle.X + course.ContactAhead))
            .OrderByDescending(touch => touch.At)
            .ToList();
        // The run heads towards -x, so a place is passed once x is at or below it.
        int HitsBefore(float x) => touched.Count(touch => touch.At >= x);
        double TimeAt(float x) => ((course.StartX - x) / speed) + (HitsBefore(x) * hitCost);
        var margins = course.Pieces
            .Select(piece => new ChasePieceMargin(piece, TimeAt(piece.EndX), HitsBefore(piece.EndX)))
            .ToList();
        return new(touched.Select(touch => touch.Number).ToList(), margins, TimeAt(course.FinishX));
    }

    /// <summary>The most a touch may cost, in seconds, for the run on <paramref name="z"/> at <paramref name="speed"/>
    /// to leave every piece before it drops: infinity when no touch comes before a piece, below zero when a piece drops
    /// under the player even with free touches.</summary>
    public static double MostHitCost(ChaseCourse course, float z, double speed)
    {
        var free = Run(course, z, speed, hitCost: 0);
        return free.Margins
            .Select(margin => margin.Hits > 0 ? margin.Spare / margin.Hits
                : margin.Spare >= 0 ? double.PositiveInfinity : double.NegativeInfinity)
            .DefaultIfEmpty(double.PositiveInfinity)
            .Min();
    }
}
