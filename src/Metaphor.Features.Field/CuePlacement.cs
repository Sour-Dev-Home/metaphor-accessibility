using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>Where the navigation kit's positional cues sound from (#823): the pan from <see cref="CameraFrame"/>,
/// narrowed by height when <see cref="FieldFeature.HeightPan"/> is on (#650), steepened near straight ahead when
/// <see cref="FieldFeature.SharpCentrePan"/> is on (#1035), softened at close range when
/// <see cref="FieldFeature.NearFieldPan"/> is on (#1035), shaded in the far ear when
/// <see cref="FieldFeature.HeadShadow"/> is on (#1035), and muffled behind when <see cref="FieldFeature.BehindMuffle"/>
/// is on (#903). Behind-muffle idea from Coswars (coswars.com, MERLIN; public blog pages, no code; CREDITS.md).
/// Near-field pan glide, sharper centre slope and head-shadow far ear ideas from Unseen Desire 0.1.9
/// (heavenay.com/unseenDesire, Haru, GPL-3.0 per its docs, source not published; 0.1.9 release notes, no code read;
/// CREDITS.md).</summary>
public sealed class CuePlacement
{
    /// <summary>A muffled cue's volume, as a share of its own: 85 is about 3 dB quieter on the volume's square curve.
    /// The mod's own choice until a by-ear check tunes it.</summary>
    public const int MuffledShare = 85;

    private readonly Func<bool> muffle;
    private readonly Func<int> muffleDegrees;
    private readonly Func<bool> heightPan;
    private readonly Func<bool> nearFieldPan;
    private readonly Func<bool> sharpCentrePan;
    private readonly Func<bool> headShadow;
    private readonly Func<bool> hrtf;

    /// <summary>Placement whose muffle, height pan and stereo refinements (#903, #650, #1035) are read on every cue,
    /// as is <paramref name="hrtf"/> (#834, <see cref="FieldFeature.Hrtf"/>), which marks each placed tone for the
    /// HRTF; the mixer takes it on the channels <see cref="CueMixer.Spatialised"/> names.</summary>
    public CuePlacement(
        Func<bool> muffle, Func<int> muffleDegrees, Func<bool> heightPan, Func<bool>? nearFieldPan = null,
        Func<bool>? sharpCentrePan = null, Func<bool>? headShadow = null, Func<bool>? hrtf = null)
    {
        this.hrtf = hrtf ?? (() => false);
        ArgumentNullException.ThrowIfNull(muffle);
        ArgumentNullException.ThrowIfNull(muffleDegrees);
        ArgumentNullException.ThrowIfNull(heightPan);
        this.muffle = muffle;
        this.muffleDegrees = muffleDegrees;
        this.heightPan = heightPan;
        this.nearFieldPan = nearFieldPan ?? (() => false);
        this.sharpCentrePan = sharpCentrePan ?? (() => false);
        this.headShadow = headShadow ?? (() => false);
    }

    /// <summary>The plain frame: the pan from the bearing alone, nothing muffled or shaded.</summary>
    public static CuePlacement Plain { get; } = new(() => false, () => 180, () => false);

    /// <summary>The settings file's <c>limits.field.behindMuffleDegrees</c>: how far from straight ahead, either way, a
    /// source must lie to be muffled. Past 90 is behind the camera's side line; the default leaves a margin so a source
    /// at the side doesn't flicker in and out.</summary>
    public static SliderLimit MuffleDegrees { get; } = new("field", "behindMuffleDegrees", 100, 90, 170, 5)
    {
        Spoken = "Behind muffle angle",
        Description = "How far round from straight ahead, in degrees either way, a navigation sound must come from to " +
            "be muffled as behind you (`behindMuffle`).",
        Order = 120,
    };

    /// <summary>Whether a source at <paramref name="bearing"/> (radians, as <see cref="CameraFrame.Bearing"/>) lies past
    /// <paramref name="degrees"/> from straight ahead.</summary>
    public static bool Behind(double bearing, int degrees) =>
        Math.Abs(CameraFrame.Normalised(bearing)) > degrees * Math.PI / 180;

    /// <summary><paramref name="tone"/> placed at <paramref name="bearing"/>, <paramref name="elevation"/> and optional
    /// <paramref name="groundDistance"/>: its pan, head-shadow flag, bearing and elevation, whether it takes the HRTF,
    /// and when the muffle is on and the source behind, muffled at <see cref="MuffledShare"/> of its volume.</summary>
    public HeldTone Place(HeldTone tone, double bearing, double elevation = 0, double? groundDistance = null)
    {
        var pan = sharpCentrePan() ? CameraFrame.SharpPan(bearing) : CameraFrame.Pan(bearing);
        if (heightPan())
        {
            pan *= Math.Cos(elevation);
        }
        if (nearFieldPan() && groundDistance is { } distance)
        {
            pan *= CameraFrame.NearFieldFactor(distance);
        }
        var placed = tone with
        {
            Pan = pan,
            HeadShadow = tone.HeadShadow || headShadow(),
            Hrtf = hrtf(),
            Bearing = bearing,
            Elevation = elevation,
        };
        return muffle() && Behind(bearing, muffleDegrees())
            ? placed with { Muffled = true, Volume = tone.Volume * MuffledShare / 100 }
            : placed;
    }

    /// <summary><paramref name="tone"/> placed toward the point (<paramref name="x"/>, <paramref name="y"/>,
    /// <paramref name="z"/>) from the listener at <paramref name="pose"/>.</summary>
    public HeldTone Toward(HeldTone tone, FieldPose pose, double x, double y, double z)
    {
        var dx = x - pose.X;
        var dz = z - pose.Z;
        var groundDistance = Math.Sqrt((dx * dx) + (dz * dz));
        return Place(tone, CameraFrame.Bearing(pose, x, z), CameraFrame.Elevation(pose, x, y, z), groundDistance);
    }
}
